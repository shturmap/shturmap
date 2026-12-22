namespace Shturmap.Session.Tests;

// Which shortcuts the top of the window names (docs/QUESTVIEW.md §17, *The shortcuts at the top*): per view, with a
// combination refused, and with several sets of modifiers.
public class ShortcutLabelsTests
{
    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt;

    private static readonly ShortcutView Raid = new(Steps: true, Mark: true, Tick: true, Pictures: true, Details: true, Zoom: true);

    private static readonly IReadOnlyDictionary<HotkeyAction, HotkeyCombination> Defaults = Hotkeys.Actions.ToDictionary(a => a, Hotkeys.Default);

    private static string Line(IReadOnlyList<HotkeyAction> actions, IReadOnlyDictionary<HotkeyAction, HotkeyCombination> map) =>
        string.Join(" | ", ShortcutLabels.Labels(actions, map).Select(l =>
            (l.Head is { } head ? head.ModifierNames + " + " : "") + l.Key.KeyName + " " + l.Action + (l.Pair is { } pair ? " " + pair.KeyName : "")));

    [Fact]
    public void A_raid_with_the_pane_open_names_them_all_under_one_head()
    {
        var useful = ShortcutLabels.Useful(Raid, _ => true);
        Assert.Equal(Hotkeys.Actions, useful);
        Assert.Equal("Ctrl+Alt + K Previous J | P Pin | T Tick | O Pictures | D Details | PageUp ZoomIn PageDown", Line(useful, Defaults));
    }

    [Fact]
    public void Only_what_does_something_in_the_view_is_named()
    {
        // Plan with a quest shown: no steps. Its details closed: only what opens them and the zoom. The desk: nothing.
        Assert.Equal([HotkeyAction.Pin, HotkeyAction.Pictures, HotkeyAction.Details, HotkeyAction.ZoomIn, HotkeyAction.ZoomOut],
            ShortcutLabels.Useful(Raid with { Steps = false, Tick = false }, _ => true));
        Assert.Equal([HotkeyAction.Details, HotkeyAction.ZoomIn, HotkeyAction.ZoomOut],
            ShortcutLabels.Useful(new(false, false, false, false, Details: true, Zoom: true), _ => true));
        Assert.Empty(ShortcutLabels.Useful(new(false, false, false, false, false, false), _ => true));
    }

    [Fact]
    public void A_refused_combination_is_left_out_and_its_pair_stands_alone()
    {
        var useful = ShortcutLabels.Useful(Raid, a => a is not (HotkeyAction.Pictures or HotkeyAction.Next or HotkeyAction.ZoomIn));
        Assert.Equal("Ctrl+Alt + K Previous | P Pin | T Tick | D Details | PageDown ZoomOut", Line(useful, Defaults));
        // The first of a pair refused: the other bears the head.
        Assert.Equal("Ctrl+Alt + J Next", Line([HotkeyAction.Next], Defaults));
    }

    [Fact]
    public void Each_set_of_modifiers_has_its_own_head_and_a_pair_across_two_is_split()
    {
        var mixed = new Dictionary<HotkeyAction, HotkeyCombination>(Defaults)
        {
            [HotkeyAction.Pin] = new(HotkeyModifiers.Ctrl, 0x76),
            [HotkeyAction.Pictures] = new(HotkeyModifiers.Alt, 0x77),
            [HotkeyAction.ZoomIn] = new(HotkeyModifiers.Ctrl, 0x21),
            [HotkeyAction.ZoomOut] = new(HotkeyModifiers.Ctrl, 0x22),
        };
        Assert.Equal("Ctrl+Alt + K Previous J | T Tick | D Details | Ctrl + F7 Pin | PageUp ZoomIn PageDown | Alt + F8 Pictures", Line(Hotkeys.Actions, mixed));
        mixed[HotkeyAction.ZoomOut] = new(CtrlAlt | HotkeyModifiers.Shift, 0x22);
        Assert.Equal("Ctrl + PageUp ZoomIn | Ctrl+Alt+Shift + PageDown ZoomOut", Line([HotkeyAction.ZoomIn, HotkeyAction.ZoomOut], mixed));
    }

    [Fact]
    public void The_players_own_keys_are_named_and_the_switch_has_its_own_setting()
    {
        var map = new Dictionary<HotkeyAction, HotkeyCombination>(Defaults) { [HotkeyAction.Details] = new(CtrlAlt | HotkeyModifiers.Shift, 'G') };
        Assert.Equal("Ctrl+Alt+Shift + G Details", Line([HotkeyAction.Details], map));
        Assert.Equal("hotkeys.labels", ShortcutLabels.Setting);
        Assert.DoesNotContain(Hotkeys.Actions, a => Hotkeys.Setting(a) == ShortcutLabels.Setting);
    }
}
