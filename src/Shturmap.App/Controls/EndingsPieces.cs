using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Shturmap.App.Controls;

/// <summary>What the endings graph, what stands above it, its list and its details are drawn with (docs/QUESTVIEW.md §21).</summary>
internal static class EndingsPieces
{
    /// <summary>Off the chosen way: a box, whose words stay readable (Ink 6:1, Muted 3:1 on its ground), and the lines.</summary>
    public const double DimBox = 0.72, DimLine = 0.42, DimAcross = 0.38;

    public static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    public static Color Colour(string key) => ((SolidColorBrush)Application.Current.Resources[key]).Color;

    /// <summary>A brush of its own in a role's colour, to fade from.</summary>
    public static SolidColorBrush Own(string key) => new(Colour(key));

    public static TextBlock Text(string text, double size, string brush = "InkBrush", bool strong = false, bool condensed = false) => new()
    {
        Text = text, FontSize = size, Foreground = Res(brush), TextWrapping = TextWrapping.Wrap,
        FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, FontStretch = condensed ? Windows.UI.Text.FontStretch.SemiCondensed : Windows.UI.Text.FontStretch.Normal,
    };

    public static Run Run(string text, string? brush = null, bool strong = false)
    {
        var run = new Run { Text = text };
        if (brush is not null)
            run.Foreground = Res(brush);
        if (strong)
            run.FontWeight = FontWeights.SemiBold;
        return run;
    }

    /// <summary>"Part 6 · Active · From the wiki", the word in Amber where the player is.</summary>
    public static TextBlock Meta(Session.EndingsRow row, double size = 11)
    {
        var line = Text("", size, "MutedBrush");
        line.Inlines.Add(Run(row.Number));
        if (row.Step.Word is { } word)
        {
            line.Inlines.Add(Run(" · "));
            line.Inlines.Add(row.Step.Now ? Run(word, "AmberBrush", strong: true) : Run(word));
        }
        foreach (var more in row.More)
            line.Inlines.Add(Run(" · " + more));
        return line;
    }

    /// <summary>The mark at the right of a row: Amber's square where the player is, a check for what is done.</summary>
    public static FrameworkElement? StateMark(bool now, bool done, string check = "MutedBrush") =>
        now ? new Rectangle { Width = 9, Height = 9, Fill = Res("AmberBrush"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 3, 0) }
        : done ? Glyph("\uE73E", 12, check, new Thickness(0, 2, 0, 0)) : null;

    public static FontIcon Glyph(string glyph, double size, string brush, Thickness margin = default) => new()
    {
        Glyph = glyph, FontSize = size, Foreground = Res(brush), VerticalAlignment = VerticalAlignment.Top, Margin = margin,
    };

    /// <summary>The way out: the glyph of an ending.</summary>
    public static FrameworkElement Exit(double size, string brush = "AmberBrush") => Drawing("M8 3.5H16.5V16.5H8M2.5 10H12M8.5 6.5L12 10L8.5 13.5", 20, size, null, brush, 1.5);

    /// <summary>
    /// A decision's mark, our own drawing: a diamond whose line splits where it decides the ending, and one whose line comes
    /// together again where it changes only the price.
    /// </summary>
    public static FrameworkElement ForkMark(bool decides, double size, bool quiet = false)
    {
        size *= TextScale.Effective;
        var mark = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Top };
        mark.Children.Add(Drawing("M12 1L23 12L12 23L1 12Z", 24, size, decides ? quiet ? "MutedBrush" : "AmberBrush" : null, decides ? null : "MutedBrush", 1.5));
        mark.Children.Add(decides ? Drawing("M12 6V10.5M12 10.5L7.5 16M12 10.5L16.5 16", 24, size, null, "GroundBrush", 1.8)
            : Drawing("M12 5.5V7.5M12 7.5Q8 9.5 8 12T12 16.5M12 7.5Q16 9.5 16 12T12 16.5M12 16.5V18.5", 24, size, null, "MutedBrush", 1.6));
        Quiet(mark);
        return mark;
    }

    // A drawing on a square of its own size, scaled to another.
    public static Viewbox Drawing(string path, double square, double size, string? fill, string? stroke, double thickness)
    {
        var canvas = new Canvas { Width = square, Height = square };
        canvas.Children.Add(new Path
        {
            Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), path), Fill = fill is null ? null : Res(fill), Stroke = stroke is null ? null : Res(stroke), StrokeThickness = thickness,
        });
        var box = new Viewbox { Width = size, Height = size, Child = canvas, VerticalAlignment = VerticalAlignment.Top };
        Quiet(box);
        return box;
    }

    /// <summary>Decoration: a screen reader passes over it.</summary>
    public static void Quiet(UIElement element) => AutomationProperties.SetAccessibilityView(element, AccessibilityView.Raw);

    /// <summary>A small button with words and a frame: "4 done · Show".</summary>
    public static Button Small(string text, Thickness margin) => new()
    {
        Content = Text(text, 12.5), Padding = new Thickness(9, 3, 9, 4), Margin = margin, MinHeight = 0, HorizontalAlignment = HorizontalAlignment.Left,
    };

    /// <summary>Puts words and marks side by side: the glyph, the words over the free width, a mark at the right.</summary>
    public static Grid Line(FrameworkElement? glyph, UIElement words, FrameworkElement? mark, double gap, Thickness padding)
    {
        var line = new Grid { ColumnSpacing = gap, Padding = padding };
        if (glyph is not null)
        {
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.Children.Add(glyph);
        }
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn((FrameworkElement)words, line.ColumnDefinitions.Count - 1);
        line.Children.Add(words);
        if (mark is not null)
        {
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(mark, line.ColumnDefinitions.Count - 1);
            line.Children.Add(mark);
        }
        return line;
    }

    /// <summary>"Closes Survivor for good." behind a short dash.</summary>
    public static Grid Closing(string text, double size, string brush)
    {
        var dash = new Rectangle { Width = 8, Height = 2, Fill = Res(brush), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, size * TextScale.Effective * 0.6, 0, 0) };
        var line = Line(dash, Text(text, size, brush), null, 5, default);
        line.Margin = new Thickness(0, 3, 0, 0);
        return line;
    }

    public static StackPanel Stack(params UIElement?[] children)
    {
        var stack = new StackPanel();
        foreach (var child in children)
            if (child is not null)
                stack.Children.Add(child);
        return stack;
    }

    /// <summary>A brush's colour over 180 ms, or at once.</summary>
    public static void Fade(SolidColorBrush brush, Color to, bool motion)
    {
        if (!motion || brush.Color == to)
        {
            brush.Color = to;
            return;
        }
        var from = brush.Color;
        brush.Color = to;
        var fade = new ColorAnimation { From = from, To = to, Duration = TimeSpan.FromMilliseconds(180), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
        Storyboard.SetTarget(fade, brush);
        Storyboard.SetTargetProperty(fade, "Color");
        var board = new Storyboard();
        board.Children.Add(fade);
        board.Begin();
    }
}

