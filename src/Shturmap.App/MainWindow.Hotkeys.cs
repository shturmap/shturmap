using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.App.Controls;
using Shturmap.Game.Settings;
using Shturmap.Session;
using Windows.System;
using Windows.UI.Core;

namespace Shturmap.App;

/// <summary>
/// The optional global hotkeys (docs/QUESTVIEW.md §17; DESIGN.md §2, *Optional global hotkeys*; owner, 2026-12-19): off
/// unless ticked in Settings; on, each action's combination asked of Windows through <see cref="GlobalHotkeys"/>, every one
/// given back when switched off and as Shturmap exits. Settings' rows, the clash and layout warnings, the refusal's line
/// and start notice, the key hints under the controls while on, help's rows, and the actions, each run through the code
/// its control's click calls. A press is neither logged nor counted: the actions say what they did as their clicks do.
/// </summary>
public sealed partial class MainWindow
{
    private GlobalHotkeys? _globalHotkeys;
    private readonly IKeyboardLayout _keyboardLayout = new WindowsKeyboardLayout();
    private Dictionary<HotkeyAction, HotkeyCombination> _hotkeyMap = Hotkeys.Actions.ToDictionary(a => a, Hotkeys.Default);

    // Per action, while on: true where Windows took its combination, false where it refused it.
    private readonly Dictionary<HotkeyAction, bool> _hotkeyRegistered = [];

    // The row whose box waits for a combination; meanwhile nothing is registered, so the combination reaches the box.
    private HotkeyAction? _hotkeyRecording;

    // A combination just refused in place because another action has it: the row, and that action.
    private (HotkeyAction Row, HotkeyAction Other)? _hotkeyUsed;

    private bool _hotkeysLoaded;

    private sealed record HotkeyRow(Button Box, TextBlock BoxWords, Button Reset, TextBlock State, StackPanel Lines);

    private readonly Dictionary<HotkeyAction, HotkeyRow> _hotkeyRows = [];

#if DEVTOOLS
    // Developer scripts never ask Windows: every combination counts as taken but those `hotkey refuse` names, and the
    // game's bindings may be made up (`hotkey game`).
    private bool _hotkeysFake;
    private readonly HashSet<HotkeyAction> _hotkeysFakeRefused = [];
    private IReadOnlyList<GameKey>? _hotkeysFakeGame;
#endif

    private static string HotkeyName(HotkeyAction action) => action switch
    {
        HotkeyAction.Previous => ViewTexts.HotkeyPrevious,
        HotkeyAction.Next => ViewTexts.HotkeyNext,
        HotkeyAction.Pin => ViewTexts.HotkeyPin,
        HotkeyAction.Tick => ViewTexts.HotkeyTick,
        HotkeyAction.Pictures => ViewTexts.HotkeyPictures,
        HotkeyAction.Details => ViewTexts.HotkeyDetails,
        HotkeyAction.ZoomIn => ViewTexts.HotkeyZoomIn,
        _ => ViewTexts.HotkeyZoomOut,
    };

    /// <summary>At the first snapshot: the kept combinations and switch; on, each asked of Windows, a refusal told once.</summary>
    private void LoadHotkeysOnce()
    {
        if (_hotkeysLoaded)
            return;
        _hotkeysLoaded = true;
        _hotkeyMap = new Dictionary<HotkeyAction, HotkeyCombination>(Hotkeys.Load(_session.GetSetting));
        ViewModel.HotkeysOn = _session.GetSetting(Hotkeys.OnSetting) == "1";
        ApplyHotkeys(start: true);
    }

    private void OnHotkeysClick(object sender, RoutedEventArgs e)
    {
        var on = !ViewModel.HotkeysOn;
        _session.SetSetting(Hotkeys.OnSetting, on ? "1" : "0");
        Study.Ui("settings.hotkeys", ("on", on));
        ViewModel.HotkeysOn = on;
        _hotkeyUsed = null;
        ApplyHotkeys();
    }

