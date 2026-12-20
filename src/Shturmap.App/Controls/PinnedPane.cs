using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace Shturmap.App.Controls;

/// <summary>
/// The pane a pinned quest's details stand in, at the right of Plan and of the quest view (docs/QUESTVIEW.md §15, *The
/// pane*): its band, 42 DIP high on <c>Rail</c>, the pin glyph and PINNED QUEST at the left, ← Back while a step is open
/// and Unpin at the right; under it, while steps are open, the breadcrumb <c>{pinned quest} › {step} › …</c>; then the
/// details (or a step's), which scroll inside. A landmark named <c>Quest details</c>.
/// </summary>
public sealed class PinnedPane : Grid
{
    // A dependent animation drives the pane's allocated room as well as its slide (§12, §15).
    public static readonly DependencyProperty RevealProperty = DependencyProperty.Register(
        nameof(Reveal), typeof(double), typeof(PinnedPane), new PropertyMetadata(0d, (sender, _) => ((PinnedPane)sender).RevealChanged?.Invoke()));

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

    private readonly Button _back;
    private readonly WrapRow _crumbs;

    public PinnedPane()
    {
        Background = Res("GroundBrush");
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        AutomationProperties.SetLandmarkType(this, AutomationLandmarkType.Custom);
        AutomationProperties.SetLocalizedLandmarkType(this, ViewTexts.PaneName);
        AutomationProperties.SetName(this, ViewTexts.PaneName);

        var band = new Grid { ColumnSpacing = 8 };
        band.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        band.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        band.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        band.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        band.Children.Add(new FontIcon { Glyph = "", FontSize = 13, Foreground = Res("InkBrush"), VerticalAlignment = VerticalAlignment.Center });
        var eyebrow = new TextBlock
        {
            Text = Caps.Of(ViewTexts.PaneEyebrow),
            Style = (Style)Application.Current.Resources["EyebrowText"],
            Foreground = Res("InkBrush"),
            Margin = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        SetColumn(eyebrow, 1);
        band.Children.Add(eyebrow);
        _back = BandButton(ViewTexts.PaneBack);
        _back.Visibility = Visibility.Collapsed;
        _back.Click += (_, _) => BackClicked?.Invoke();
        SetColumn(_back, 2);
        band.Children.Add(_back);
        var unpin = BandButton(ViewTexts.PaneUnpin);
        unpin.Click += (_, _) => UnpinClicked?.Invoke();
        SetColumn(unpin, 3);
        band.Children.Add(unpin);
        UnpinButton = unpin;
        Band = new Border
        {
            Background = Res("RailBrush"),
            BorderBrush = Res("LineBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            MinHeight = 42,
            Padding = new Thickness(14, 6, 14, 6),
            Child = band,
        };
        Children.Add(Band);

        _crumbs = new WrapRow { HorizontalSpacing = 6, VerticalSpacing = 2, Margin = new Thickness(16, 8, 16, 0), Visibility = Visibility.Collapsed };
        SetRow(_crumbs, 1);
        Children.Add(_crumbs);

        Host = new Grid();
        SetRow(Host, 2);
        Children.Add(Host);
    }

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    private static Button BandButton(string words) => new()
    {
        Padding = new Thickness(10, 4, 10, 4),
        FontSize = 12.5,
        BorderBrush = Res("LineStrongBrush"),
        VerticalAlignment = VerticalAlignment.Center,
        Content = new TextBlock { Text = words, TextWrapping = TextWrapping.Wrap },
    };

    /// <summary>Unpin, in the band: the global hotkeys' hint stands under its word (docs/QUESTVIEW.md §17).</summary>
    public Button UnpinButton { get; }

    /// <summary>The band across the pane's top.</summary>
    public Border Band { get; }

    /// <summary>Where the details (or a step's) stand.</summary>
    public Grid Host { get; }

    /// <summary>Unpin in the band.</summary>
    public event Action? UnpinClicked;

    /// <summary>← Back in the band.</summary>
    public event Action? BackClicked;

    /// <summary>A breadcrumb's earlier part: its index, 0 for the pinned quest.</summary>
    public event Action<int>? CrumbClicked;

    /// <summary>The breadcrumb: the pinned quest's name and each step's; with one name or none, no breadcrumb and no
    /// ← Back.</summary>
    public void ShowCrumbs(IReadOnlyList<string> names)
    {
        var steps = names.Count > 1;
        _back.Visibility = steps ? Visibility.Visible : Visibility.Collapsed;
        _crumbs.Visibility = steps ? Visibility.Visible : Visibility.Collapsed;
        _crumbs.Children.Clear();
        if (!steps)
            return;
        var note = (Style)Application.Current.Resources["NoteText"];
        for (var i = 0; i < names.Count; i++)
        {
            if (i > 0)
                _crumbs.Children.Add(new TextBlock { Text = "›", Style = note, Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center });
            if (i == names.Count - 1)
            {
                _crumbs.Children.Add(new TextBlock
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
            _crumbs.Children.Add(link);
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
