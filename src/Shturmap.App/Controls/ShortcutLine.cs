using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>
/// The shortcuts named in one line (docs/QUESTVIEW.md §17, *The shortcuts at the top*): the modifiers once, then a keycap
/// with a short word each. It takes no clicks and no Tab stop, and a screen reader reads it as one text. Too long for its
/// room it wraps, between shortcuts.
/// </summary>
public sealed partial class ShortcutLine : Grid
{
    private readonly WrapRow _row = new() { HorizontalSpacing = 14, VerticalSpacing = 2 };

    public ShortcutLine()
    {
        IsHitTestVisible = false;
        _row.HorizontalAlignment = HorizontalAlignment.Right;
        _row.VerticalAlignment = VerticalAlignment.Center;
        Children.Add(_row);
    }

    /// <summary>The labels to draw, and what a screen reader says for them.</summary>
    public void Show(IReadOnlyList<ShortcutLabel> labels, string spoken)
    {
        AutomationProperties.SetName(this, spoken);
        _row.Children.Clear();
        foreach (var label in labels)
        {
            // The modifiers stay with the first key they belong to when the line wraps.
            var part = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            if (label.Head is { } head)
            {
                part.Margin = new Thickness(_row.Children.Count > 0 ? 6 : 0, 0, 0, 0);
                part.Children.Add(Word(ViewTexts.ShortcutHead(modifiers: head.ModifierNames)));
            }
            part.Children.Add(Cap(label.Key));
            part.Children.Add(Word(WordOf(label)));
            if (label.Pair is { } pair)
                part.Children.Add(Cap(pair));
            _row.Children.Add(part);
        }
    }

    private static string WordOf(ShortcutLabel label) => label.Action switch
    {
        HotkeyAction.Previous => label.Pair is null ? ViewTexts.HotkeyPrevious : ViewTexts.ShortcutQuests,
        HotkeyAction.Next => ViewTexts.HotkeyNext,
        HotkeyAction.Pin => ViewTexts.ShortcutMark,
        HotkeyAction.Tick => ViewTexts.ShortcutTick,
        HotkeyAction.Pictures => ViewTexts.HotkeyPictures,
        HotkeyAction.Details => ViewTexts.HotkeyDetails,
        HotkeyAction.ZoomIn => label.Pair is null ? ViewTexts.HotkeyZoomIn : ViewTexts.ShortcutZoom,
        _ => ViewTexts.HotkeyZoomOut,
    };

    private static TextBlock Word(string text) => new()
    {
        Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, FontStretch = Windows.UI.Text.FontStretch.SemiCondensed, CharacterSpacing = 40,
        Foreground = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Center, TextLineBounds = TextLineBounds.Tight,
    };

    private static Border Cap(HotkeyCombination combination)
    {
        var key = Word(combination.KeyCode switch
        {
            "PageUp" => ViewTexts.ShortcutPageUp,
            "PageDown" => ViewTexts.ShortcutPageDown,
            _ => combination.KeyName,
        });
        key.Foreground = Res("InkBrush");
        key.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border
        {
            MinWidth = 20, MinHeight = 18, Padding = new Thickness(5, 0, 5, 0), BorderThickness = new Thickness(1),
            BorderBrush = Res("LineStrongBrush"), Background = Res("CardBrush"), VerticalAlignment = VerticalAlignment.Center, Child = key,
        };
    }

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    // One text: the caps and words inside are not read apart.
    private sealed partial class Peer(ShortcutLine line) : FrameworkElementAutomationPeer(line)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(ShortcutLine);

        protected override IList<AutomationPeer> GetChildrenCore() => [];

        protected override bool IsControlElementCore() => true;

        protected override bool IsContentElementCore() => true;
    }
}
