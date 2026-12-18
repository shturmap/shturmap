#if DEVTOOLS
using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Shturmap.App.Dev.Review;
using Shturmap.Session;
using Windows.System;
using Windows.UI.Core;
using FontStretch = Windows.UI.Text.FontStretch;
using TextDecorations = Windows.UI.Text.TextDecorations;

namespace Shturmap.App.Dev;

/// <summary>
/// The review of quest facts (owner, 2026-11-18, option D of a panel of four; docs/DESIGN.md §8, "Developer aids", *The
/// review window*): the wiki-check's open claims as a card per quest, one lit fact at a time answered by keys, a group
/// of alike facts decided at once, and the wiki page's own Objectives, Guide and items table with its pictures beside
/// them, credited. Developer builds only; the wiki's text is read from the shared cache and only drawn, never written
/// anywhere; the pictures come from the wiki's image host into a browser view (ReviewWindow.Pictures.cs). The answers go
/// to the data folder's wiki-check\answers.jsonl. The card's right column is the map with the quest's objective places
/// (ReviewWindow.Map.cs), which a drag or the keys correct. Keys only while this window has the focus.
/// </summary>
internal sealed partial class ReviewWindow : Window
{
    private readonly Func<string, (int? Level, IReadOnlyList<string> Maps)?> _questFacts;
    private ReviewPlace _place;
    private ReviewSession? _session;
    private int _claimCount;
    private readonly Dictionary<long, (WikiReading? Reading, string? Error)> _readings = [];
    private string _licence = "";

    private readonly UserControl _host = new() { IsTabStop = true, UseSystemFocusVisuals = false };
    private readonly Grid _root = new();
    private readonly ComboBox _traders = new() { MinWidth = 150, PlaceholderText = "trader" };
    private readonly ComboBox _kinds = new() { MinWidth = 170, PlaceholderText = "fact kind" };
    private readonly TextBlock _counter = new();
    private readonly Border _progress = new() { Width = 160, Height = 3, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _progressFill = new() { HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Grid _cardHost = new() { Margin = new Thickness(14) };
    private readonly Grid _viewer = new() { Visibility = Visibility.Collapsed };
    private readonly StackPanel _footKeys = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly TextBlock _said = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private bool _settledOpen;
    private bool _wikiOpen = true;
    private bool _fixing;
    private TextBox? _fixBox;
    private int _shownPicture;
    private bool _syncing;
    private bool _showDone;

    public ReviewWindow(ReviewPlace place, Func<string, (int? Level, IReadOnlyList<string> Maps)?> questFacts, ReviewMapSource maps)
    {
        _place = place;
        _questFacts = questFacts;
        _maps = maps;
        Title = "Shturmap · review quest facts";
        AppWindow.SetIcon(App.IconPath);

        _root.Background = B("GroundBrush");
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.Children.Add(Bar());
        Grid.SetRow(_cardHost, 1);
        _cardHost.RenderTransform = new CompositeTransform();
        _root.Children.Add(_cardHost);
        Grid.SetRow(_viewer, 1);
        _root.Children.Add(_viewer);
        var foot = Foot();
        Grid.SetRow(foot, 2);
        _root.Children.Add(foot);
        _host.Content = _root;
        _host.PreviewKeyDown += OnKey;
        // [ and ] by the character typed, on any keyboard layout (on a German one they take AltGr).
        _host.CharacterReceived += (_, e) =>
        {
            if (_listShown && FocusManager.GetFocusedElement(_root.XamlRoot) is not (TextBox or ComboBox or ComboBoxItem))
            {
                e.Handled = ListChar(e.Character);
                return;
            }
            if (e.Character is not ('[' or ']') || FocusManager.GetFocusedElement(_root.XamlRoot) is TextBox || _viewer.Visibility == Visibility.Visible)
                return;
            e.Handled = true;
            PlaceKey(e.Character.ToString());
        };
        Content = _host;
        Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated)
                _host.Focus(FocusState.Programmatic);
        };
        _root.SizeChanged += (_, _) => Render();
        Load(place);
    }

    /// <summary>What the window reads: the runs and answers of this place (a script's <c>review demo</c> gives the
    /// made-up one).</summary>
    public void Load(ReviewPlace place)
    {
        _place = place;
        _readings.Clear();
        _objectivesOf.Clear();
        _mapQuest = null;
        var claims = ReviewClaim.Read(place);
        _claimCount = claims.Count;
        _session = new ReviewSession(claims, ReviewAnswers.Read(place.AnswersFile), a => ReviewAnswers.Append(place.AnswersFile, a), hasPlaces: HasPlaces);
        try
        {
            _licence = File.Exists(place.SiteInfoFile) ? JsonNode.Parse(File.ReadAllText(place.SiteInfoFile))?["licence"]?.GetValue<string>() ?? "" : "";
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException)
        {
            _licence = "";
        }
        _syncing = true;
        _traders.ItemsSource = new[] { "All traders" }.Concat(_session.Traders).ToList();
        _traders.SelectedIndex = 0;
        _kinds.ItemsSource = new[] { "All facts" }.Concat(_session.Kinds).ToList();
        _kinds.SelectedIndex = 0;
        _syncing = false;
        AppLog.Info($"Review: {claims.Count} claims read from {place.RunsFolder}{(place.Demo ? " (made up)" : "")}, {_session.OpenFacts} open in {_session.Quests.Count} quests");
        Render();
    }

    // ---- keys ----