    /// <summary>
    /// Every combination given back, then, while on and no box records, each asked of Windows again; the rows, hints and
    /// help follow. At a start, the first refused combination brings a notice.
    /// </summary>
    private void ApplyHotkeys(bool start = false)
    {
        _globalHotkeys?.UnregisterAll();
        var was = new Dictionary<HotkeyAction, bool>(_hotkeyRegistered);
        _hotkeyRegistered.Clear();
        if (ViewModel.HotkeysOn && _hotkeyRecording is null && !_stopped)
        {
            foreach (var action in Hotkeys.Actions)
            {
                var combination = _hotkeyMap[action];
                var taken = RegisterHotkey(action, combination);
                _hotkeyRegistered[action] = taken;
                if (!was.TryGetValue(action, out var before) || before != taken)
                    AppLog.Info(taken ? $"Global hotkeys: {combination} registered for {action}" : $"Global hotkeys: Windows refused {combination} for {action}");
            }
            // One notice, for the first refused; Settings' rows say each.
            if (start && Hotkeys.Actions.Where(a => !_hotkeyRegistered[a]).Take(1).ToList() is [var refused])
                ShowNotice(ViewTexts.HotkeyRefusedNotice(combination: _hotkeyMap[refused].Name, action: HotkeyName(refused)));
        }
        else if (was.Count > 0)
        {
            AppLog.Info(_hotkeyRecording is null ? "Global hotkeys: all given back" : "Global hotkeys: given back while a combination is recorded");
        }
        ShowHotkeyRows();
        ShowKeyHints();
        ShowHelpHotkeys();
    }

    private bool RegisterHotkey(HotkeyAction action, HotkeyCombination combination)
    {
#if DEVTOOLS
        if (_hotkeysFake)
            return !_hotkeysFakeRefused.Contains(action);
#endif
        if (_globalHotkeys is null)
        {
            _globalHotkeys = new GlobalHotkeys(WinRT.Interop.WindowNative.GetWindowHandle(this));
            _globalHotkeys.Pressed += id => DispatcherQueue.TryEnqueue(() =>
            {
                if (id >= 1 && id <= Hotkeys.Actions.Count)
                    RunHotkey(Hotkeys.Actions[id - 1]);
            });
        }
        return _globalHotkeys.Register((int)action + 1, combination);
    }

    /// <summary>As Shturmap exits: every combination given back.</summary>
    private void EndHotkeys()
    {
        _globalHotkeys?.Dispose();
        _globalHotkeys = null;
    }

    // ---- the actions ----

    /// <summary>A registered combination pressed: its action, as its control's click runs it; nothing where there is
    /// nothing to act on.</summary>
    private void RunHotkey(HotkeyAction action)
    {
        if (_stopped || !ViewModel.HotkeysOn || _snapshot is not { } s)
            return;
        var inRaid = ViewModel.InRaid;
        switch (action)
        {
            case HotkeyAction.Previous or HotkeyAction.Next:
                // Through the raid's tabs as they stand; the first press opens a closed pane as it was.
                if (!inRaid || s.Data is not { } known)
                    return;
                if (!PaneOpen)
                    OpenPane("hotkey");
                else if (QuestTabs.Step(TabsNow(s, known, quests: false), action == HotkeyAction.Next) is { } to)
                {
                    if (to.Next)
                        FollowNext("hotkey");
                    else
                        ShowInPane(to.QuestId, "hotkey");
                }
                break;
            case HotkeyAction.Pin:
                // Marks or unmarks the quest shown (docs/QUESTVIEW.md §17); Quests has no marks (§15).
                if ((_questsChosen || _deskChosen ? null : PaneQuest) is { } shown)
                    _ = _session.TogglePickAsync(shown, "hotkey");
                break;
            case HotkeyAction.Tick:
                _ = TickNearestAsync();
                break;
            case HotkeyAction.Pictures:
                if (_pictures is not null)
                {
                    ClosePictures("button");
                    return;
                }
                if (PaneQuest is { } quest && s.Data is { } data
                    && _session.QuestPictureSets(data, quest).SelectMany(set => set.Pictures).FirstOrDefault() is { } first)
                    AskPictures(quest, first, null, "pane");
                break;
            case HotkeyAction.Details:
                if (!inRaid && _deskChosen)
                    return;
                if (PaneOpen)
                    ClosePane("hotkey");
                else
                    OpenPane("hotkey");
                break;
            case HotkeyAction.ZoomIn or HotkeyAction.ZoomOut:
                if (MapShows)
                    ZoomBy(action == HotkeyAction.ZoomIn ? 1.5 : 1 / 1.5, "button");
                break;
        }
    }

