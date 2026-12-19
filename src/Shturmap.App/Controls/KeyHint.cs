using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Shturmap.App.Controls;

/// <summary>
/// A global hotkey's combination under its control's word, 11 Muted (docs/QUESTVIEW.md §17, *Key hints*): only while the
/// hotkeys are on; off, the control shows its word alone. The combination is also the control's accelerator key for
/// accessibility.
/// </summary>
internal static class KeyHint
{
    private const string Wrap = "keyhint";

    /// <summary>Shows <paramref name="hint"/> under the control's content, or takes it away where null.</summary>
    public static void Show(ContentControl control, string? hint)
    {
        var word = control.Content as UIElement;
        if (control.Content is StackPanel { Tag: Wrap } old)
        {
            word = old.Children[0];
            if (old.Children.Count > 1 && old.Children[1] is TextBlock shown && shown.Text == hint)
                return;
            old.Children.Clear();
        }
        AutomationProperties.SetAcceleratorKey(control, hint ?? "");
        // The word leaves the control before it stands anywhere else: an element has one parent.
        control.Content = null;
        if (hint is null)
        {
            control.Content = word;
            return;
        }
        var stack = new StackPanel { Tag = Wrap, HorizontalAlignment = HorizontalAlignment.Center };
        if (word is not null)
            stack.Children.Add(word);
        stack.Children.Add(Hint(hint));
        control.Content = stack;
    }

    /// <summary>The hint's own words: 11 Muted, centred under the word.</summary>
    public static TextBlock Hint(string hint)
    {
        var text = Wiki.Text(hint, 11, "MutedBrush");
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.TextWrapping = TextWrapping.Wrap;
        return text;
    }
}
