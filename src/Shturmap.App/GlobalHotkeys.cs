using System.Runtime.InteropServices;
using Shturmap.Session;

namespace Shturmap.App;

/// <summary>
/// The optional global hotkeys (docs/DESIGN.md §2, *Optional global hotkeys*; docs/QUESTVIEW.md §17; owner, 2026-12-19):
/// the one file that asks Windows for key combinations, with RegisterHotKey, and gives them back with UnregisterHotKey.
/// Windows tells the main window of a registered combination's press with WM_HOTKEY, taken here through a subclass of
/// that window (comctl32's, its own window only, as App.WindowsEnd follows it). Nothing else: no keyboard hook, no other
/// key read, no key or input sent anywhere. <c>SafetyTests</c> allows RegisterHotKey in this file alone.
/// </summary>
internal sealed class GlobalHotkeys : IDisposable
{
    private const uint WmHotkey = 0x0312;
    private const uint NcDestroy = 0x0082;
    private const uint NoRepeat = 0x4000; // MOD_NOREPEAT: a held combination is one press
    private const nuint SubclassId = 2; // App.WindowsEnd's is 1

    private readonly nint _window;
    private readonly HashSet<int> _registered = [];
    private SubclassProc? _messages;

    public GlobalHotkeys(nint window)
    {
        _window = window;
        _messages = OnMessage;
        if (!SetWindowSubclass(window, _messages, SubclassId, 0))
        {
            _messages = null;
            AppLog.Warn("Global hotkeys: no window subclass, so a press can't reach Shturmap");
        }
    }

    /// <summary>A registered combination was pressed: its id.</summary>
    public event Action<int>? Pressed;

    /// <summary>Asks Windows for the combination under <paramref name="id"/>, giving back what that id had; false where
    /// Windows refused it (another program has it).</summary>
    public bool Register(int id, HotkeyCombination combination)
    {
        Unregister(id);
        if (_messages is null || !RegisterHotKey(_window, id, (uint)combination.Modifiers | NoRepeat, (uint)combination.Key))
            return false;
        _registered.Add(id);
        return true;
    }

    /// <summary>Gives the combination under <paramref name="id"/> back to Windows.</summary>
    public void Unregister(int id)
    {
        if (_registered.Remove(id))
            UnregisterHotKey(_window, id);
    }

    /// <summary>Every combination given back: switched off, and as Shturmap exits.</summary>
    public void UnregisterAll()
    {
        foreach (var id in _registered.ToList())
            Unregister(id);
    }

    public void Dispose()
    {
        UnregisterAll();
        if (_messages is not null)
            RemoveWindowSubclass(_window, _messages, SubclassId);
    }

    private nint OnMessage(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        if (message == WmHotkey)
        {
            Pressed?.Invoke((int)wParam);
            return 0;
        }
        if (message == NcDestroy && _messages is not null)
        {
            _registered.Clear();
            RemoveWindowSubclass(window, _messages, SubclassId);
        }
        return DefSubclassProc(window, message, wParam, lParam);
    }

    private delegate nint SubclassProc(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint window, SubclassProc proc, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint window, SubclassProc proc, nuint id);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
}

/// <summary>
/// The keyboard layout in use, asked of Windows (ToUnicodeEx, with a made-up key state and without changing the real
/// one): the character a combination would type, Ctrl+Alt standing for AltGr on many layouts (docs/QUESTVIEW.md §17,
/// build ruling). It only asks what a key would give; it reads no key and sends none.
/// </summary>
internal sealed class WindowsKeyboardLayout : IKeyboardLayout
{
    private const int Shift = 0x10, Control = 0x11, Menu = 0x12, LeftShift = 0xA0, LeftControl = 0xA2, LeftMenu = 0xA4;
    private const uint KeepState = 0x4; // Windows 10 1607 on: the keyboard's dead-key state stays as it was

    public string? Types(HotkeyCombination combination)
    {
        var layout = GetKeyboardLayout(0);
        var state = new byte[256];
        if (combination.Modifiers.HasFlag(HotkeyModifiers.Ctrl))
            state[Control] = state[LeftControl] = 0x80;
        if (combination.Modifiers.HasFlag(HotkeyModifiers.Alt))
            state[Menu] = state[LeftMenu] = 0x80;
        if (combination.Modifiers.HasFlag(HotkeyModifiers.Shift))
            state[Shift] = state[LeftShift] = 0x80;
        var scan = MapVirtualKeyEx((uint)combination.Key, 0, layout);
        var buffer = new char[8];
        var n = ToUnicodeEx((uint)combination.Key, scan, state, buffer, buffer.Length, KeepState, layout);
        // A dead key (n < 0) types its accent with the next key: still a character it takes.
        var count = n < 0 ? 1 : n;
        if (count <= 0)
            return null;
        var typed = new string(buffer, 0, Math.Min(count, buffer.Length));
        return typed.Any(c => !char.IsControl(c)) ? typed : null;
    }

    [DllImport("user32.dll")]
    private static extern nint GetKeyboardLayout(uint thread);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyEx(uint code, uint mapType, nint layout);

    // Unicode: the buffer is UTF-16, as many chars as it says (an ANSI char[] was half the size Windows wrote into).
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(uint key, uint scan, byte[] state, [Out] char[] buffer, int size, uint flags, nint layout);
}
