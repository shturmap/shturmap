using Shturmap.Game.Settings;

namespace Shturmap.Session;

/// <summary>The seven actions the optional global hotkeys run (docs/QUESTVIEW.md §17), in Settings' order.</summary>
public enum HotkeyAction
{
    Previous,
    Next,
    Pin,
    Pictures,
    Details,
    ZoomIn,
    ZoomOut,
}

/// <summary>A combination's modifiers, with RegisterHotKey's values (MOD_ALT 1, MOD_CONTROL 2, MOD_SHIFT 4).</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
}

/// <summary>
/// A global hotkey's combination: Ctrl, Alt or both, Shift if wanted, and one other key, as a Windows virtual-key code
/// (docs/QUESTVIEW.md §17). It is kept in shturmap.db, and named, as the game writes keys in Control.ini (Unity's key
/// codes, "LeftControl+LeftAlt+K"), so it is named as <see cref="GameKey.Name"/> names the game's keys and compared
/// with the game's bindings in the same words.
/// </summary>
public sealed record HotkeyCombination(HotkeyModifiers Modifiers, int Key)
{
    // Windows' virtual-key codes for the keys a combination may end in, with the game's names for them.
    private static readonly Dictionary<int, string> Codes = Build();

    private static Dictionary<int, string> Build()
    {
        var codes = new Dictionary<int, string>
        {
            [0x08] = "Backspace", [0x09] = "Tab", [0x0D] = "Return", [0x13] = "Pause", [0x20] = "Space",
            [0x21] = "PageUp", [0x22] = "PageDown", [0x23] = "End", [0x24] = "Home",
            [0x25] = "LeftArrow", [0x26] = "UpArrow", [0x27] = "RightArrow", [0x28] = "DownArrow",
            [0x2D] = "Insert", [0x2E] = "Delete", [0x91] = "ScrollLock",
            [0x6A] = "KeypadMultiply", [0x6B] = "KeypadPlus", [0x6D] = "KeypadMinus", [0x6E] = "KeypadPeriod", [0x6F] = "KeypadDivide",
            [0xBA] = "Semicolon", [0xBB] = "Equals", [0xBC] = "Comma", [0xBD] = "Minus", [0xBE] = "Period", [0xBF] = "Slash",
            [0xC0] = "BackQuote", [0xDB] = "LeftBracket", [0xDC] = "Backslash", [0xDD] = "RightBracket", [0xDE] = "Quote",
        };
        for (var c = 'A'; c <= 'Z'; c++)
            codes[c] = c.ToString();
        for (var d = 0; d <= 9; d++)
        {
            codes[0x30 + d] = "Alpha" + d;
            codes[0x60 + d] = "Keypad" + d;
        }
        for (var f = 1; f <= 15; f++)
            codes[0x6F + f] = "F" + f;
        return codes;
    }

    private static readonly Dictionary<string, int> Keys = Codes.ToDictionary(p => p.Value, p => p.Key, StringComparer.Ordinal);

    /// <summary>Whether <paramref name="key"/> (a virtual-key code) may end a combination.</summary>
    public static bool Known(int key) => Codes.ContainsKey(key);

    /// <summary>A combination Windows can be asked for: Ctrl or Alt held, and a known key.</summary>
    public bool Valid => (Modifiers & (HotkeyModifiers.Ctrl | HotkeyModifiers.Alt)) != 0 && Known(Key);

    /// <summary>The key alone, as the game writes it ("K", "PageUp").</summary>
    public string KeyCode => Codes.GetValueOrDefault(Key, "");