    private void OnKey(object sender, KeyRoutedEventArgs e)
    {
        var focused = FocusManager.GetFocusedElement(_root.XamlRoot);
        if (focused is TextBox && e.Key != VirtualKey.Escape)
            return;
        if (focused is ComboBox or ComboBoxItem)
        {
            if (e.Key == VirtualKey.Escape)
            {
                _host.Focus(FocusState.Programmatic);
                e.Handled = true;
            }
            return;
        }
        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
        if (_listShown)
        {
            e.Handled = ListKey(e.Key, shift);
            return;
        }
        if (_viewer.Visibility != Visibility.Visible && MapKey(e.Key, shift))
        {
            e.Handled = true;
            return;
        }
        var token = e.Key switch
        {
            VirtualKey.Number1 or VirtualKey.NumberPad1 => "1",
            VirtualKey.Number2 or VirtualKey.NumberPad2 => "2",
            >= VirtualKey.Number3 and <= VirtualKey.Number9 => ((int)(e.Key - VirtualKey.Number0)).ToString(CultureInfo.InvariantCulture),
            >= VirtualKey.NumberPad3 and <= VirtualKey.NumberPad9 => ((int)(e.Key - VirtualKey.NumberPad0)).ToString(CultureInfo.InvariantCulture),
            VirtualKey.Right => "right",
            VirtualKey.Left => "left",
            VirtualKey.Down => shift ? "shift-down" : "down",
            VirtualKey.Up => shift ? "shift-up" : null,
            VirtualKey.G => "g",
            VirtualKey.Z => "z",
            VirtualKey.N => "n",
            VirtualKey.P => "p",
            VirtualKey.L => "l",
            VirtualKey.Escape => "esc",
            _ => null,
        };
        if (token is null)
            return;
        e.Handled = true;
        Key(token);
    }

    // The map's keys: M and A; while a place is selected the arrows (1 m, Shift 10 m), Enter, Esc and Del. AltGr's keys
    // are left alone (a German keyboard's [ and ] come as characters).
    private bool MapKey(VirtualKey key, bool shift)
    {
        var ctrl = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
        if (ctrl || _session?.Current is null)
            return false;
        var step = shift ? 10 : 1;
        if (Selecting)
        {
            var said = key switch
            {
                VirtualKey.Right => PlaceKey("nudge", step, 0),
                VirtualKey.Left => PlaceKey("nudge", -step, 0),
                VirtualKey.Up => PlaceKey("nudge", 0, step),
                VirtualKey.Down => PlaceKey("nudge", 0, -step),
                VirtualKey.Enter => PlaceKey("enter"),
                VirtualKey.Escape => PlaceKey("esc"),
                VirtualKey.Delete => PlaceKey("del"),
                VirtualKey.M => PlaceKey("m"),
                _ => null,
            };
            return said is not null;
        }
        return key switch
        {
            VirtualKey.M => PlaceKey("m") is not null,
            VirtualKey.A => PlaceKey("a") is not null,
            _ => false,
        };
    }