    private readonly NearestTick _nearestTick = new();
    private bool _nearestTicking;

    /// <summary>
    /// The objective NEXT names, ticked as its box's click ticks it, or the last such tick taken off (§17, *Tick the nearest
    /// objective*), and a short notice of it, standing as long as the same keys undo it. Nothing without a NEXT.
    /// </summary>
    private async Task TickNearestAsync()
    {
        // A press while one is still written waits for nothing: it is dropped.
        if (_nearestTicking || _snapshot is not { } s || !ViewModel.InRaid)
            return;
        static ObjectiveView? Of(SessionSnapshot s, string id) => s.Objectives.FirstOrDefault(o => o.ObjectiveId == id && QuestActive(s, o.QuestId));
        // What the window shows, if it is still open in the newest snapshot.
        var next = _raidNext is { } shown && Of(s, shown.ObjectiveId) is { Done: false } ? shown.ObjectiveId : null;
        if (_nearestTick.Press(next, id => Of(s, id) is { Done: true }) is not { } act || Of(s, act.ObjectiveId) is not { } about)
            return;
        _nearestTicking = true;
        try
        {
            await _session.ToggleTickAsync(act.ObjectiveId, "hotkey");
        }
        finally
        {
            _nearestTicking = false;
        }
        var words = about.Short ?? about.Text;
        ShowNotice(act.Undo ? ViewTexts.NoticeTickUndone(objective: words, quest: about.QuestName)
            : ViewTexts.NoticeTicked(objective: words, quest: about.QuestName, combination: _hotkeyMap[HotkeyAction.Tick].Name), NearestTick.UndoWindow);
    }

    // The map buttons' column as wide as its widest: 36 DIP squares, or + and − with their combinations under them.
    private double MapButtonsWidth()
    {
        var widest = 36.0;
        foreach (var button in new[] { ZoomInButton, ZoomOutButton })
        {
            if (button.Content is StackPanel)
            {
                button.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
                widest = Math.Max(widest, Math.Ceiling(button.DesiredSize.Width));
            }
        }
        return widest;
    }

    // Where a map shows (§17): not under the desk, a quest's pictures over it, or Quests' middle without its map.
    private bool MapShows => !_deskChosen && _pictures is not { Place: not PicturesPlace.Quests }
        && (!_questsChosen || _questMiddle == Session.QuestMiddle.Map);

    // ---- the key hints ----

    // A combination Windows refused works nowhere, so no hint names it (build ruling, 2026-12-19).
    private string? HintOf(HotkeyAction action) =>
        ViewModel.HotkeysOn && _hotkeyRegistered.GetValueOrDefault(action, true) ? _hotkeyMap[action].Name : null;

    /// <summary>The combinations under their controls' words while on (§17, *Key hints*); off, none.</summary>
    private void ShowKeyHints()
    {
        KeyHint.Show(QuestPictures.BackButton, HintOf(HotkeyAction.Pictures));
        KeyHint.Show(PlanPictures.BackButton, HintOf(HotkeyAction.Pictures));
        KeyHint.Show(QuestDetailsButton, HintOf(HotkeyAction.Details));
        // × and the marking button have no room for one: their tooltips end with it.
        PlanQuestPane.SayCloseTip(HintOf(HotkeyAction.Details));
        QuestsQuestPane.SayCloseTip(HintOf(HotkeyAction.Details));
        MarkButton.Hint = HintOf(HotkeyAction.Pin);
        foreach (var (button, action) in new[] { (ZoomInButton, HotkeyAction.ZoomIn), (ZoomOutButton, HotkeyAction.ZoomOut) })
        {
            var hint = HintOf(action);
            KeyHint.Show(button, hint);
            // The map's buttons are 36 DIP squares; with a hint they grow to their words.
            if (hint is null)
            {
                button.ClearValue(FrameworkElement.WidthProperty);
                button.ClearValue(FrameworkElement.HeightProperty);
                button.ClearValue(Control.PaddingProperty);
            }
            else
            {
                button.Width = double.NaN;
                button.Height = double.NaN;
                button.MinWidth = 36;
                button.MinHeight = 36;
                button.Padding = new Thickness(6, 3, 6, 3);
            }
        }
        PlaceInsideGrid();
        PlanQuestPane.ShowLine(RaidLine());
    }

