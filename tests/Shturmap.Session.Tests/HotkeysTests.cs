using Shturmap.Game.Settings;

namespace Shturmap.Session.Tests;

// The optional global hotkeys' rules (docs/QUESTVIEW.md §17): defaults, combinations kept and read back, duplicates, a
// clash with the game's bindings from a hand-written Control.ini with made-up bindings, the keyboard layout's character
// through a made-up layout, and the raid's nearest order. Every id is made up.
public class HotkeysTests
{
    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt;

    [Fact]
    public void The_defaults_are_the_owners_and_zoom_is_on_page_up_and_page_down()
    {
        Assert.Equal(
            ["LeftControl+LeftAlt+K", "LeftControl+LeftAlt+J", "LeftControl+LeftAlt+P", "LeftControl+LeftAlt+O", "LeftControl+LeftAlt+D",
             "LeftControl+LeftAlt+PageUp", "LeftControl+LeftAlt+PageDown"],
            Hotkeys.Actions.Select(a => Hotkeys.Default(a).Format()));
        Assert.Equal(Hotkeys.Actions.Count, Hotkeys.Actions.Select(Hotkeys.Default).Distinct().Count());
        Assert.All(Hotkeys.Actions, a => Assert.True(Hotkeys.Default(a).Valid));
        Assert.Equal("Ctrl+Alt+K", Hotkeys.Default(HotkeyAction.Previous).Name);
    }

    [Fact]
    public void Each_action_has_its_own_setting()
    {
        Assert.Equal("hotkeys.previous", Hotkeys.Setting(HotkeyAction.Previous));
        Assert.Equal("hotkeys.zoomIn", Hotkeys.Setting(HotkeyAction.ZoomIn));
        Assert.Equal("hotkeys.on", Hotkeys.OnSetting);
    }