    /// <summary>A key, from the keyboard or a script's <c>review answer &lt;key&gt;</c>: 1, 2, right, left (with a value:
    /// the fix typed and saved at once), down, shift-up, shift-down, g, z, n, p, esc; 1 to 9 while a picture is shown
    /// large. What it did is said at the window's foot and returned.</summary>
    public string Key(string token, string? value = null)
    {
        if (_viewer.Visibility == Visibility.Visible)
        {
            var count = Reading()?.Pictures.Count ?? 0;
            switch (token)
            {
                case "esc" or "p":
                    ClosePicture();
                    return "Picture closed.";
                case "right":
                    ShowPicture(_shownPicture % Math.Max(1, count) + 1);
                    return $"Picture {_shownPicture}.";
                case "left":
                    ShowPicture((_shownPicture + count - 2) % Math.Max(1, count) + 1);
                    return $"Picture {_shownPicture}.";
                default:
                    if (int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
                        ShowPicture(n);
                    return $"Picture {_shownPicture}.";
            }
        }
        if (_session is not { } s)
            return "";
        if (token == "l")
        {
            ShowList(true);
            return "The list of checked quests.";
        }
        var done = false;
        switch (token)
        {
            case "1":
                done = s.Answer(ReviewAnswer.TarkovDev);
                break;
            case "2":
                done = s.Answer(ReviewAnswer.Wiki);
                break;
            case "right":
                done = s.Accept();
                break;
            case "left" when value is not null:
                done = s.Answer(ReviewAnswer.Fixed, value);
                _fixing = false;
                break;
            case "left":
                _fixing = s.LitFact is not null;
                break;
            case "down":
                done = s.Skip();
                break;
            case "shift-up":
                s.Move(-1);
                break;
            case "shift-down":
                s.Move(1);
                break;
            case "g":
                s.Group();
                break;
            case "z":
                s.Undo();
                ClearSelection();
                break;
            case "n":
                s.NextQuest();
                done = true;
                break;
            case "p":
                if (Reading()?.Pictures.Count > 0)
                {
                    ShowPicture(1);
                    return "Picture 1.";
                }
                Say("This page shows no picture.");
                return "This page shows no picture.";
            case "esc":
                _fixing = false;
                s.LeaveGroup();
                break;
            default:
                return $"No key {token}.";
        }
        if (token != "left" || value is not null)
            _fixing = false;
        // An answer that left nothing waiting shows the end; any other key goes back to the cards.
        _showDone = done && s.Done && token is "1" or "2" or "right" or "left" or "down";
        if (done)
            Leave();
        else
            Render();
        if (_fixing)
            _fixBox?.Focus(FocusState.Programmatic);
        return s.Said;
    }

    private void Say(string text) => _said.Text = text;

    // ---- motion ----

    // A card that is done leaves to the right in 0.35 s and the next rises in from below; none with Windows' animation
    // effects off (Settings › Accessibility › Visual effects), as the main window's motion.
    private void Leave()
    {
        if (!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled)
        {
            Render();
            return;
        }
        var t = (CompositeTransform)_cardHost.RenderTransform;
        var leave = new Storyboard();
        leave.Children.Add(Animation(t, "TranslateX", 0, 160, 350, EasingMode.EaseIn));
        leave.Children.Add(Animation(_cardHost, "Opacity", 1, 0, 350, EasingMode.EaseIn));
        leave.Completed += (_, _) =>
        {
            t.TranslateX = 0;
            Render();
            var enter = new Storyboard();
            enter.Children.Add(Animation(t, "TranslateY", 24, 0, 250, EasingMode.EaseOut));
            enter.Children.Add(Animation(_cardHost, "Opacity", 0, 1, 250, EasingMode.EaseOut));
            enter.Begin();
        };
        leave.Begin();
    }

    private static DoubleAnimation Animation(DependencyObject target, string property, double from, double to, int ms, EasingMode mode)
    {
        var a = new DoubleAnimation { From = from, To = to, Duration = TimeSpan.FromMilliseconds(ms), EasingFunction = new CubicEase { EasingMode = mode } };
        Storyboard.SetTarget(a, target);
        Storyboard.SetTargetProperty(a, property);
        return a;
    }

    // ---- drawing ----

    private void Render()
    {
        if (_session is not { } s)
            return;
        Tabs();
        if (_listShown)
        {
            RenderList();
            return;
        }
        FootKeys();
        _counter.Text = !_showDone && s.Current is { } cq ? $"quest {s.QuestIndex + 1} of {s.Quests.Count} · fact {s.Lit + 1} of {cq.Facts.Count}" : _showDone ? "all answered" : "";
        _progressFill.Width = s.OpenFacts == 0 ? 0 : 160.0 * s.DecidedFacts / s.OpenFacts;
        _said.Text = s.Said;
        if (_claimCount == 0)
        {
            Show(NoRun());
            return;
        }
        if (s.Current is not { } quest)
        {
            Show(Panel(Note("No open fact for this filter.")));
            return;
        }
        if (_showDone)
        {
            var end = new StackPanel { Spacing = 6 };
            end.Children.Add(new TextBlock { Text = "Every open fact has an answer", Style = S("TitleText") });
            end.Children.Add(Note($"{s.DecidedFacts} of {s.OpenFacts} decided, the rest skipped for now. Z takes the last answer back; N goes through the quests again."));
            Show(Panel(end));
            return;
        }
        // The card stays, with the map in its right column (a map taken out of the window and put back draws anew); its
        // text is made afresh. The map's column takes two fifths of the window, so a map crop of the wiki's compares.
        if (_card is null)
        {
            _card = new Grid { Background = B("RaisedBrush"), BorderBrush = B("LineStrongBrush"), BorderThickness = new Thickness(1) };
            _card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _card.ColumnDefinitions.Add(new ColumnDefinition());
            var column = MapColumn();
            Grid.SetColumn(column, 1);
            _card.Children.Add(column);
        }
        _card.ColumnDefinitions[1].Width = new GridLength(Math.Clamp(_root.ActualWidth * 0.4, 300, 720));
        if (_scroll is not null)
            _card.Children.Remove(_scroll);
        _scroll = new ScrollViewer { Content = CardBody(s, quest), HorizontalScrollMode = ScrollMode.Disabled };
        _card.Children.Add(_scroll);
        Show(_card);
        RenderMap(quest);
    }

    private Grid? _card;
    private ScrollViewer? _scroll;

    // What the card's place holds: the card, kept while it stays, or a panel instead.
    private void Show(UIElement content)
    {
        if (_cardHost.Children.Count == 1 && ReferenceEquals(_cardHost.Children[0], content))
            return;
        _cardHost.Children.Clear();
        _cardHost.Children.Add(content);
    }

    private StackPanel CardBody(ReviewSession s, ReviewQuest quest)
    {
        var body = new StackPanel();
        var lit = s.LitFact;
        var reading = Reading();
        var newQuest = ReviewFocus.IsNewQuest(quest.Id);
        var gap = quest.Facts.Any(ReviewFocus.IsWikiGap);

        // Head: quest, trader, level; the page and its revision.
        var head = new StackPanel { Padding = new Thickness(16, 14, 16, 10), Spacing = 2 };
        var title = new Grid { ColumnSpacing = 10 };
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var names = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        names.Children.Add(new TextBlock { Text = quest.Name, Style = S("TitleText"), TextTrimming = TextTrimming.CharacterEllipsis });
        names.Children.Add(Note(quest.Trader, valign: VerticalAlignment.Bottom));
        var facts = _questFacts(quest.Id);
        var level = facts?.Level is > 0 ? facts.Value.Level : reading?.Level;
        if (level is { } l)
            names.Children.Add(Note($"level {l}" + (facts?.Level is > 0 ? "" : " (the wiki)"), valign: VerticalAlignment.Bottom));
        if (lit is not null && s.StateOf(lit) == FactState.Changed)
            names.Children.Add(ChangedBadge());
        title.Children.Add(names);
        if (newQuest || gap)
        {
            var badge = Badge(newQuest ? FactProblem.NewQuest : FactProblem.MissingOnWiki);
            Grid.SetColumn(badge, 1);
            title.Children.Add(badge);
        }
        head.Children.Add(title);
        if (gap)
            head.Children.Add(Note(quest.First.TarkovDevValue == "no wikiLink"
                ? "No wiki page: tarkov.dev's record gives no wikiLink."
                : $"No wiki page: tarkov.dev's record names “{quest.First.TarkovDevValue}”, which the wiki hasn't."));
        else
        {
            var page = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            page.Children.Add(Note($"Page “{quest.First.WikiTitle}” · revision {quest.First.WikiRevId}, {Day(quest.First.WikiRevTimestamp)}", valign: VerticalAlignment.Center));
            page.Children.Add(PageLink(quest.First));
            head.Children.Add(page);
        }
        if (newQuest)
            head.Children.Add(Note(quest.First.MissingSince is { } since
                ? $"Missing from tarkov.dev since the wiki-check of {Day(since)}."
                : $"Missing from tarkov.dev in the wiki-check of {Day(quest.First.TarkovDevFile?["downloadedAt"]?.GetValue<string>())} (since when isn't recorded yet)."));
        body.Children.Add(head);

        // What to look at, for the lit fact.
        if (lit is not null)
            body.Children.Add(new Border
            {
                BorderBrush = B("AmberBrush"), BorderThickness = new Thickness(2, 0, 0, 0), Background = B("LinkSoftBrush"), Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(16, 0, 16, 10),
                Child = new TextBlock
                {
                    Text = ReviewFocus.CheckLine(lit), FontSize = 14, FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed,
                    TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush"),
                },
            });

        // Settled by agreement or a rule: one line, opened on a click.
        if (quest.Settled.Count > 0)
        {
            var settled = Row(false);
            var line = new TextBlock { Text = $"✓  {quest.Settled.Count} facts agree or were settled by rule  {(_settledOpen ? "▾" : "▸")}", Foreground = B("MutedBrush"), FontSize = 12.5 };
            var button = new Button { Content = line, Background = Transparent(), BorderThickness = new Thickness(0), Padding = new Thickness(0) };
            button.Click += (_, _) =>
            {
                _settledOpen = !_settledOpen;
                Render();
                _host.Focus(FocusState.Programmatic);
            };
            var list = new StackPanel { Children = { button } };
            if (_settledOpen)
                foreach (var c in quest.Settled)
                    list.Children.Add(Note($"{c.FactKind}: {c.TarkovDevValue}" + (c.WikiValue != c.TarkovDevValue ? $" · the wiki {c.WikiValue}" : "") + $" — {c.SettledBy}",
                        margin: new Thickness(18, 2, 0, 0)));
            settled.Child = list;
            body.Children.Add(settled);
        }

        // The open facts: the lit one open, the others one line each; a new quest's as one proposed record.
        if (newQuest)
            body.Children.Add(Record(s, quest));
        else
            for (var i = 0; i < quest.Facts.Count; i++)
                body.Children.Add(i == s.Lit ? LitRow(s, quest.Facts[i]) : FactLine(s, quest.Facts[i], i));

        if (lit is not null && s.GroupOf(lit) is { } group)
        {
            var hint = Row(false);
            hint.Background = B("RailBrush");
            var words = s.GroupMode
                ? $"Deciding for all {group.Count} alike: 1 tarkov.dev · 2 the wiki · ← fix · Esc for this one alone"
                : $"One of {group.Count} alike ({lit.FactKind}: tarkov.dev {lit.TarkovDevValue}, the wiki {lit.WikiValue}) · G decides for all {group.Count}";
            hint.Child = new TextBlock { Text = words, Foreground = B(s.GroupMode ? "AmberBrush" : "InkBrush"), FontSize = 13, TextWrapping = TextWrapping.Wrap };
            body.Children.Add(hint);
        }

        if (gap)
        {
            var none = new StackPanel { Padding = new Thickness(16, 12, 16, 16), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0) };
            none.Children.Add(Eyebrow("FROM THE WIKI", B("InkBrush")));
            none.Children.Add(Note("The wiki has no page for this quest."));
            body.Children.Add(none);
        }
        else
            body.Children.Add(FromTheWiki(quest, reading));
        return body;
    }

