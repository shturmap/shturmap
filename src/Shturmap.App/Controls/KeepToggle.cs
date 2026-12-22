using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Shturmap.App.Controls;

/// <summary>
/// The marker on a quest: marks it for the coming raid (in a colour of its own on the map, first in the rail) until it is
/// clicked again, the quest is done or the marks are taken off (docs/DESIGN.md, "Picks"; owner, 2026-12-22). It stands at
/// the right end of a quest's row, always, as high as the row: muted, ink on Raised under the pointer, in the mark's
/// colour once marked. A click on it is never also a click on the row. On a card it is framed like a button.
/// </summary>
public sealed partial class KeepToggle : Grid
{
    public static readonly DependencyProperty QuestIdProperty = DependencyProperty.Register(
        nameof(QuestId), typeof(string), typeof(KeepToggle), new PropertyMetadata(null, (d, _) => ((KeepToggle)d).Update()));

    public static readonly DependencyProperty FramedProperty = DependencyProperty.Register(
        nameof(Framed), typeof(bool), typeof(KeepToggle), new PropertyMetadata(false, (d, _) => ((KeepToggle)d).Update()));

    // Segoe Fluent Icons "Highlight": a highlighter.
    private readonly FontIcon _icon = new() { Glyph = char.ConvertFromUtf32(0xE7E6), FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    // "HighlightFill" under it: a marked quest's highlighter is filled (docs/QUESTVIEW.md §15).
    private readonly FontIcon _fill = new() { Glyph = char.ConvertFromUtf32(0xE891), FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    // One tooltip for the marker's whole life, its words changed in place; giving ToolTipService a new tooltip at each
    // update ended the app in a raid
    // (2026-11-15: COMException E_FAIL from ToolTipService.SetToolTip, under Linked.Refocus).
    private readonly ToolTip _tip = new();
    private bool _over;

    public KeepToggle()
    {
        Width = 34;
        MinHeight = 28;
        Children.Add(_fill);
        Children.Add(_icon);
        ToolTipService.SetToolTip(this, _tip);
        Loaded += (_, _) =>
        {
            Linked.PicksChanged += Update;
            Update();
        };
        Unloaded += (_, _) =>
        {
            Linked.PicksChanged -= Update;
        };
        PointerEntered += (_, _) =>
        {
            _over = true;
            Update();
        };
        PointerExited += (_, _) =>
        {
            _over = false;
            Update();
        };
        // Handled here, so the row under it doesn't also take the click as "keep the card".
        Tapped += (_, e) =>
        {
            e.Handled = true;
            if (QuestId is { } quest)
                Linked.RequestKeep(quest, Framed ? "card" : "row");
        };
        DoubleTapped += (_, e) => e.Handled = true;
        // Its tooltip in the language in use.
        SaidAgain.OnLanguage(this, Update);
    }

    public string? QuestId
    {
        get => (string?)GetValue(QuestIdProperty);
        set => SetValue(QuestIdProperty, value);
    }

    /// <summary>In a frame like a button (on cards).</summary>
    public bool Framed
    {
        get => (bool)GetValue(FramedProperty);
        set => SetValue(FramedProperty, value);
    }

    private static readonly Brush Clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    private static Brush Resource(string key) => (Brush)Application.Current.Resources[key];

    private void Update()
    {
        var kept = QuestId is not null && Linked.Picks.Contains(QuestId);
        _icon.Foreground = kept ? Linked.PickBrush(QuestId) : Resource(_over ? "InkBrush" : "MutedBrush");
        _fill.Foreground = _icon.Foreground;
        _fill.Visibility = kept ? Visibility.Visible : Visibility.Collapsed;
        // Transparent, not without one: a panel without a ground isn't under the pointer.
        Background = _over && !Framed ? Resource("RaisedBrush") : Clear;
        if (Framed)
        {
            Width = 30;
            Height = 28;
            VerticalAlignment = VerticalAlignment.Top;
            BorderThickness = new Thickness(1);
            BorderBrush = kept ? Linked.PickBrush(QuestId) : Resource("LineBrush");
            _icon.FontSize = _fill.FontSize = 14;
        }
        _tip.Content = kept ? ViewTexts.MarkOffRowTip : ViewTexts.MarkRowTip;
    }
}