    /// <summary>Help: while on, a heading of their own after KEYS and each action with its combination; off, one line.</summary>
    private void ShowHelpHotkeys()
    {
        HelpHotkeys.Children.Clear();
        if (!ViewModel.HotkeysOn)
        {
            HelpHotkeys.Children.Add(new TextBlock { Text = ViewTexts.HelpHotkeysOff, TextWrapping = TextWrapping.Wrap });
            return;
        }
        HelpHotkeys.Children.Add(new TextBlock { Text = ViewTexts.HelpHotkeysHeading, Style = (Style)Application.Current.Resources["EyebrowText"] });
        var rows = new Grid { ColumnSpacing = 12, RowSpacing = 4 };
        rows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        foreach (var action in Hotkeys.Actions)
        {
            rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var cap = new Border
            {
                BorderBrush = Resource("LineStrongBrush"), BorderThickness = new Thickness(1), Padding = new Thickness(6, 1, 6, 1),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock { Text = _hotkeyMap[action].Name, Style = (Style)Application.Current.Resources["StatusText"] },
            };
            Grid.SetRow(cap, rows.RowDefinitions.Count - 1);
            rows.Children.Add(cap);
            var name = new TextBlock { Text = HotkeyName(action), TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(name, rows.RowDefinitions.Count - 1);
            Grid.SetColumn(name, 1);
            rows.Children.Add(name);
        }
        HelpHotkeys.Children.Add(rows);
    }

    // ---- Settings' rows ----

    private void ShowHotkeyRows()
    {
        if (_hotkeyRows.Count == 0)
            MakeHotkeyRows();
        var bound = GameBoundKeys();
        foreach (var action in Hotkeys.Actions)
        {
            var row = _hotkeyRows[action];
            var combination = _hotkeyMap[action];
            var recording = _hotkeyRecording == action;
            row.BoxWords.Text = recording ? ViewTexts.SettingsHotkeysRecording : combination.Name;
            row.BoxWords.Foreground = Resource(recording ? "MutedBrush" : "InkBrush");
            row.Box.BorderBrush = Resource(recording ? "AmberBrush" : "LineStrongBrush");
            AutomationProperties.SetName(row.Box, ViewTexts.SettingsHotkeysBoxName(action: HotkeyName(action), combination: combination.Name));
            row.State.Text = Caps.Of(!ViewModel.HotkeysOn || !_hotkeyRegistered.TryGetValue(action, out var taken) ? ViewTexts.SettingsHotkeysOff
                : taken ? ViewTexts.SettingsHotkeysRegistered : ViewTexts.SettingsHotkeysRefused);
            row.State.Foreground = Resource(ViewModel.HotkeysOn && _hotkeyRegistered.TryGetValue(action, out var ok) && !ok ? "AmberBrush" : "MutedBrush");

            row.Lines.Children.Clear();
            if (_hotkeyUsed is { } used && used.Row == action)
                row.Lines.Children.Add(HotkeyNote(ViewTexts.SettingsHotkeysUsed(action: HotkeyName(used.Other)), "InkBrush"));
            if (ViewModel.HotkeysOn && _hotkeyRegistered.TryGetValue(action, out var given) && !given)
                row.Lines.Children.Add(HotkeyNote(ViewTexts.HotkeyRefusedNote, "InkBrush"));
            // The game's bindings are looked at only while the hotkeys are on (README, what it reads).
            if (ViewModel.HotkeysOn && Hotkeys.Clashes(combination, bound) is { Count: > 0 } clashes)
                row.Lines.Children.Add(HotkeyWarning(ViewTexts.HotkeyGameClash(combination: clashes[0].Name)));
            if (_keyboardLayout.Types(combination) is { } typed)
                row.Lines.Children.Add(HotkeyWarning(ViewTexts.HotkeyTypes(character: typed)));
            row.Lines.Visibility = row.Lines.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private IReadOnlyList<GameKey> GameBoundKeys()
    {
#if DEVTOOLS
        if (_hotkeysFakeGame is { } fake)
            return fake;
#endif
        return _snapshot?.GameBoundKeys ?? [];
    }

    private static TextBlock HotkeyNote(string text, string brush) =>
        new() { Text = text, Style = (Style)Application.Current.Resources["NoteText"], Foreground = Resource(brush), TextWrapping = TextWrapping.Wrap };

    // A warning under a row: NoteText beside a dotted 2 DIP Amber rule, as the answers' state needs stand (§6, §17).
    private static Grid HotkeyWarning(string text)
    {
        var frame = new Grid { Margin = new Thickness(0, 2, 0, 0) };
        frame.Children.Add(new Line
        {
            X1 = 1, Y1 = 0, X2 = 1, Y2 = 1, Stretch = Stretch.Fill, Stroke = Resource("AmberBrush"), StrokeThickness = 2,
            StrokeDashArray = new DoubleCollection { 1, 1 }, HorizontalAlignment = HorizontalAlignment.Left,
        });
        var words = HotkeyNote(text, "InkBrush");
        words.Margin = new Thickness(10, 1, 0, 1);
        frame.Children.Add(words);
        return frame;
    }

    private void MakeHotkeyRows()
    {
        foreach (var action in Hotkeys.Actions)
        {
            var grid = new Grid { ColumnSpacing = 10 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = new TextBlock { Text = HotkeyName(action), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            grid.Children.Add(name);
            var words = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13 };
            var box = new Button
            {
                Content = words, MinWidth = 130, MaxWidth = 170, Padding = new Thickness(8, 3, 8, 3), HorizontalContentAlignment = HorizontalAlignment.Left,
                BorderBrush = Resource("LineStrongBrush"), CornerRadius = new CornerRadius(0), VerticalAlignment = VerticalAlignment.Center,
            };
            box.Click += (_, _) => StartRecording(action);
            box.PreviewKeyDown += (_, e) => RecordKey(action, e);
            box.LostFocus += (_, _) =>
            {
                if (_hotkeyRecording == action)
                    EndRecording();
            };
            Grid.SetColumn(box, 1);
            grid.Children.Add(box);
            var reset = new Button
            {
                Content = ViewTexts.SettingsHotkeysReset, Padding = new Thickness(8, 3, 8, 3), BorderBrush = Resource("LineStrongBrush"),
                CornerRadius = new CornerRadius(0), VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(reset, ViewTexts.SettingsHotkeysReset + " " + HotkeyName(action));
            reset.Click += (_, _) => SetHotkey(action, Hotkeys.Default(action));
            Grid.SetColumn(reset, 2);
            grid.Children.Add(reset);
            var state = new TextBlock
            {
                Style = (Style)Application.Current.Resources["StatusText"], MaxWidth = 96, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(state, 3);
            grid.Children.Add(state);
            var lines = new StackPanel { Spacing = 2, Visibility = Visibility.Collapsed };
            var row = new StackPanel { Spacing = 3 };
            row.Children.Add(grid);
            row.Children.Add(lines);
            HotkeyRows.Children.Add(row);
            _hotkeyRows[action] = new HotkeyRow(box, words, reset, state, lines);
        }
    }

    // ---- recording a combination ----

    private void StartRecording(HotkeyAction action)
    {
        _hotkeyUsed = null;
        _hotkeyRecording = action;
        // Nothing registered meanwhile, so the combination pressed reaches the box, its own included.
        ApplyHotkeys();
    }

    private void EndRecording()
    {
        _hotkeyRecording = null;
        ApplyHotkeys();
    }

    private void RecordKey(HotkeyAction action, KeyRoutedEventArgs e)
    {
        if (_hotkeyRecording != action)
            return;
        e.Handled = true;
        var key = e.Key;
        if (key == VirtualKey.Escape)
        {
            EndRecording();
            return;
        }
        if (key is VirtualKey.Control or VirtualKey.Menu or VirtualKey.Shift or VirtualKey.LeftControl or VirtualKey.RightControl
            or VirtualKey.LeftMenu or VirtualKey.RightMenu or VirtualKey.LeftShift or VirtualKey.RightShift or VirtualKey.LeftWindows or VirtualKey.RightWindows)
            return;
        static bool Down(VirtualKey k) => InputKeyboardSource.GetKeyStateForCurrentThread(k).HasFlag(CoreVirtualKeyStates.Down);
        var mods = (Down(VirtualKey.Control) ? HotkeyModifiers.Ctrl : 0) | (Down(VirtualKey.Menu) ? HotkeyModifiers.Alt : 0)
                   | (Down(VirtualKey.Shift) ? HotkeyModifiers.Shift : 0);
        Record(action, new HotkeyCombination(mods, (int)key));
    }

    /// <summary>A combination pressed in a recording box: kept unless it lacks Ctrl or Alt (the box waits on) or another
    /// action has it (refused in place).</summary>
    private void Record(HotkeyAction action, HotkeyCombination combination)
    {
        if (!combination.Valid)
            return;
        _hotkeyRecording = null;
        SetHotkey(action, combination);
        _hotkeyRows[action].Box.Focus(FocusState.Programmatic);
    }

    private void SetHotkey(HotkeyAction action, HotkeyCombination combination)
    {
        _hotkeyUsed = null;
        if (Hotkeys.UsedBy(_hotkeyMap, action, combination) is { } other)
            _hotkeyUsed = (action, other);
        else if (_hotkeyMap[action] != combination)
        {
            _hotkeyMap[action] = combination;
            _session.SetSetting(Hotkeys.Setting(action), combination.Format());
            Study.Ui("settings.hotkey", ("action", action.ToString()), ("combination", combination.Format()));
        }
        ApplyHotkeys();
    }

    private string HotkeysDiagnostics() => Hotkeys.Describe(ViewModel.HotkeysOn, _hotkeyMap, _hotkeyRegistered);

#if DEVTOOLS
    /// <summary>
    /// The developer script's "hotkey" (docs/QUESTVIEW.md §17): never asking Windows, the tick, a combination recorded or
    /// reset as its row does, a refusal, a start's registration, made-up game bindings, settings opened for a still, and an
    /// action run as a press runs it.
    /// </summary>
    internal async Task<string> DevHotkey(string act, IReadOnlyList<string> args)
    {
        _hotkeysFake = true;
        HotkeyAction? Named(int i) => i < args.Count && Enum.TryParse<HotkeyAction>(args[i], ignoreCase: true, out var a) ? a : null;
        switch (act)
        {
            case "on" or "off":
                if (ViewModel.HotkeysOn != (act == "on"))
                    OnHotkeysClick(HotkeysTick, new RoutedEventArgs());
                break;
            case "refuse":
                if (Named(0) is not { } refused)
                    return "hotkey refuse: no such action";
                _hotkeysFakeRefused.Add(refused);
                ApplyHotkeys();
                break;
            case "start":
                // As at a start with hotkeys on: every combination asked again, a refusal told by a notice.
                _hotkeyRegistered.Clear();
                ApplyHotkeys(start: true);
                break;
            case "record":
                if (Named(0) is not { } row)
                    return "hotkey record: no such action";
                if (args.Count < 2)
                {
                    StartRecording(row);
                    break;
                }
                if (HotkeyCombination.Parse(args[1]) is not { } combination)
                    return $"hotkey record: {args[1]} is no combination";
                Record(row, combination);
                break;
            case "reset":
                if (Named(0) is not { } reset)
                    return "hotkey reset: no such action";
                SetHotkey(reset, Hotkeys.Default(reset));
                break;
            case "game":
                _hotkeysFakeGame = args.Select(a => new GameKey(a)).ToList();
                ApplyHotkeys();
                break;
            case "settings":
                if (args.Count > 0 && args[0] == "close")
                    SettingsFlyout.Hide();
                else if (!SettingsFlyout.IsOpen && !await OpenSettingsForSnapshotAsync())
                    return "hotkey settings: settings didn't open";
                break;
            case "help":
                // Help, for its list of the combinations under KEYS (help.png), settings closed first.
                if (args.Count > 0 && args[0] == "close")
                    HelpFlyout.Hide();
                else if (!HelpFlyout.IsOpen)
                {
                    SettingsFlyout.Hide();
                    if (!await OpenForSnapshotAsync(HelpFlyout, HelpButton))
                        return "hotkey help: help didn't open";
                }
                break;
            default:
                if (!Enum.TryParse<HotkeyAction>(act, ignoreCase: true, out var action))
                    return $"hotkey {act}: not known";
                // A refused combination never arrives.
                if (_hotkeyRegistered.GetValueOrDefault(action))
                    RunHotkey(action);
                break;
        }
        return $"hotkey {act} {string.Join(' ', args)}".TrimEnd() + ": " + HotkeysDiagnostics()
            + (_hotkeyUsed is { } used ? $"; {used.Row} refused, used for {used.Other}" : "");
    }
#endif
}