    /// <summary>As the game writes keys, modifiers first: "LeftControl+LeftAlt+K". Kept so in shturmap.db.</summary>
    public string Format()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Ctrl))
            parts.Add("LeftControl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt))
            parts.Add("LeftAlt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift))
            parts.Add("LeftShift");
        parts.Add(KeyCode);
        return string.Join("+", parts);
    }

    /// <summary>As the player reads it, in the words the game's keys are named in: "Ctrl+Alt+K".</summary>
    public string Name => new GameKey(Format()).Name;

    public override string ToString() => Format();

    /// <summary>A combination as <see cref="Format"/> writes it, or null for anything else (a value from an older or
    /// hand-edited file: the action keeps its default).</summary>
    public static HotkeyCombination? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var mods = HotkeyModifiers.None;
        int? key = null;
        foreach (var part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Modifier(part) is { } m)
                mods |= m;
            else if (key is null && Keys.TryGetValue(part, out var k))
                key = k;
            else
                return null;
        }
        return key is { } found && new HotkeyCombination(mods, found) is { Valid: true } combination ? combination : null;
    }

    /// <summary>A modifier as the game writes it, either side; AltGr is Ctrl and Alt, as Windows sends it.</summary>
    internal static HotkeyModifiers? Modifier(string code) => code switch
    {
        "LeftControl" or "RightControl" => HotkeyModifiers.Ctrl,
        "LeftAlt" or "RightAlt" => HotkeyModifiers.Alt,
        "AltGr" => HotkeyModifiers.Ctrl | HotkeyModifiers.Alt,
        "LeftShift" or "RightShift" => HotkeyModifiers.Shift,
        _ => null,
    };
}

/// <summary>The keyboard layout in use: the character a combination types on it, if any (Ctrl+Alt is AltGr on many
/// layouts: Ctrl+Alt+Q types @ on a German one). Asked of Windows in the app; made up in tests.</summary>
public interface IKeyboardLayout
{
    /// <summary>The character the combination types, or null where it types none.</summary>
    string? Types(HotkeyCombination combination);
}

/// <summary>
/// The optional global hotkeys' rules (docs/QUESTVIEW.md §17; DESIGN.md §2): the actions' defaults and settings, a
/// combination another action has, a clash with the game's bindings, and the raid's nearest order for previous and next.
/// Pure: the app registers, records and dispatches (GlobalHotkeys, MainWindow.Hotkeys).
/// </summary>
public static class Hotkeys
{
    /// <summary>On or off, in shturmap.db: "1" on; off unless ticked.</summary>
    public const string OnSetting = "hotkeys.on";

    public static IReadOnlyList<HotkeyAction> Actions { get; } = Enum.GetValues<HotkeyAction>();

    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt;

    /// <summary>The owner's defaults (2026-12-19), zoom on Page Up and Page Down (build ruling: Ctrl+Alt+= types ~ on a
    /// German layout).</summary>
    public static HotkeyCombination Default(HotkeyAction action) => action switch
    {
        HotkeyAction.Previous => new(CtrlAlt, 'K'),
        HotkeyAction.Next => new(CtrlAlt, 'J'),
        HotkeyAction.Pin => new(CtrlAlt, 'P'),
        HotkeyAction.Pictures => new(CtrlAlt, 'O'),
        HotkeyAction.Details => new(CtrlAlt, 'D'),
        HotkeyAction.ZoomIn => new(CtrlAlt, 0x21),
        HotkeyAction.ZoomOut => new(CtrlAlt, 0x22),
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };

    /// <summary>The action's own setting: "hotkeys.previous", "hotkeys.zoomIn".</summary>
    public static string Setting(HotkeyAction action)
    {
        var name = action.ToString();
        return "hotkeys." + char.ToLowerInvariant(name[0]) + name[1..];
    }

    /// <summary>Every action's combination from the settings: its own where kept and valid, else its default. A kept one
    /// that another action's already has gives way to the default, so no two actions share one.</summary>
    public static IReadOnlyDictionary<HotkeyAction, HotkeyCombination> Load(Func<string, string?> setting)
    {
        var map = new Dictionary<HotkeyAction, HotkeyCombination>();
        foreach (var action in Actions)
        {
            var kept = HotkeyCombination.Parse(setting(Setting(action)));
            map[action] = kept is not null && !map.ContainsValue(kept) ? kept : Default(action);
        }
        return map;
    }