/// <summary>A part of a box that can be clicked: bare, with §5's linked fill under the pointer.</summary>
internal sealed partial class EndingsButton : Button
{
    private readonly Rectangle _tint = new() { Fill = EndingsPieces.Res("LinkBrush"), Opacity = 0, IsHitTestVisible = false };
    private readonly Border _outline = new() { BorderBrush = EndingsPieces.Res("AmberBrush"), IsHitTestVisible = false };
    private readonly Grid _ground;
    private readonly Brush? _own;

    /// <param name="action">What a click does, by its key.</param>
    /// <param name="ground">Its own ground; null for the box's.</param>
    public EndingsButton(string action, UIElement content, string name, string? ground = null)
    {
        Action = action;
        Style = (Style)Application.Current.Resources["BareRowButton"];
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Arrow);
        _own = ground is null ? null : EndingsPieces.Res(ground);
        _ground = new Grid { Background = _own };
        _ground.Children.Add(_tint);
        _ground.Children.Add(content);
        _ground.Children.Add(_outline);
        Content = _ground;
        AutomationProperties.SetName(this, name);
        PointerEntered += (_, _) => Over?.Invoke(_tint.Opacity = 1);
        PointerExited += (_, _) => Over?.Invoke(_tint.Opacity = 0);
        PointerCanceled += (_, _) => Over?.Invoke(_tint.Opacity = 0);
    }

    public string Action { get; }

    /// <summary>It unfolds what follows it: a screen reader says whether that stands open.</summary>
    public bool? Expandable { get; set; }

    private bool? _toggled;

    /// <summary>It stays pressed while what it stands for is chosen: a screen reader says so. Null for a plain button.</summary>
    public bool? Toggled
    {
        get => _toggled;
        set
        {
            var was = _toggled;
            _toggled = value;
            if (was is { } before && value is { } now && before != now)
                FrameworkElementAutomationPeer.FromElement(this)?.RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty, State(before), State(now));
        }
    }

    private static ToggleState State(bool on) => on ? ToggleState.On : ToggleState.Off;

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed partial class Peer(EndingsButton owner) : ButtonAutomationPeer(owner), Microsoft.UI.Xaml.Automation.Provider.IExpandCollapseProvider,
        Microsoft.UI.Xaml.Automation.Provider.IToggleProvider
    {
        private readonly EndingsButton _owner = owner;

        public ExpandCollapseState ExpandCollapseState => _owner.Expandable == true ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

        public void Expand()
        {
            if (_owner.Expandable == false)
                Invoke();
        }

        public void Collapse()
        {
            if (_owner.Expandable == true)
                Invoke();
        }

        public ToggleState ToggleState => State(_owner.Toggled == true);

        public void Toggle() => Invoke();

        protected override object GetPatternCore(PatternInterface patternInterface) => patternInterface switch
        {
            PatternInterface.ExpandCollapse => _owner.Expandable is null ? null! : this,
            PatternInterface.Toggle => _owner.Toggled is null ? null! : this,
            _ => base.GetPatternCore(patternInterface),
        };
    }

    /// <summary>The pointer came (1) or went (0).</summary>
    public event Action<double>? Over;

    /// <summary>What it stands for is shown in the details.</summary>
    public void Shown(bool shown, bool raised)
    {
        _ground.Background = shown && raised ? EndingsPieces.Res("RaisedBrush") : _own;
        _outline.BorderThickness = new Thickness(shown ? 1.5 : 0);
        AutomationProperties.SetItemStatus(this, shown ? ViewTexts.QuestsChosen : "");
    }
}
