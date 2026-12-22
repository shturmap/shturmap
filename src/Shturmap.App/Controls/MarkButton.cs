using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Shturmap.App.Controls;

/// <summary>
/// The marking button in the quest pane's head (docs/QUESTVIEW.md §15, *Marking*; owner, 2026-12-22): Mark for raid, and
/// once marked Marked, in a frame of the mark's colour on 14 % of it. It does what the marker on the quest's row does.
/// </summary>
public sealed partial class MarkButton : ToggleButton
{
    private readonly FontIcon _icon = new() { Glyph = "\uE7E6", FontSize = 15, VerticalAlignment = VerticalAlignment.Center };
    // Under it while marked: the highlighter filled, as the marker on the row.
    private readonly FontIcon _fill = new() { Glyph = "\uE891", FontSize = 15, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _words = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    // One tooltip for the button's whole life, as the marker's (KeepToggle).
    private readonly ToolTip _tip = new();
    private string? _quest;
    private string _name = "";
    private bool _over;

    /// <summary>The global hotkeys' combination for marking while they are on (docs/QUESTVIEW.md §17): the tooltip ends
    /// with it.</summary>
    public static string? Hint { get; set; }

    public MarkButton()
    {
        Style = (Style)Application.Current.Resources["FramedToggle"];
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var glyph = new Grid();
        glyph.Children.Add(_fill);
        glyph.Children.Add(_icon);
        content.Children.Add(glyph);
        content.Children.Add(_words);
        Content = content;
        ToolTipService.SetToolTip(this, _tip);
        _tip.Opened += (_, _) => Update();
        Loaded += (_, _) =>
        {
            Linked.PicksChanged += Update;
            Update();
        };
        Unloaded += (_, _) => Linked.PicksChanged -= Update;
        PointerEntered += (_, _) => Over(true);
        PointerExited += (_, _) => Over(false);
        PointerCanceled += (_, _) => Over(false);
    }

    /// <summary>The quest it marks, and its name for a screen reader.</summary>
    public void Show(string quest, string name)
    {
        (_quest, _name) = (quest, name);
        Update();
    }

    private void Over(bool over)
    {
        _over = over;
        Update();
    }

    // The mark is the session's: the button follows it (Linked.PicksChanged) rather than flipping by itself.
    protected override void OnToggle()
    {
        if (_quest is { } quest)
            Linked.RequestKeep(quest, "pane");
    }

    private void Update()
    {
        var marked = _quest is not null && Linked.Picks.Contains(_quest);
        IsChecked = marked;
        var colour = marked ? Linked.PickBrush(_quest) : null;
        _icon.Foreground = colour ?? Res("InkBrush");
        _fill.Foreground = _icon.Foreground;
        _fill.Visibility = marked ? Visibility.Visible : Visibility.Collapsed;
        _words.Text = marked ? ViewTexts.MarkedForRaid : ViewTexts.MarkForRaid;
        BorderBrush = colour ?? Res(_over ? "AmberBrush" : "LineStrongBrush");
        Background = colour is SolidColorBrush { Color: var c } ? Over((Windows.UI.Color)Application.Current.Resources["PanelColor"], c, 0.14) : Res("CardBrush");
        var tip = marked ? ViewTexts.MarkOffTip : ViewTexts.MarkTip;
        _tip.Content = Hint is null ? tip : tip + "\n" + Hint;
        AutomationProperties.SetName(this, marked ? ViewTexts.MarkedForRaidName(quest: _name) : ViewTexts.MarkForRaidName(quest: _name));
    }

    private static SolidColorBrush Over(Windows.UI.Color ground, Windows.UI.Color colour, double part)
    {
        byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * part);
        return new SolidColorBrush(Windows.UI.Color.FromArgb(255, Mix(ground.R, colour.R), Mix(ground.G, colour.G), Mix(ground.B, colour.B)));
    }

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];
}