    /// <summary>The other action that has <paramref name="combination"/> already, or null (`Already used for {action}.`).</summary>
    public static HotkeyAction? UsedBy(IReadOnlyDictionary<HotkeyAction, HotkeyCombination> map, HotkeyAction action, HotkeyCombination combination) =>
        map.Where(p => p.Key != action && p.Value == combination).Select(p => (HotkeyAction?)p.Key).FirstOrDefault();

    /// <summary>
    /// The game's bindings that clash with <paramref name="combination"/> (owner, 2026-12-19): the same key with the same
    /// modifiers, either side's. A binding of the key alone, or with other modifiers, does not: Windows takes the whole
    /// registered combination before the game sees its key. Mouse buttons and combinations of two other keys never clash.
    /// </summary>
    public static IReadOnlyList<GameKey> Clashes(HotkeyCombination combination, IReadOnlyList<GameKey> bound)
    {
        var clashes = new List<GameKey>();
        foreach (var key in bound)
        {
            var mods = HotkeyModifiers.None;
            var others = new List<string>();
            foreach (var code in key.Codes.Split('+', StringSplitOptions.RemoveEmptyEntries))
            {
                if (HotkeyCombination.Modifier(code) is { } m)
                    mods |= m;
                else
                    others.Add(code);
            }
            if (others.Count == 1 && others[0] == combination.KeyCode && mods == combination.Modifiers)
                clashes.Add(key);
        }
        return clashes;
    }

    /// <summary>For the diagnostics (§17, *What is kept and told*): "off", or "on" and each action's combination with its
    /// state, as the game writes keys; never a press.</summary>
    /// <param name="registered">Per action: true where Windows took it, false where it refused it.</param>
    public static string Describe(bool on, IReadOnlyDictionary<HotkeyAction, HotkeyCombination> map, IReadOnlyDictionary<HotkeyAction, bool> registered) =>
        !on ? "off"
            : "on; " + string.Join(", ", Actions.Select(a => $"{Setting(a)["hotkeys.".Length..]} {map[a]} "
                + (registered.TryGetValue(a, out var taken) ? taken ? "registered" : "refused" : "not asked")));

    /// <summary>
    /// The raid's quests in nearest order (§17, build ruling): the strip's quests, each by its nearest open placed
    /// objective's distance from the last fix; those without one after them in the strip's order. Before a first fix
    /// there are no candidates and the strip's order stands alone.
    /// </summary>
    /// <param name="strip">The quests the strip offers, in its order.</param>
    /// <param name="candidates">Open placed objectives measured from the fix, as Nearest has them.</param>
    public static IReadOnlyList<string> NearestOrder(IReadOnlyList<string> strip, IReadOnlyList<RaidCandidate> candidates)
    {
        var nearest = candidates.GroupBy(c => c.QuestId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Min(c => c.Distance), StringComparer.Ordinal);
        return strip.Select((quest, i) => (quest, i))
            .OrderBy(p => nearest.ContainsKey(p.quest) ? 0 : 1)
            .ThenBy(p => nearest.GetValueOrDefault(p.quest))
            .ThenBy(p => p.i)
            .Select(p => p.quest)
            .ToList();
    }

    /// <summary>The quest before or after <paramref name="shown"/> in <paramref name="order"/>, wrapping round at the
    /// ends; from the first (or last) where none is shown. Null where there is nothing to go to.</summary>
    public static string? Step(IReadOnlyList<string> order, string? shown, bool forward)
    {
        if (order.Count == 0)
            return null;
        var at = shown is null ? -1 : order.ToList().IndexOf(shown);
        var to = at < 0 ? (forward ? order[0] : order[^1]) : order[((at + (forward ? 1 : -1)) % order.Count + order.Count) % order.Count];
        return to == shown ? null : to;
    }
}
