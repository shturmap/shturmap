#if DEVTOOLS
using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Shturmap.App.Dev.Review;
using Shturmap.Session;
using Windows.System;
using Windows.UI.Core;
using FontStretch = Windows.UI.Text.FontStretch;

namespace Shturmap.App.Dev;

/// <summary>
/// The review of quest facts (owner, 2026-11-18, option D of a panel of four; docs/DESIGN.md §8, "Developer aids", *The
/// review window*): the wiki-check's open claims as a card per quest, one lit fact at a time answered by keys, a group
/// of alike facts decided at once, and the wiki page's own Objectives, Guide and items table with its pictures beside
/// them, credited. Developer builds only; the wiki's text and pictures are read from the shared cache and only drawn,
/// never written anywhere. The answers go to the data folder's wiki-check\answers.jsonl. The map with the lit fact's
/// places is the next slice: its place on the card shows the quest's maps for now. Keys only while this window has the
/// focus.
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
    private readonly TextBlock _said = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private bool _settledOpen;
    private bool _wikiOpen = true;
    private bool _fixing;
    private TextBox? _fixBox;
    private int _shownPicture;
    private bool _syncing;
    private bool _showDone;

    public ReviewWindow(ReviewPlace place, Func<string, (int? Level, IReadOnlyList<string> Maps)?> questFacts)
    {
        _place = place;
        _questFacts = questFacts;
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
        var claims = ReviewClaim.ReadRuns(place.RunsFolder);
        _claimCount = claims.Count;
        _session = new ReviewSession(claims, ReviewAnswers.Read(place.AnswersFile), a => ReviewAnswers.Append(place.AnswersFile, a));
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
            VirtualKey.Escape => "esc",
            _ => null,
        };
        if (token is null)
            return;
        e.Handled = true;
        Key(token);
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
        _cardHost.Children.Clear();
        _counter.Text = !_showDone && s.Current is { } cq ? $"quest {s.QuestIndex + 1} of {s.Quests.Count} · fact {s.Lit + 1} of {cq.Facts.Count}" : _showDone ? "all answered" : "";
        _progressFill.Width = s.OpenFacts == 0 ? 0 : 160.0 * s.DecidedFacts / s.OpenFacts;
        _said.Text = s.Said;
        if (_claimCount == 0)
        {
            _cardHost.Children.Add(NoRun());
            return;
        }
        if (s.Current is not { } quest)
        {
            _cardHost.Children.Add(Panel(Note("No open fact for this filter.")));
            return;
        }
        if (_showDone)
        {
            var end = new StackPanel { Spacing = 6 };
            end.Children.Add(new TextBlock { Text = "Every open fact has an answer", Style = S("TitleText") });
            end.Children.Add(Note($"{s.DecidedFacts} of {s.OpenFacts} decided, the rest skipped for now. Z takes the last answer back; N goes through the quests again."));
            _cardHost.Children.Add(Panel(end));
            return;
        }
        var wide = _root.ActualWidth >= 1200;
        var card = new Grid { Background = B("RaisedBrush"), BorderBrush = B("LineStrongBrush"), BorderThickness = new Thickness(1) };
        card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(wide ? 340 : 230) });
        var scroll = new ScrollViewer { Content = CardBody(s, quest), HorizontalScrollMode = ScrollMode.Disabled };
        card.Children.Add(scroll);
        var map = MapPlace(quest);
        Grid.SetColumn(map, 1);
        card.Children.Add(map);
        _cardHost.Children.Add(card);
    }

    private StackPanel CardBody(ReviewSession s, ReviewQuest quest)
    {
        var body = new StackPanel();
        var lit = s.LitFact;
        var reading = Reading();

        // Head: quest, trader, level; the page and its revision.
        var head = new StackPanel { Padding = new Thickness(16, 14, 16, 10), Spacing = 2 };
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        title.Children.Add(new TextBlock { Text = quest.Name, Style = S("TitleText") });
        title.Children.Add(Note(quest.Trader, valign: VerticalAlignment.Bottom));
        var facts = _questFacts(quest.Id);
        var level = facts?.Level is > 0 ? facts.Value.Level : reading?.Level;
        if (level is { } l)
            title.Children.Add(Note($"level {l}" + (facts?.Level is > 0 ? "" : " (the wiki)"), valign: VerticalAlignment.Bottom));
        if (lit is not null && s.StateOf(lit) == FactState.Changed)
            title.Children.Add(ChangedBadge());
        head.Children.Add(title);
        var page = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        page.Children.Add(Note($"Page “{quest.First.WikiTitle}” · revision {quest.First.WikiRevId}, {Day(quest.First.WikiRevTimestamp)}", valign: VerticalAlignment.Center));
        page.Children.Add(PageLink(quest.First));
        head.Children.Add(page);
        body.Children.Add(head);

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

        // The open facts: the lit one open, the others one line each.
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

        body.Children.Add(FromTheWiki(quest, reading));
        return body;
    }

    private Border LitRow(ReviewSession s, ReviewClaim c)
    {
        var row = Row(true);
        var panel = new StackPanel { Spacing = 6 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        head.Children.Add(Eyebrow(c.FactKind, B("InkBrush")));
        head.Children.Add(Eyebrow($"· {c.Verdict} · open", B("AmberBrush")));
        if (s.AnswerOf(c) is { } a)
            head.Children.Add(Eyebrow("· " + AnswerWords(a), B("MutedBrush")));
        if (s.StateOf(c) == FactState.Changed)
            head.Children.Add(ChangedBadge());
        panel.Children.Add(head);

        var two = new Grid { Background = B("GroundBrush"), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(1) };
        two.ColumnDefinitions.Add(new ColumnDefinition());
        two.ColumnDefinitions.Add(new ColumnDefinition());
        var differ = c.TarkovDevValue != c.WikiValue;
        two.Children.Add(Side("TARKOV.DEV", c.TarkovDevValue, differ, $"{c.TarkovDevFile?["name"]?.GetValue<string>() ?? "tarkov.dev"}, downloaded {Day(c.TarkovDevFile?["downloadedAt"]?.GetValue<string>())} · record {c.Fingerprint}"));
        var wiki = Side("THE WIKI", c.WikiValue, differ, $"revision {c.WikiRevId}, {Day(c.WikiRevTimestamp)}");
        wiki.BorderBrush = B("LineBrush");
        wiki.BorderThickness = new Thickness(1, 0, 0, 0);
        Grid.SetColumn(wiki, 1);
        two.Children.Add(wiki);
        panel.Children.Add(two);

        foreach (var note in c.Notes)
            panel.Children.Add(new Border
            {
                BorderBrush = B("AmberBrush"), BorderThickness = new Thickness(2, 0, 0, 0), Background = B("LinkSoftBrush"), Padding = new Thickness(10, 5, 10, 5),
                Child = new TextBlock { Text = note, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush") },
            });
        if (s.StateOf(c) == FactState.Changed && s.AnswerOf(c) is { } before)
            panel.Children.Add(Note($"Answered against revision {before.WikiRevId} and record {before.Fingerprint}; now revision {c.WikiRevId}, record {c.Fingerprint}."));

        if (_fixing)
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
        else
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            buttons.Children.Add(KeyButton("1", "tarkov.dev", "1"));
            buttons.Children.Add(KeyButton("2", "the wiki", "2"));
            if (c.Proposal is not null)
                buttons.Children.Add(KeyButton("→", "proposal", "right"));
            buttons.Children.Add(KeyButton("←", "fix", "left"));
            buttons.Children.Add(KeyButton("↓", "skip", "down"));
            if (s.GroupOf(c) is not null)
                buttons.Children.Add(KeyButton("G", "decide for the group", "g"));
            panel.Children.Add(buttons);
        }
        row.Child = panel;
        return row;
    }

    private Border FactLine(ReviewSession s, ReviewClaim c, int index)
    {
        var row = Row(false);
        var state = s.StateOf(c);
        row.Opacity = state is FactState.Decided or FactState.Skipped ? 0.6 : 1;
        // A grid, not a row of auto-sized parts, so a long answer wraps at the card's edge.
        var line = new Grid { ColumnSpacing = 8 };
        for (var col = 0; col < 3; col++)
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = col < 2 ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
        line.Children.Add(new TextBlock
        {
            Text = state switch { FactState.Decided => "✓", FactState.Skipped => "↓", FactState.Changed => "!", _ => "·" },
            Foreground = B(state == FactState.Decided ? "GreenBrush" : "AmberBrush"), Width = 12, FontWeight = FontWeights.SemiBold,
        });
        var kind = Eyebrow(c.FactKind, B("InkBrush"));
        Grid.SetColumn(kind, 1);
        line.Children.Add(kind);
        var words = Note(state is FactState.Decided or FactState.Skipped or FactState.Changed && s.AnswerOf(c) is { } a
            ? AnswerWords(a)
            : $"tarkov.dev {c.TarkovDevValue} · the wiki {c.WikiValue}");
        Grid.SetColumn(words, 2);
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

    private static string AnswerWords(ReviewAnswer a) => a.Answer switch
    {
        ReviewAnswer.Fixed => $"answered: fixed, {a.Value}",
        ReviewAnswer.Skip => "skipped",
        _ => "answered: " + ReviewSession.Words(a.Answer) + (a.GroupSize is { } n ? $" (for {n} alike)" : ""),
    };

    private static StackPanel Side(string label, string value, bool differ, string source)
    {
        var p = new StackPanel { Padding = new Thickness(12, 9, 12, 10), Spacing = 3 };
        p.Children.Add(Eyebrow(label, B("MutedBrush")));
        p.Children.Add(new TextBlock
        {
            Text = value, FontSize = 15, FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed, TextWrapping = TextWrapping.Wrap,
            Foreground = B(differ ? "AmberBrush" : "InkBrush"), IsTextSelectionEnabled = true,
        });
        p.Children.Add(Note(source));
        return p;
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
            var strip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            foreach (var p in reading.Pictures)
                strip.Children.Add(Thumb(p));
            panel.Children.Add(new ScrollViewer
            {
                Content = strip, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled,
            });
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

    private UIElement Thumb(WikiPicture p)
    {
        var (path, credit) = PictureFile(p);
        var box = new StackPanel { Width = 168, Spacing = 3 };
        var frame = new Grid { Height = 104, Background = B("CellBrush"), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(1) };
        if (path is not null)
            frame.Children.Add(new Image { Source = new BitmapImage(new Uri(path)) { DecodePixelWidth = 336 }, Stretch = Stretch.Uniform });
        else
            frame.Children.Add(Note("not fetched", valign: VerticalAlignment.Center, halign: HorizontalAlignment.Center));
        frame.Children.Add(new Border
        {
            Background = B("CardBrush"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Padding = new Thickness(5, 0, 5, 1),
            Child = new TextBlock { Text = p.Number.ToString(CultureInfo.InvariantCulture), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = B("AmberBrush") },
        });
        box.Children.Add(frame);
        box.Children.Add(new TextBlock { Text = p.Caption.Length > 0 ? p.Caption : p.FileTitle[5..], FontSize = 12, Foreground = B("InkBrush"), TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis });
        if (credit is not null)
            box.Children.Add(new TextBlock { Text = credit, FontSize = 11, Foreground = B("MutedBrush"), TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis });
        var button = new Button { Content = box, Padding = new Thickness(0), Background = Transparent(), BorderThickness = new Thickness(0) };
        button.Click += (_, _) => ShowPicture(p.Number);
        return button;
    }

    // A picture's kept thumbnail and its own credit from the sidecar the CLI wrote, where known.
    private (string? Path, string? Credit) PictureFile(WikiPicture p)
    {
        var key = WikiReadable.KeyOf(p.FileTitle);
        var sidecar = Path.Combine(_place.Images, key + ".json");
        try
        {
            if (!File.Exists(sidecar) || JsonNode.Parse(File.ReadAllText(sidecar)) is not JsonObject o || o["file"]?.GetValue<string>() is not { } file)
                return (null, null);
            var path = Path.Combine(_place.Images, file);
            string? Field(string name) => o[name] is JsonValue v && v.TryGetValue<string>(out var t) && t.Length > 0 ? t : null;
            var parts = new[] { Field("licence"), Field("artist") ?? Field("credit") }.OfType<string>().ToList();
            return (File.Exists(path) ? path : null, parts.Count > 0 ? string.Join(" · ", parts) : null);
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException)
        {
            return (null, null);
        }
    }

    /// <summary>A picture of the page shown large inside the window (P, a click, or a script's <c>review picture
    /// &lt;n&gt;</c>); Esc closes it.</summary>
    public void ShowPicture(int number)
    {
        var reading = Reading();
        if (reading?.Pictures.FirstOrDefault(p => p.Number == number) is not { } p || _session?.Current is not { } quest)
            return;
        _shownPicture = number;
        var (path, credit) = PictureFile(p);
        _viewer.Children.Clear();
        _viewer.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0xF2, 0x0B, 0x0C, 0x0B));
        _viewer.RowDefinitions.Clear();
        _viewer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _viewer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        if (path is not null)
            _viewer.Children.Add(new Image { Source = new BitmapImage(new Uri(path)), Stretch = Stretch.Uniform, Margin = new Thickness(24, 20, 24, 8) });
        else
            _viewer.Children.Add(Note("This picture isn't in the cache: run the wiki-check for its trader.", valign: VerticalAlignment.Center, halign: HorizontalAlignment.Center));
        var foot = new StackPanel { Padding = new Thickness(24, 0, 24, 16), Spacing = 2 };
        foot.Children.Add(new TextBlock { Text = $"{p.Number} of {reading.Pictures.Count} · {(p.Caption.Length > 0 ? p.Caption : p.FileTitle[5..])}", FontSize = 14, Foreground = B("InkBrush"), TextWrapping = TextWrapping.Wrap });
        foot.Children.Add(Note($"{p.FileTitle}{(credit is null ? "" : " · " + credit)} · {Credit(quest.First)}"));
        foot.Children.Add(Note("Esc closes · ← → the other pictures · 1–9 one of them"));
        Grid.SetRow(foot, 1);
        _viewer.Children.Add(foot);
        _viewer.Visibility = Visibility.Visible;
        _host.Focus(FocusState.Programmatic);
    }

    public void ClosePicture()
    {
        _viewer.Visibility = Visibility.Collapsed;
        _viewer.Children.Clear();
    }

    // The map's place on the card (the next slice draws the lit fact's places there): the quest's maps for now.
    private StackPanel MapPlace(ReviewQuest quest)
    {
        var p = new StackPanel { Padding = new Thickness(14), Spacing = 6, BorderBrush = B("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) };
        p.Children.Add(Eyebrow("MAP", B("MutedBrush")));
        var facts = _questFacts(quest.Id);
        var maps = facts?.Maps is { Count: > 0 } m ? m : Reading()?.Maps ?? [];
        p.Children.Add(new TextBlock
        {
            Text = maps.Count > 0 ? string.Join(" · ", maps) : "No map named", FontSize = 14, FontWeight = FontWeights.SemiBold,
            FontStretch = FontStretch.SemiCondensed, TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush"),
        });
        if (facts?.Maps is not { Count: > 0 } && maps.Count > 0)
            p.Children.Add(Note("as the wiki's infobox names them"));
        p.Children.Add(new Border
        {
            Height = 200, Background = B("CardBrush"), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(1),
            Child = Note("The lit fact's places on the map come here.", valign: VerticalAlignment.Center, halign: HorizontalAlignment.Center),
        });
        return p;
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
        foreach (var w in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(Eyebrow("REVIEW QUEST FACTS", B("InkBrush")));
        title.Children.Add(Eyebrow("FACTS THE WIKI-CHECK LEFT OPEN", B("MutedBrush")));
        bar.Children.Add(title);
        _traders.SelectionChanged += (_, _) => Filtered();
        _kinds.SelectionChanged += (_, _) => Filtered();
        ToolTipService.SetToolTip(_traders, "Only this trader's quests (Tab reaches it; Esc goes back to the card)");
        ToolTipService.SetToolTip(_kinds, "Only this kind of fact");
        Grid.SetColumn(_traders, 1);
        Grid.SetColumn(_kinds, 2);
        bar.Children.Add(_traders);
        bar.Children.Add(_kinds);
        _counter.FontSize = 15;
        _counter.FontWeight = FontWeights.SemiBold;
        _counter.FontStretch = FontStretch.SemiCondensed;
        _counter.Foreground = B("AmberBrush");
        _counter.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_counter, 4);
        bar.Children.Add(_counter);
        _progress.Background = B("LineBrush");
        _progressFill.Background = B("AmberBrush");
        _progress.Child = _progressFill;
        Grid.SetColumn(_progress, 5);
        bar.Children.Add(_progress);
        return bar;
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
        var keys = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        foreach (var (key, words) in new[] { ("1", "tarkov.dev"), ("2", "the wiki"), ("→", "proposal"), ("←", "fix"), ("↓", "skip"), ("SHIFT ↑↓", "rows"), ("G", "group"), ("Z", "undo"), ("N", "next quest"), ("P", "pictures") })
            keys.Children.Add(KeyHint(key, words));
        foot.Children.Add(keys);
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

    /// <summary>The window as review.png (a script's <c>snapshot</c>).</summary>
    public Task SaveSnapshotAsync(MainWindow window, string folder) => window.DevRenderAsync(_host, Path.Combine(folder, "review.png"));
}
#endif
