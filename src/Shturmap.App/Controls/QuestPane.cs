using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>What the line under a raid's tabs says (docs/QUESTVIEW.md §8).</summary>
/// <param name="Held">It stays on its quest: on Raised with a bar of ink.</param>
/// <param name="Tip">Its tooltip, ending with the global hotkeys' combinations of the previous and the next tab while on.</param>
public sealed record PaneLine(bool Held, string Words, string Note, string? Tip);

/// <summary>
/// The pane the shown quest's details stand in, at the right of Plan and of the quest view (docs/QUESTVIEW.md §15, *The
/// tabs*, *The pane*; owner, 2026-12-22): at its top, on <c>Rail</c>, a tab per marked quest and × at the right, or the
/// words Quest details where there are no tabs; in a raid, whether it follows NEXT or stays (§8); under it, while steps are open, ← Back and the breadcrumb
/// <c>{quest} › {step} › …</c>; then the details (or a step's), which scroll inside. A landmark named <c>Quest
/// details</c>.
/// </summary>
public sealed class QuestPane : Grid
{
    // A dependent animation drives the pane's allocated room as well as its slide (§12, §15).
    public static readonly DependencyProperty RevealProperty = DependencyProperty.Register(
        nameof(Reveal), typeof(double), typeof(QuestPane), new PropertyMetadata(0d, (sender, _) => ((QuestPane)sender).RevealChanged?.Invoke()));

    public double Reveal
    {
        get => (double)GetValue(RevealProperty);
        set => SetValue(RevealProperty, value);
    }

    public bool IsOpen { get; private set; }

    public event Action? RevealChanged;

    private Storyboard? _revealMotion;

