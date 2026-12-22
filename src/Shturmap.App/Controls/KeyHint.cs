using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Shturmap.App.Controls;

/// <summary>
/// A global hotkey's combination at the end of its control's tooltip (docs/QUESTVIEW.md §17): only while the hotkeys are
/// on. It is also the control's accelerator key for accessibility.
/// </summary>
internal static class KeyHint
{
    /// <summary>The tooltip's words, then <paramref name="hint"/> on a line of its own; with neither, no tooltip.</summary>
    public static void Tip(Control control, string? words, string? hint)
    {
        AutomationProperties.SetAcceleratorKey(control, hint ?? "");
        var said = words is not null && hint is not null ? words + "\n" + hint : words ?? hint;
        // One tooltip for the control's life, its words changed in place, as KeepToggle keeps its own.
        if (ToolTipService.GetToolTip(control) is not ToolTip tip)
        {
            if (said is null)
                return;
            ToolTipService.SetToolTip(control, tip = new ToolTip());
        }
        tip.Content = said;
        tip.IsEnabled = said is not null;
    }
}