    [Theory]
    [InlineData("LeftControl+LeftAlt+K", CtrlAlt, 'K')]
    [InlineData("LeftAlt+LeftShift+F5", HotkeyModifiers.Alt | HotkeyModifiers.Shift, 0x74)]
    [InlineData("LeftControl+Alpha7", HotkeyModifiers.Ctrl, 0x37)]
    [InlineData("RightControl+RightAlt+Equals", CtrlAlt, 0xBB)]
    [InlineData("AltGr+Q", CtrlAlt, 'Q')]
    public void A_combination_reads_back_as_kept(string text, HotkeyModifiers mods, int key) =>
        Assert.Equal(new HotkeyCombination(mods, key), HotkeyCombination.Parse(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("K")] // no Ctrl or Alt
    [InlineData("LeftShift+K")]
    [InlineData("LeftControl+LeftAlt")] // no key
    [InlineData("LeftControl+K+J")] // two keys
    [InlineData("LeftControl+Mouse3")]
    [InlineData("Ctrl+Alt+K")] // a shown name, not a kept one
    public void Anything_else_is_no_combination(string? text) => Assert.Null(HotkeyCombination.Parse(text));

    [Fact]
    public void A_kept_combination_wins_over_the_default_unless_another_action_has_it()
    {
        var kept = new Dictionary<string, string>
        {
            ["hotkeys.previous"] = "LeftControl+LeftAlt+F1",
            ["hotkeys.next"] = "LeftControl+LeftAlt+F1", // the same as previous: next keeps its default
            ["hotkeys.pin"] = "nonsense",
        };
        var map = Hotkeys.Load(kept.GetValueOrDefault);
        Assert.Equal("LeftControl+LeftAlt+F1", map[HotkeyAction.Previous].Format());
        Assert.Equal(Hotkeys.Default(HotkeyAction.Next), map[HotkeyAction.Next]);
        Assert.Equal(Hotkeys.Default(HotkeyAction.Pin), map[HotkeyAction.Pin]);
    }

    [Fact]
    public void A_combination_another_action_has_is_refused_with_its_name()
    {
        var map = Hotkeys.Load(_ => null);
        Assert.Equal(HotkeyAction.Pin, Hotkeys.UsedBy(map, HotkeyAction.Details, Hotkeys.Default(HotkeyAction.Pin)));
        Assert.Null(Hotkeys.UsedBy(map, HotkeyAction.Pin, Hotkeys.Default(HotkeyAction.Pin)));
        Assert.Null(Hotkeys.UsedBy(map, HotkeyAction.Pin, new HotkeyCombination(CtrlAlt, 'X')));
    }

    // A hand-written Control.ini with made-up bindings, read as the app reads it.
    private static readonly IReadOnlyList<GameKey> Bound = GameKeys("""
        { "keyBindings": [
          { "keyName": "MadeUpLean", "variants": [ { "keyCode": ["K"] }, { "keyCode": [] } ] },
          { "keyName": "MadeUpMenu", "variants": [ { "keyCode": ["LeftControl", "LeftAlt", "P"] }, { "keyCode": ["P", "RightAlt", "RightControl"] } ] },
          { "keyName": "MadeUpCrouch", "variants": [ { "keyCode": ["J", "LeftControl"] } ] },
          { "keyName": "MadeUpShout", "variants": [ { "keyCode": ["LeftShift", "O"] } ] },
          { "keyName": "MadeUpFire", "variants": [ { "keyCode": ["Mouse0"] } ] },
          { "keyName": "MadeUpChord", "variants": [ { "keyCode": ["D", "F"] } ] }
        ] }
        """);

    private static IReadOnlyList<GameKey> GameKeys(string control)
    {
        var folder = Directory.CreateTempSubdirectory("shturmap-hotkeys-");
        try
        {
            File.WriteAllText(Path.Combine(folder.FullName, "Control.ini"), control);
            return new GameSettingsReader(new Shturmap.Game.Install.WindowsGameEnvironment()).Read(folder.FullName).BoundKeys;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void Only_the_game_binding_the_same_combination_clashes()
    {
        // Ctrl+Alt+P bound as it is, and with the right-hand modifiers.
        Assert.Equal(["LeftControl+LeftAlt+P", "P+RightAlt+RightControl"],
            Hotkeys.Clashes(Hotkeys.Default(HotkeyAction.Pin), Bound).Select(k => k.Codes));
        // K alone is no clash: Windows takes Ctrl+Alt+K before the game sees the K.
        Assert.Empty(Hotkeys.Clashes(Hotkeys.Default(HotkeyAction.Previous), Bound));
        // Shift+O is other modifiers; Ctrl+J only one of the two; D is only half of a chord.
        Assert.Empty(Hotkeys.Clashes(Hotkeys.Default(HotkeyAction.Pictures), Bound));
        Assert.Empty(Hotkeys.Clashes(Hotkeys.Default(HotkeyAction.Next), Bound));
        Assert.Empty(Hotkeys.Clashes(Hotkeys.Default(HotkeyAction.Details), Bound));
        Assert.Equal(["J+LeftControl"], Hotkeys.Clashes(new HotkeyCombination(HotkeyModifiers.Ctrl, 'J'), Bound).Select(k => k.Codes));
        Assert.Empty(Hotkeys.Clashes(Hotkeys.Default(HotkeyAction.Next), []));
    }

    // Made-up layouts after the German and US ones: what Ctrl+Alt (AltGr) types on them, and nothing else.
    private sealed class Layout(Dictionary<int, string> altGr) : IKeyboardLayout
    {
        public string? Types(HotkeyCombination combination) =>
            combination.Modifiers == CtrlAlt ? altGr.GetValueOrDefault(combination.Key) : null;
    }

    private static readonly Layout German = new(new()
    {
        ['Q'] = "@", ['E'] = "€", ['M'] = "µ", [0x32] = "²", [0x33] = "³", [0x37] = "{", [0x38] = "[", [0x39] = "]", [0x30] = "}",
        [0xDB] = "\\", [0xBB] = "~", [0xE2] = "|",
    });

    private static readonly Layout Us = new([]);

    [Fact]
    public void No_default_types_a_character_on_a_german_or_us_layout()
    {
        foreach (var layout in new[] { German, Us })
            Assert.All(Hotkeys.Actions, a => Assert.Null(layout.Types(Hotkeys.Default(a))));
        // The mock-up's zoom on Ctrl+Alt+= would have typed ~ on a German layout: the build ruling's reason.
        Assert.Equal("~", German.Types(new HotkeyCombination(CtrlAlt, 0xBB)));
    }

    [Fact]
    public void The_diagnostics_say_on_or_off_and_each_combination_with_its_state()
    {
        var map = Hotkeys.Load(_ => null);
        Assert.Equal("off", Hotkeys.Describe(false, map, new Dictionary<HotkeyAction, bool>()));
        var registered = Hotkeys.Actions.ToDictionary(a => a, a => a != HotkeyAction.Pictures);
        var said = Hotkeys.Describe(true, map, registered);
        Assert.StartsWith("on; previous LeftControl+LeftAlt+K registered, next LeftControl+LeftAlt+J registered", said);
        Assert.Contains("pictures LeftControl+LeftAlt+O refused", said);
        Assert.EndsWith("zoomOut LeftControl+LeftAlt+PageDown registered", said);
    }

    private static RaidCandidate At(string quest, double distance) => new(quest, "o-" + quest + distance, distance, 0, 0);

    [Fact]
    public void Nearest_order_goes_by_each_quests_nearest_objective_then_the_strip()
    {
        string[] strip = ["q-shown", "q-after", "q-pick", "q-far"];
        var order = Hotkeys.NearestOrder(strip, [At("q-far", 300), At("q-pick", 40), At("q-pick", 500), At("q-shown", 120)]);
        Assert.Equal(["q-pick", "q-shown", "q-far", "q-after"], order);
        // Before a first fix: the strip's order alone.
        Assert.Equal(strip, Hotkeys.NearestOrder(strip, []));
    }

    [Fact]
    public void Previous_and_next_wrap_round_and_do_nothing_with_nothing_to_go_to()
    {
        string[] order = ["q-a", "q-b", "q-c"];
        Assert.Equal("q-b", Hotkeys.Step(order, "q-a", forward: true));
        Assert.Equal("q-a", Hotkeys.Step(order, "q-c", forward: true));
        Assert.Equal("q-c", Hotkeys.Step(order, "q-a", forward: false));
        // Nothing shown, or the shown quest not in the strip: from the first or the last.
        Assert.Equal("q-a", Hotkeys.Step(order, null, forward: true));
        Assert.Equal("q-c", Hotkeys.Step(order, "q-other", forward: false));
        Assert.Null(Hotkeys.Step(["q-a"], "q-a", forward: true));
        Assert.Null(Hotkeys.Step([], "q-a", forward: true));
    }
}