    public void SetOpen(bool open, bool motion)
    {
        if (IsOpen == open)
            return;
        var from = Reveal;
        _revealMotion?.Stop();
        _revealMotion = null;
        Reveal = from;
        IsOpen = open;
        IsHitTestVisible = open;
        if (!motion)
        {
            SettleReveal();
            return;
        }
        var frames = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = true };
        frames.KeyFrames.Add(new SplineDoubleKeyFrame
        {
            KeyTime = TimeSpan.FromMilliseconds(220), Value = open ? 1 : 0,
            KeySpline = new KeySpline { ControlPoint1 = QuestMotion.InOut.ControlPoint1, ControlPoint2 = QuestMotion.InOut.ControlPoint2 },
        });
        Storyboard.SetTarget(frames, this);
        Storyboard.SetTargetProperty(frames, nameof(Reveal));
        var board = new Storyboard();
        board.Children.Add(frames);
        board.Completed += (_, _) =>
        {
            if (ReferenceEquals(_revealMotion, board))
                SettleReveal();
        };
        _revealMotion = board;
        board.Begin();
        RevealChanged?.Invoke();
    }

    public void SettleReveal()
    {
        _revealMotion?.Stop();
        _revealMotion = null;
        Reveal = IsOpen ? 1 : 0;
        RevealChanged?.Invoke();
    }

    private readonly WrapRow _tabs = new() { Narrowed = tab => tab is QuestTabButton { IsNext: true } ? 150 : 190 };
    private readonly Grid _line = new() { MinHeight = 30, Padding = new Thickness(14, 5, 14, 5), ColumnSpacing = 8, Visibility = Visibility.Collapsed };
    private readonly Rectangle _lineBar = new() { Width = 4, Margin = new Thickness(-14, -5, 0, -5), HorizontalAlignment = HorizontalAlignment.Left, Fill = Res("InkBrush") };
    private readonly FontIcon _lineGlyph = new() { FontSize = 14, Margin = new Thickness(1, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _lineWords = new() { Style = (Style)Application.Current.Resources["StatusText"], TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _lineNote = new() { Style = (Style)Application.Current.Resources["NoteText"], VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _eyebrow;
    private readonly WrapRow _steps;
    private readonly Button _back;
    private readonly TextBlock _backWords = new() { TextWrapping = TextWrapping.Wrap, TextLineBounds = TextLineBounds.Tight };
    private readonly StackPanel _empty;
    private readonly TextBlock _emptyHead = new() { Style = (Style)Application.Current.Resources["TitleText"], TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _emptyWords = new() { Style = (Style)Application.Current.Resources["NoteText"], TextWrapping = TextWrapping.Wrap };
    private readonly ToolTip _closeTip = new();

    public QuestPane()
    {
        Background = Res("GroundBrush");
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        AutomationProperties.SetLandmarkType(this, AutomationLandmarkType.Custom);

        var grain = new Grain { Ground = 11 };
        SetRowSpan(grain, 4);
        Children.Add(grain);
        var row = new Grid { MinHeight = 42 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _tabs.TabFocusNavigation = KeyboardNavigationMode.Once;
        var rowGrain = new Grain { Margin = new Thickness(-8, 0, 0, 0) };
        SetColumnSpan(rowGrain, 2);
        row.Children.Add(rowGrain);
        row.Children.Add(_tabs);
        _eyebrow = new TextBlock
        {
            Style = (Style)Application.Current.Resources["EyebrowText"],
            Margin = new Thickness(6, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        row.Children.Add(_eyebrow);
        CloseButton = new Button
        {
            Width = 40,
            Height = 42,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderBrush = Res("LineBrush"),
            BorderThickness = new Thickness(1, 0, 0, 0),
            Content = new FontIcon { Glyph = "\uE711", FontSize = 12, Foreground = Res("MutedBrush") },
        };
        ToolTipService.SetToolTip(CloseButton, _closeTip);
        SayCloseTip(null);
        CloseButton.Click += (_, _) => CloseClicked?.Invoke();
        SetColumn(CloseButton, 1);
        row.Children.Add(CloseButton);
        Children.Add(new Border
        {
            Background = Res("RailBrush"),
            BorderBrush = Res("LineBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(8, 0, 0, 0),
            Child = row,
        });

        // The line under the tabs: a glyph, its words, and what they mean.
        _line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _line.BorderBrush = Res("LineBrush");
        _line.BorderThickness = new Thickness(0, 0, 0, 1);
        // Read as one sentence, by its first words.
        foreach (var part in new UIElement[] { _lineGlyph, _lineNote })
            AutomationProperties.SetAccessibilityView(part, AccessibilityView.Raw);
        var said = new WrapRow { HorizontalSpacing = 7, VerticalAlignment = VerticalAlignment.Center };
        said.Children.Add(_lineWords);
        said.Children.Add(_lineNote);
        SetColumn(said, 1);
        _line.Children.Add(_lineGlyph);
        _line.Children.Add(said);
        _line.Children.Add(_lineBar);
        SetRow(_line, 1);
        Children.Add(_line);

        _back = new Button
        {
            Padding = new Thickness(10, 7, 10, 7),
            FontSize = 12.5,
            BorderBrush = Res("LineStrongBrush"),
            VerticalAlignment = VerticalAlignment.Center,
            Content = _backWords,
        };
        _back.Click += (_, _) => BackClicked?.Invoke();
        _steps = new WrapRow { HorizontalSpacing = 6, VerticalSpacing = 2, Margin = new Thickness(14, 8, 14, 0), Visibility = Visibility.Collapsed };
        SetRow(_steps, 2);
        Children.Add(_steps);

        // With nothing to show: a heading and what the pane is for (§15, *Nothing to show*).
        _empty = new StackPanel { Padding = new Thickness(14, 18, 14, 0), Spacing = 6, MaxWidth = 440, HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
        _empty.Children.Add(_emptyHead);
        _empty.Children.Add(_emptyWords);
        SetRow(_empty, 3);
        Children.Add(_empty);

        Host = new Grid();
        SetRow(Host, 3);
        Children.Add(Host);
        Say();
    }

    /// <summary>Its own words, in the language in use.</summary>
    public void Say()
    {
        AutomationProperties.SetLocalizedLandmarkType(this, ViewTexts.PaneName);
        AutomationProperties.SetName(this, ViewTexts.PaneName);
        AutomationProperties.SetName(_tabs, ViewTexts.PaneTabsName);
        AutomationProperties.SetName(CloseButton, ViewTexts.PaneClose);
        _eyebrow.Text = Caps.Of(ViewTexts.PaneName);
        _backWords.Text = ViewTexts.PaneBack;
        _emptyHead.Text = ViewTexts.PaneEmptyHead;
        _emptyWords.Text = ViewTexts.PaneEmptyWords;
    }

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>×, at the row's right.</summary>
    public Button CloseButton { get; }

    /// <summary>×'s tooltip, ending with the global hotkeys' combination while they are on (docs/QUESTVIEW.md §17): it has
    /// no room for a hint under it.</summary>
    public void SayCloseTip(string? hint) => _closeTip.Content = hint is null ? ViewTexts.PaneClose : ViewTexts.PaneClose + "\n" + hint;

    /// <summary>Whether the pane says what it is for, having nothing to show.</summary>
    public void ShowEmpty(bool empty) => _empty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Where the details (or a step's) stand.</summary>
    public Grid Host { get; }

    public event Action? CloseClicked;

    /// <summary>← Back in the line under the tabs.</summary>
    public event Action? BackClicked;

    /// <summary>What had the keyboard's focus in the tabs or the breadcrumb went: the details' scroller takes it (§15).</summary>
    public event Action? FocusLost;

    private bool FocusIn(DependencyObject part)
    {
        for (var at = XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as DependencyObject : null; at is not null; at = VisualTreeHelper.GetParent(at))
            if (ReferenceEquals(at, part))
                return true;
        return false;
    }

    /// <summary>A tab clicked: its quest, or null for a raid's Next.</summary>
    public event Action<string?>? TabClicked;

    /// <summary>The line under the tabs, in a raid only (§8): whether the pane changes by itself. Null: none.</summary>
    public void ShowLine(PaneLine? line)
    {
        _line.Visibility = line is null ? Visibility.Collapsed : Visibility.Visible;
        if (line is null)
            return;
        _line.Background = Res(line.Held ? "RaisedBrush" : "GroundBrush");
        _lineBar.Visibility = line.Held ? Visibility.Visible : Visibility.Collapsed;
        _lineGlyph.Glyph = line.Held ? "\uE9A6" : "\uE81D";
        _lineGlyph.Foreground = _lineWords.Foreground = Res(line.Held ? "InkBrush" : "MutedBrush");
        _lineWords.Text = Caps.Of(line.Words);
        _lineNote.Text = line.Note;
        AutomationProperties.SetName(_lineWords, line.Note.Length > 0 ? line.Words + " " + line.Note : line.Words);
        _lineNote.Visibility = line.Note.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ToolTipService.SetToolTip(_line, line.Tip);
    }

    /// <summary>A breadcrumb's earlier part: its index, 0 for the shown quest.</summary>
    public event Action<int>? CrumbClicked;

    /// <summary>The tabs, each with its quest's name; with none the words Quest details stand there. A tab that stays is the
    /// same control, so it keeps the keyboard's focus.</summary>
    public void ShowTabs(IReadOnlyList<(QuestTab Tab, string Name)> tabs)
    {
        _eyebrow.Visibility = tabs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var old = _tabs.Children.OfType<QuestTabButton>().ToDictionary(b => (b.IsNext ? "" : b.QuestId, b.IsNext));
        for (var i = 0; i < tabs.Count; i++)
        {
            var (tab, name) = tabs[i];
            if (!old.Remove((tab.Next ? "" : tab.QuestId, tab.Next), out var button))
            {
                button = new QuestTabButton(tab.QuestId, tab.Next);
                button.Click += (_, _) => TabClicked?.Invoke(button.IsNext ? null : button.QuestId);
                _tabs.Children.Insert(i, button);
            }
            else if (!ReferenceEquals(_tabs.Children[i], button))
            {
                _tabs.Children.Remove(button);
                _tabs.Children.Insert(i, button);
            }
            button.Show(tab, name);
        }
        var lost = old.Values.Any(FocusIn);
        foreach (var gone in old.Values)
            _tabs.Children.Remove(gone);
        // One of them always is a stop, whichever is shown.
        if (_tabs.Children.OfType<QuestTabButton>().ToList() is { Count: > 0 } now && !now.Any(b => b.IsTabStop))
            now[0].IsTabStop = true;
        if (lost)
            FocusLost?.Invoke();
    }

    /// <summary>The breadcrumb: the shown quest's name and each step's, after ← Back; with one name or none, neither.</summary>
    public void ShowCrumbs(IReadOnlyList<string> names)
    {
        var lost = FocusIn(_steps);
        DrawCrumbs(names);
        if (lost)
            FocusLost?.Invoke();
    }

    private void DrawCrumbs(IReadOnlyList<string> names)
    {
        _steps.Children.Clear();
        _steps.Visibility = names.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (names.Count <= 1)
            return;
        _steps.Children.Add(_back);
        var note = (Style)Application.Current.Resources["NoteText"];
        for (var i = 0; i < names.Count; i++)
        {
            if (i > 0)
                _steps.Children.Add(new TextBlock { Text = "›", Style = note, Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center });
            if (i == names.Count - 1)
            {
                _steps.Children.Add(new TextBlock
                {
                    Text = names[i], Style = note, Foreground = Res("InkBrush"), Margin = new Thickness(0), TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                continue;
            }
            var at = i;
            var link = new HyperlinkButton
            {
                Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Content = new TextBlock { Text = names[i], Style = note, Foreground = Res("AmberBrush"), Margin = new Thickness(0), TextWrapping = TextWrapping.Wrap },
            };
            link.Click += (_, _) => CrumbClicked?.Invoke(at);
            _steps.Children.Add(link);
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