    // A new quest's card: the wiki's facts as one proposed record, answered as a whole (→, ↓) or a fact at a time (2, ←),
    // and its objectives' places to add on the map.
    private Border Record(ReviewSession s, ReviewQuest quest)
    {
        var block = Row(false);
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(Eyebrow("PROPOSED RECORD · FROM THE WIKI ONLY", B("MutedBrush"), new Thickness(0, 0, 0, 2)));
        for (var i = 0; i < quest.Facts.Count; i++)
        {
            var c = quest.Facts[i];
            var state = s.StateOf(c);
            var lit = i == s.Lit;
            var line = new Grid
            {
                ColumnSpacing = 8, Padding = new Thickness(6, 3, 6, 3), Background = lit ? B("LinkBrush") : Transparent(),
                Opacity = !lit && state is FactState.Decided or FactState.Skipped ? 0.6 : 1,
            };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.Children.Add(StateMark(state));
            var kind = Eyebrow(c.FactKind, B(lit ? "InkBrush" : "MutedBrush"));
            Grid.SetColumn(kind, 1);
            line.Children.Add(kind);
            var value = new TextBlock
            {
                Text = c.WikiValue, FontSize = 13.5, FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed, TextWrapping = TextWrapping.Wrap,
                Foreground = B("InkBrush"), IsTextSelectionEnabled = true,
            };
            var cell = new StackPanel { Spacing = 2, Children = { value } };
            if (s.AnswerOf(c) is { } a)
                cell.Children.Add(Note(AnswerWords(a)));
            Grid.SetColumn(cell, 2);
            line.Children.Add(cell);
            var index = i;
            line.Tapped += (_, _) =>
            {
                _session?.Move(index - (_session?.Lit ?? 0));
                Render();
                _host.Focus(FocusState.Programmatic);
            };
            panel.Children.Add(line);
            if (lit && _fixing)
                FixBox(panel, s, c);
        }
        var objectives = Objectives(quest.Id);
        var added = s.PlaceAnswers(quest.Id).Values.Count(a => a.Answer == ReviewPlaces.Added);
        panel.Children.Add(Note(objectives.Count == 0
                ? "Objective places: the page lists no objective to place."
                : $"Objective places: {Math.Max(0, objectives.Count - added)} of {objectives.Count} to place · none from tarkov.dev; A adds each on the map",
            margin: new Thickness(0, 6, 0, 0)));
        if (!_fixing)
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 6, 0, 0) };
            // Short words, so the row fits the card at 900x560; G for a group stays a key at the foot.
            buttons.Children.Add(KeyButton("→", "accept the record", "right"));
            buttons.Children.Add(KeyButton("2", "this fact", "2"));
            buttons.Children.Add(KeyButton("←", "fix", "left"));
            buttons.Children.Add(KeyButton("↓", "skip the quest", "down"));
            panel.Children.Add(buttons);
        }
        block.Child = panel;
        return block;
    }

    private Border LitRow(ReviewSession s, ReviewClaim c)
    {
        var row = Row(true);
        var panel = new StackPanel { Spacing = 6 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        head.Children.Add(Eyebrow(c.FactKind, B("InkBrush")));
        head.Children.Add(Badge(ReviewFocus.KindOf(c)));
        if (s.AnswerOf(c) is { } a)
            head.Children.Add(Eyebrow(AnswerWords(a), B("MutedBrush")));
        if (s.StateOf(c) == FactState.Changed)
            head.Children.Add(ChangedBadge());
        panel.Children.Add(head);

        if (c.Rule.Length > 0)
            panel.Children.Add(Note($"{c.Rule} · {c.Result} · changed in run {c.ChangedInRun}"));

        var gap = ReviewFocus.IsWikiGap(c);
        var (tdParts, wikiParts) = ReviewFocus.Marks(c);
        var two = new Grid { Background = B("GroundBrush"), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(1) };
        two.ColumnDefinitions.Add(new ColumnDefinition());
        two.Children.Add(Side(gap ? "TARKOV.DEV'S RECORD" : "TARKOV.DEV", tdParts, $"{c.TarkovDevFile?["name"]?.GetValue<string>() ?? "tarkov.dev"}, downloaded {Day(c.TarkovDevFile?["downloadedAt"]?.GetValue<string>())} · record {c.Fingerprint}"));
        if (!gap)
        {
            two.ColumnDefinitions.Add(new ColumnDefinition());
            var wiki = Side("THE WIKI", wikiParts, $"revision {c.WikiRevId}, {Day(c.WikiRevTimestamp)}");
            wiki.BorderBrush = B("LineBrush");
            wiki.BorderThickness = new Thickness(1, 0, 0, 0);
            Grid.SetColumn(wiki, 1);
            two.Children.Add(wiki);
        }
        panel.Children.Add(two);

        // The contradiction in one line: the record's value against its own text, struck where the text rules it out.
        var contradiction = ReviewFocus.ContradictionOf(c);
        if (contradiction is { } x)
        {
            var said = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = B("MutedBrush") };
            said.Inlines.Add(new Run { Text = $"tarkov.dev's {x.What} " });
            said.Inlines.Add(new Run
            {
                Text = x.Record, Foreground = B(x.RulesOut ? "MutedBrush" : "InkBrush"), FontWeight = FontWeights.SemiBold,
                TextDecorations = x.RulesOut ? TextDecorations.Strikethrough : TextDecorations.None,
            });
            said.Inlines.Add(new Run { Text = x.RulesOut ? "   its own objective text " : "   its own objective text also names " });
            said.Inlines.Add(new Run { Text = x.Text, Foreground = B("AmberBrush"), FontWeight = FontWeights.SemiBold });
            said.Inlines.Add(new Run { Text = "   the wiki " });
            said.Inlines.Add(new Run { Text = c.WikiValue, Foreground = B("InkBrush"), FontWeight = FontWeights.SemiBold });
            panel.Children.Add(said);
        }
        if (Legend(tdParts.Concat(wikiParts).ToList()) is { } legend)
            panel.Children.Add(legend);

        foreach (var note in c.Notes.Where(n => contradiction is null || !n.StartsWith("tarkov.dev contradicts itself", StringComparison.Ordinal)))
            panel.Children.Add(new Border
            {
                BorderBrush = B("AmberBrush"), BorderThickness = new Thickness(2, 0, 0, 0), Background = B("LinkSoftBrush"), Padding = new Thickness(10, 5, 10, 5),
                Child = new TextBlock { Text = note, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush") },
            });
        if (s.StateOf(c) == FactState.Changed && s.AnswerOf(c) is { } before)
            panel.Children.Add(Note($"Answered against revision {before.WikiRevId} and record {before.Fingerprint}; now revision {c.WikiRevId}, record {c.Fingerprint}."));

        if (_fixing)
            FixBox(panel, s, c);
        else
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            if (gap)
                buttons.Children.Add(KeyButton("1", "tarkov.dev is right: the wiki lacks it", "1"));
            else
            {
                buttons.Children.Add(KeyButton("1", "tarkov.dev", "1"));
                buttons.Children.Add(KeyButton("2", "the wiki", "2"));
                if (c.Proposal is not null)
                    buttons.Children.Add(KeyButton("→", "proposal", "right"));
                buttons.Children.Add(KeyButton("←", "fix", "left"));
            }
            buttons.Children.Add(KeyButton("↓", "skip", "down"));
            if (s.GroupOf(c) is not null)
                buttons.Children.Add(KeyButton("G", "decide for the group", "g"));
            panel.Children.Add(buttons);
        }
        row.Child = panel;
        return row;
    }

    // The fix editor under the lit fact: the wiki's value to change; Enter saves, Esc cancels.
    private void FixBox(StackPanel panel, ReviewSession s, ReviewClaim c)
    {
        _fixBox = new TextBox
        {
            PlaceholderText = s.GroupMode ? "the right value for all of them (both wrong)" : "the right value (both wrong)",
            Text = c.WikiValue, MinWidth = 320, HorizontalAlignment = HorizontalAlignment.Left,
        };
        _fixBox.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                var value = _fixBox.Text;
                _host.Focus(FocusState.Programmatic);
                Key("left", value);
            }
            else if (e.Key == VirtualKey.Escape)
            {
                e.Handled = true;
                _fixing = false;
                Render();
                _host.Focus(FocusState.Programmatic);
            }
        };
        panel.Children.Add(_fixBox);
        panel.Children.Add(Note("Enter saves the fix · Esc cancels"));
    }

    private Border FactLine(ReviewSession s, ReviewClaim c, int index)
    {
        var row = Row(false);
        var state = s.StateOf(c);
        row.Opacity = state is FactState.Decided or FactState.Skipped ? 0.6 : 1;
        // A grid, not a row of auto-sized parts, so a long answer wraps at the card's edge.
        var line = new Grid { ColumnSpacing = 8 };
        for (var col = 0; col < 4; col++)
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = col < 3 ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
        line.Children.Add(StateMark(state));
        var kind = Eyebrow(c.FactKind, B("InkBrush"));
        Grid.SetColumn(kind, 1);
        line.Children.Add(kind);
        var badge = Badge(ReviewFocus.KindOf(c));
        Grid.SetColumn(badge, 2);
        line.Children.Add(badge);
        var words = Note(state is FactState.Decided or FactState.Skipped or FactState.Changed && s.AnswerOf(c) is { } a
            ? AnswerWords(a)
            : $"tarkov.dev {c.TarkovDevValue} · the wiki {c.WikiValue}");
        Grid.SetColumn(words, 3);
        line.Children.Add(words);
        row.Child = line;
        row.Tapped += (_, _) =>
        {
            _session?.Move(index - (_session?.Lit ?? 0));
            Render();
            _host.Focus(FocusState.Programmatic);
        };
        return row;
    }

    private static TextBlock StateMark(FactState state) => new()
    {
        Text = state switch { FactState.Decided => "✓", FactState.Skipped => "↓", FactState.Changed => "!", _ => "·" },
        Foreground = B(state == FactState.Decided ? "GreenBrush" : "AmberBrush"), Width = 12, FontWeight = FontWeights.SemiBold,
    };

    private static string AnswerWords(ReviewAnswer a) => a.Answer switch
    {
        ReviewAnswer.Fixed => $"answered: fixed, {a.Value}",
        ReviewAnswer.Skip => "skipped",
        _ => "answered: " + ReviewSession.Words(a.Answer)
             + (a.GroupKey?.StartsWith("record", StringComparison.Ordinal) == true ? " (the whole record)" : a.GroupSize is { } n ? $" (for {n} alike)" : ""),
    };

    // A side's value, its parts marked: Muted what both have, Amber underlined what only this side has, Amber a value that
    // differs, struck what the quest's own text rules out.
    private static StackPanel Side(string label, IReadOnlyList<ValuePart> parts, string source)
    {
        var p = new StackPanel { Padding = new Thickness(12, 9, 12, 10), Spacing = 3 };
        p.Children.Add(Eyebrow(label, B("MutedBrush")));
        var value = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        for (var i = 0; i < parts.Count; i++)
        {
            if (i > 0)
                value.Inlines.Add(new Run { Text = "; ", Foreground = B("MutedBrush") });
            value.Inlines.Add(Part(parts[i]));
        }
        p.Children.Add(value);
        p.Children.Add(Note(source));
        return p;
    }

    private static Run Part(ValuePart part) => new()
    {
        Text = part.Text,
        Foreground = B(part.Mark switch
        {
            PartMark.Only or PartMark.Differs => "AmberBrush",
            PartMark.Shared or PartMark.Struck => "MutedBrush",
            _ => part.Text == "none" ? "MutedBrush" : "InkBrush",
        }),
        TextDecorations = part.Mark switch { PartMark.Only => TextDecorations.Underline, PartMark.Struck => TextDecorations.Strikethrough, _ => TextDecorations.None },
    };

    // What the marks mean, under the values while any is drawn.
    private static TextBlock? Legend(IReadOnlyList<ValuePart> parts)
    {
        var marks = parts.Select(p => p.Mark).ToHashSet();
        if (!marks.Overlaps([PartMark.Only, PartMark.Shared, PartMark.Struck]))
            return null;
        var legend = new TextBlock { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = B("MutedBrush") };
        void Add(ValuePart sample, string words)
        {
            if (legend.Inlines.Count > 0)
                legend.Inlines.Add(new Run { Text = "   " });
            legend.Inlines.Add(Part(sample));
            legend.Inlines.Add(new Run { Text = " " + words });
        }
        Add(new("Amber, underlined", PartMark.Only), "only this source has it");
        Add(new("Muted", PartMark.Shared), "both have it");
        if (marks.Contains(PartMark.Struck))
            Add(new("Struck", PartMark.Struck), "the quest's own text rules it out");
        return legend;
    }

    // A fact's kind as a small badge: the disagreements in Amber, what one source lacks in Muted, a new quest filled.
    private static Border Badge(FactProblem kind, bool compact = false)
    {
        var filled = kind == FactProblem.NewQuest;
        var brush = B(kind is FactProblem.Disagree or FactProblem.Contradicts or FactProblem.NewQuest ? "AmberBrush" : "MutedBrush");
        return new Border
        {
            BorderBrush = brush, BorderThickness = new Thickness(1), Background = filled ? brush : Transparent(), Padding = new Thickness(5, 0, 5, 1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = (compact ? ReviewFocus.Short(kind) : ReviewFocus.Words(kind)).ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.SemiBold,
                FontStretch = FontStretch.SemiCondensed, CharacterSpacing = 100, Foreground = filled ? B("GroundBrush") : brush,
            },
        };
    }

    // The wiki page's own words and pictures for this revision, collapsible, with its credit.
    private StackPanel FromTheWiki(ReviewQuest quest, WikiReading? reading)
    {
        var panel = new StackPanel { Padding = new Thickness(16, 12, 16, 16), Spacing = 4, BorderBrush = B("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0) };
        var toggle = new Button
        {
            Content = Eyebrow($"FROM THE WIKI  {(_wikiOpen ? "▾" : "▸")}", B("InkBrush")), Background = Transparent(), BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
        };
        toggle.Click += (_, _) =>
        {
            _wikiOpen = !_wikiOpen;
            Render();
            _host.Focus(FocusState.Programmatic);
        };
        panel.Children.Add(toggle);
        if (!_wikiOpen)
            return panel;
        if (reading is null)
        {
            var error = _readings.GetValueOrDefault(quest.First.WikiRevId).Error;
            panel.Children.Add(Note(error ?? "The page's source isn't in the cache."));
            return panel;
        }
        // The credit stands first, where it is seen whenever the wiki's content is.
        panel.Children.Add(Note(Credit(quest.First)));
        void Section(string name, IReadOnlyList<WikiBlock>? blocks)
        {
            panel.Children.Add(Eyebrow(name, B("MutedBrush"), new Thickness(0, 10, 0, 2)));
            if (blocks is null || blocks.Count == 0)
            {
                panel.Children.Add(Note("Not on this page."));
                return;
            }
            foreach (var b in blocks)
                panel.Children.Add(Block(b));
        }
        Section("OBJECTIVES", reading.Objectives);
        Section("GUIDE", reading.Guide);
        Section("RELATED QUEST ITEMS", reading.Items);
        if (reading.Pictures.Count > 0)
        {
            panel.Children.Add(Eyebrow("PICTURES · P SHOWS THEM LARGER", B("MutedBrush"), new Thickness(0, 12, 0, 4)));
            PicturesInto(panel, quest, reading);
        }
        return panel;
    }

    private string Credit(ReviewClaim c) =>
        $"From the Escape from Tarkov wiki · revision {c.WikiRevId}, {Day(c.WikiRevTimestamp)}" + (_licence.Length > 0 ? $" · {_licence}" : "");

    private static UIElement Block(WikiBlock b) => b.Kind switch
    {
        WikiBlockKind.Heading => new TextBlock { Text = b.Text, FontWeight = FontWeights.SemiBold, FontSize = 13.5, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush") },
        WikiBlockKind.Bullet => new TextBlock { Text = "•  " + b.Text, Margin = new Thickness(14 * (b.Depth - 1), 0, 0, 0), FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush"), IsTextSelectionEnabled = true },
        WikiBlockKind.Row => new TextBlock { Text = b.Text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush"), IsTextSelectionEnabled = true },
        WikiBlockKind.Pictures => Note("Pictures " + string.Join(", ", b.Pictures ?? []) + " below"),
        _ => new TextBlock { Text = b.Text, FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush"), IsTextSelectionEnabled = true },
    };

    /// <summary>A picture of the page shown large inside the window, in the same browser view (P, a click, or a script's
    /// <c>review picture &lt;n&gt;</c>); Esc closes it.</summary>
    public void ShowPicture(int number)
    {
        var reading = Reading();
        if (reading?.Pictures.FirstOrDefault(p => p.Number == number) is not { } picture || _session?.Current is not { } quest)
            return;
        _shownPicture = number;
        var p = ReviewPictures.Read(picture, _place.Images);
        ClearViewer();
        _viewer.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0xF2, 0x0B, 0x0C, 0x0B));
        _viewer.RowDefinitions.Clear();
        _viewer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _viewer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        LargeInto(_viewer, quest, p);
        var foot = new StackPanel { Padding = new Thickness(24, 0, 24, 16), Spacing = 2 };
        foot.Children.Add(new TextBlock { Text = $"{p.Number} of {reading.Pictures.Count} · {p.Shown}", FontSize = 14, Foreground = B("InkBrush"), TextWrapping = TextWrapping.Wrap });
        foot.Children.Add(Note($"{p.FileTitle}{(p.Credit is { } credit ? " · " + credit : "")} · {Credit(quest.First)}"));
        foot.Children.Add(Note("Esc closes · ← → the other pictures · 1–9 one of them"));
        Grid.SetRow(foot, 1);
        _viewer.Children.Add(foot);
        _viewer.Visibility = Visibility.Visible;
        _host.Focus(FocusState.Programmatic);
    }

    public void ClosePicture()
    {
        _viewer.Visibility = Visibility.Collapsed;
        ClearViewer();
        Render();
    }

    private Border NoRun()
    {
        var p = new StackPanel { Spacing = 8, MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
        p.Children.Add(new TextBlock { Text = "No wiki-check run yet", Style = S("TitleText") });
        p.Children.Add(Note($"The review reads the runs in {_place.RunsFolder}. Make them, from the repository's root:"));
        var data = Path.GetDirectoryName(_place.RunsFolder);
        var dev = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shturmap-dev");
        var command = @".\eng\dotnet.ps1 run --project tools\Shturmap.Cli -- wiki-check --trader all"
                      + (string.Equals(data, dev, StringComparison.OrdinalIgnoreCase) ? "" : $" --data \"{data}\"");
        p.Children.Add(new TextBlock { Text = command, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12.5, IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush") });
        return Panel(p);
    }

    private HyperlinkButton PageLink(ReviewClaim c)
    {
        var link = new HyperlinkButton { Content = "Open page ↗", Padding = new Thickness(0), FontSize = 12.5 };
        var uri = _place.Demo ? null : Rules.OutsideLink.Wiki($"https://{Rules.OutsideLink.WikiHost}/index.php?oldid={c.WikiRevId}");
        if (uri is null)
        {
            link.IsEnabled = false;
            ToolTipService.SetToolTip(link, "A made-up page: nothing to open");
        }
        else
            link.NavigateUri = uri;
        return link;
    }

    private WikiReading? Reading()
    {
        if (_session?.Current is not { } q)
            return null;
        var c = q.First;
        if (_readings.TryGetValue(c.WikiRevId, out var kept))
            return kept.Reading;
        try
        {
            var file = _place.PageFile(c.WikiPageId, c.WikiRevId);
            kept = File.Exists(file) && JsonNode.Parse(File.ReadAllText(file))?["Content"]?.GetValue<string>() is { } content
                ? (WikiReadable.Read(content), null)
                : (null, $"Revision {c.WikiRevId} isn't in the cache's wiki folder.");
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException)
        {
            kept = (null, $"Revision {c.WikiRevId} couldn't be read: {e.Message}");
        }
        _readings[c.WikiRevId] = kept;
        return kept.Reading;
    }

    // ---- the bar and the foot ----

    private Grid Bar()
    {
        var bar = new Grid { Background = B("RailBrush"), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(14, 6, 14, 6), ColumnSpacing = 12 };
        foreach (var w in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(Eyebrow("REVIEW QUEST FACTS", B("InkBrush")));
        title.Children.Add(Eyebrow("FACTS THE WIKI-CHECK LEFT OPEN", B("MutedBrush")));
        bar.Children.Add(title);
        // The card and the list of checked quests, as two tabs (L switches; Esc or Enter in the list goes back).
        _tabs.Children.Add(Tab("CARD", false));
        _tabs.Children.Add(Tab("LIST · L", true));
        Grid.SetColumn(_tabs, 1);
        bar.Children.Add(_tabs);
        _traders.SelectionChanged += (_, _) => Filtered();
        _kinds.SelectionChanged += (_, _) => Filtered();
        ToolTipService.SetToolTip(_traders, "Only this trader's quests (Tab reaches it; Esc goes back to the card)");
        ToolTipService.SetToolTip(_kinds, "Only this kind of fact");
        Grid.SetColumn(_traders, 2);
        Grid.SetColumn(_kinds, 3);
        bar.Children.Add(_traders);
        bar.Children.Add(_kinds);
        _counter.FontSize = 15;
        _counter.FontWeight = FontWeights.SemiBold;
        _counter.FontStretch = FontStretch.SemiCondensed;
        _counter.Foreground = B("AmberBrush");
        _counter.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_counter, 5);
        bar.Children.Add(_counter);
        _progress.Background = B("LineBrush");
        _progressFill.Background = B("AmberBrush");
        _progress.Child = _progressFill;
        Grid.SetColumn(_progress, 6);
        bar.Children.Add(_progress);
        return bar;
    }

    private readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };

    private Button Tab(string words, bool list)
    {
        var tab = new Button
        {
            Content = new TextBlock { Text = words, FontSize = 12, FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed, CharacterSpacing = 100 },
            Padding = new Thickness(10, 3, 10, 4), Background = Transparent(), BorderThickness = new Thickness(0, 0, 0, 2), IsTabStop = false,
        };
        tab.Click += (_, _) =>
        {
            ShowList(list);
            _host.Focus(FocusState.Programmatic);
        };
        return tab;
    }

    // The tabs as the window stands: the shown one in Amber, underlined; the queue's filters only beside the card.
    private void Tabs()
    {
        for (var i = 0; i < _tabs.Children.Count; i++)
        {
            var on = (i == 1) == _listShown;
            var tab = (Button)_tabs.Children[i];
            tab.BorderBrush = on ? B("AmberBrush") : Transparent();
            ((TextBlock)tab.Content).Foreground = B(on ? "AmberBrush" : "MutedBrush");
        }
        _traders.Visibility = _kinds.Visibility = _progress.Visibility = _listShown ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Filtered()
    {
        if (_syncing || _session is null)
            return;
        var trader = _traders.SelectedIndex > 0 ? _traders.SelectedItem as string : null;
        var kind = _kinds.SelectedIndex > 0 ? _kinds.SelectedItem as string : null;
        _session.Filter(trader, kind);
        Render();
    }

    private Grid Foot()
    {
        var foot = new Grid { Background = B("RailBrush"), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(14, 5, 14, 5), ColumnSpacing = 16 };
        foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        FootKeys();
        foot.Children.Add(_footKeys);
        _said.FontSize = 12.5;
        _said.Foreground = B("MutedBrush");
        _said.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(_said, 1);
        foot.Children.Add(_said);
        return foot;
    }

    // ---- small parts ----

    private Button KeyButton(string key, string words, string token)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        content.Children.Add(new TextBlock { Text = key, FontWeight = FontWeights.SemiBold, Foreground = B("AmberBrush"), FontSize = 12 });
        content.Children.Add(new TextBlock { Text = words.ToUpperInvariant(), FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed, CharacterSpacing = 80, FontSize = 12 });
        var button = new Button { Content = content, Padding = new Thickness(8, 3, 8, 4) };
        button.Click += (_, _) =>
        {
            _host.Focus(FocusState.Programmatic);
            Key(token);
        };
        return button;
    }

    private static StackPanel KeyHint(string key, string words)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        p.Children.Add(new Border
        {
            BorderBrush = B("LineStrongBrush"), BorderThickness = new Thickness(1), Background = B("CardBrush"), Padding = new Thickness(5, 0, 5, 1),
            Child = new TextBlock { Text = key, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = B("InkBrush") },
        });
        p.Children.Add(new TextBlock { Text = words.ToUpperInvariant(), FontSize = 11.5, FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed, CharacterSpacing = 80, Foreground = B("MutedBrush"), VerticalAlignment = VerticalAlignment.Center });
        return p;
    }

    private static Border ChangedBadge() => new()
    {
        BorderBrush = B("AmberBrush"), BorderThickness = new Thickness(1), Padding = new Thickness(6, 0, 6, 1), VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = "CHANGED SINCE YOUR ANSWER", FontSize = 10.5, FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed, CharacterSpacing = 100, Foreground = B("AmberBrush") },
    };

    private static Border Row(bool lit) => new()
    {
        Padding = new Thickness(16, lit ? 10 : 7, 16, lit ? 12 : 7), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0),
        Background = lit ? B("LinkBrush") : Transparent(),
    };

    private static Border Panel(UIElement child) => new()
    {
        Background = B("CardBrush"), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(1), Padding = new Thickness(18), Child = child,
        VerticalAlignment = VerticalAlignment.Top,
    };

    private static TextBlock Eyebrow(string text, Brush brush, Thickness? margin = null) => new()
    {
        Text = text.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed, CharacterSpacing = 140, Foreground = brush,
        Margin = margin ?? new Thickness(0), VerticalAlignment = VerticalAlignment.Center,
    };

    private static TextBlock Note(string text, VerticalAlignment valign = VerticalAlignment.Top, HorizontalAlignment halign = HorizontalAlignment.Left,
        Thickness? margin = null) => new()
    {
        Text = text, FontSize = 12.5, Foreground = B("MutedBrush"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = valign, HorizontalAlignment = halign,
        Margin = margin ?? new Thickness(0),
    };

    private static string Day(string? timestamp) =>
        DateTimeOffset.TryParse(timestamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "unknown date";

    private static Brush B(string key) => (Brush)Application.Current.Resources[key];

    private static SolidColorBrush Transparent() => new(Microsoft.UI.Colors.Transparent);

    private static Style S(string key) => (Style)Application.Current.Resources[key];

    // ---- for a script ----

    /// <summary>The window at a size in DIP (a script's <c>review size</c>: 900 560, 1600 900).</summary>
    public void SizeTo(int width, int height)
    {
        var scale = _root.XamlRoot?.RasterizationScale ?? 1;
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)Math.Round(width * scale), (int)Math.Round(height * scale)));
    }

    /// <summary>The window as review.png (a script's <c>snapshot</c>), the browser view's pictures as pictures.png, and the
    /// card's map as review-map.png (its GPU surface isn't drawn into a XAML render either).</summary>
    public async Task SaveSnapshotAsync(MainWindow window, string folder)
    {
        await window.DevRenderAsync(_host, Path.Combine(folder, "review.png"));
        if (_listShown)
            return;
        await SavePicturesSnapshotAsync(folder);
        SaveMapSnapshot(folder);
    }
}
#endif
