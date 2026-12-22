using Shturmap.Game.Settings;

namespace Shturmap.Session;

/// <summary>What the view on screen has for the global hotkeys to act on, as MainWindow.Hotkeys runs them.</summary>
/// <param name="Steps">In a raid with the pane open, another tab to go to.</param>
/// <param name="Mark">A quest shown that can be marked.</param>
/// <param name="Tick">In a raid, an objective NEXT names.</param>
/// <param name="Pictures">Pictures open, or a quest shown that has some.</param>
/// <param name="Details">A pane to close, or one to open.</param>
/// <param name="Zoom">A map shows.</param>
public sealed record ShortcutView(bool Steps, bool Mark, bool Tick, bool Pictures, bool Details, bool Zoom);

/// <summary>One label: a shortcut, or the two of a pair around one word (previous and next, zoom in and out).</summary>
/// <param name="Head">The modifiers it stands under, where the label begins them; else null.</param>
public sealed record ShortcutLabel(HotkeyAction Action, HotkeyCombination Key, HotkeyCombination? Pair, HotkeyCombination? Head);

/// <summary>
/// The shortcuts named at the top of the window while the global hotkeys are on (docs/QUESTVIEW.md §17, *The shortcuts at
/// the top*; owner, 2026-12-22): only those that do something in the view on screen, one head per set of modifiers.
/// Pure: the app draws and places them (Controls.ShortcutLine, MainWindow.Shortcuts).
/// </summary>
public static class ShortcutLabels
{
    /// <summary>Shown or not, in shturmap.db: "0" off; on unless unticked.</summary>
    public const string Setting = "hotkeys.labels";

    /// <summary>The actions that do something now, in Settings' order.</summary>
    /// <param name="works">Whether Windows gave the action its combination.</param>
    public static IReadOnlyList<HotkeyAction> Useful(ShortcutView view, Func<HotkeyAction, bool> works) =>
        Hotkeys.Actions.Where(action => works(action) && action switch
        {
            HotkeyAction.Previous or HotkeyAction.Next => view.Steps,
            HotkeyAction.Pin => view.Mark,
            HotkeyAction.Tick => view.Tick,
            HotkeyAction.Pictures => view.Pictures,
            HotkeyAction.Details => view.Details,
            _ => view.Zoom,
        }).ToList();

    /// <summary>The labels in reading order: those with the same modifiers together, the first of them bearing the head; a
    /// pair is one label where both work and share their modifiers.</summary>
    public static IReadOnlyList<ShortcutLabel> Labels(IReadOnlyList<HotkeyAction> actions, IReadOnlyDictionary<HotkeyAction, HotkeyCombination> map)
    {
        var labels = new List<ShortcutLabel>();
        // GroupBy keeps the order each set of modifiers first comes in.
        foreach (var group in actions.GroupBy(a => map[a].Modifiers))
        {
            var head = true;
            var with = group.ToHashSet();
            foreach (var action in group)
            {
                if (action is HotkeyAction.Next && with.Contains(HotkeyAction.Previous) || action is HotkeyAction.ZoomOut && with.Contains(HotkeyAction.ZoomIn))
                    continue;
                HotkeyAction? other = action switch { HotkeyAction.Previous => HotkeyAction.Next, HotkeyAction.ZoomIn => HotkeyAction.ZoomOut, _ => null };
                labels.Add(new ShortcutLabel(action, map[action], other is { } o && with.Contains(o) ? map[o] : null, head ? map[action] : null));
                head = false;
            }
        }
        return labels;
    }
}
