using Microsoft.UI.Xaml;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Core;
using Shturmap.Core.Raid;
using Shturmap.Session;

namespace Shturmap.App;

/// <summary>
/// The shortcuts named at the top of the window while the global hotkeys are on (docs/QUESTVIEW.md §17, *The shortcuts at
/// the top*; owner, 2026-12-22): in the status bar between its words and the lights, or on a line of its own under it where
/// the bar hasn't the room. Which of the two is decided for the longest the bar says, so nothing moves during a raid.
/// </summary>
public sealed partial class MainWindow
{
    // Whether they stand in the bar; kept, so a word more or less doesn't move them back and forth (StatusBarFit.Words).
    private bool _shortcutsInBar = true;

    // What the line says now, and its width with everything that works, whatever the view: drawn again only on a change.
    private string _shortcutsDrawn = "";
    private double _shortcutsDrawnWidth;
    private double _shortcutsDrawnScale;
    private double _shortcutsNeeded;
    private (string Key, double Width) _shortcutsAll = ("", 0);
    private (object? Data, double Scale, double Raid, double Fix) _statusLongest;

    // The pictures of the quest shown, asked once per quest and data.
    private (string? Quest, object? Data, bool Any) _shortcutPictures;

    private bool ShortcutsOn => ViewModel.HotkeysOn && ViewModel.HotkeyLabels;

    private bool HotkeyWorks(HotkeyAction action) => HintOf(action) is not null;

    private void OnHotkeyLabelsClick(object sender, RoutedEventArgs e)
    {
        var on = !ViewModel.HotkeyLabels;
        _session.SetSetting(ShortcutLabels.Setting, on ? "1" : "0");
        Study.Ui("settings.hotkeyLabels", ("on", on));
        ViewModel.HotkeyLabels = on;
        ShowShortcuts();
    }

    // What each action would act on now: the same conditions as RunHotkey's.
    private ShortcutView ShortcutViewNow()
    {
        if (_snapshot is not { Data: { } data } s)
            return new ShortcutView(false, false, false, false, false, false);
        var quest = PaneQuest;
        if (_shortcutPictures.Quest != quest || !ReferenceEquals(_shortcutPictures.Data, data))
            _shortcutPictures = (quest, data, quest is not null && _session.QuestPictureSets(data, quest).Any(set => set.Pictures.Count > 0));
        var raid = ViewModel.InRaid;
        return new ShortcutView(
            Steps: raid && PaneOpen && QuestTabs.Step(TabsNow(s, data, quests: false), forward: true) is not null,
            Mark: quest is not null && !_questsChosen && !_deskChosen,
            Tick: raid && _raidNext is not null,
            Pictures: _pictures is not null || PicturesPlaceNow is not null && _shortcutPictures.Any,
            Details: raid ? PaneOpen || _raidPane.Offered : !_deskChosen && (PaneOpen || QuestToOpen(s) is not null),
            Zoom: MapShows);
    }

    /// <summary>The line again where the view, the combinations or the switches changed.</summary>
    private void ShowShortcuts()
    {
        var useful = ShortcutsOn ? ShortcutLabels.Useful(ShortcutViewNow(), HotkeyWorks) : [];
        var said = string.Join("; ", useful.Select(a => ViewTexts.ShortcutSpoken(action: HotkeyName(a), combination: _hotkeyMap[a].Name)));
        if (said != _shortcutsDrawn || _shortcutsDrawnScale != TextScale.Effective)
        {
            _shortcutsDrawn = said;
            _shortcutsDrawnScale = TextScale.Effective;
            var labels = ShortcutLabels.Labels(useful, _hotkeyMap);
            foreach (var line in new[] { ShortcutsInBar, ShortcutsUnderBar })
            {
                line.Show(labels, said.Length > 0 ? ViewTexts.ShortcutsSpoken(shortcuts: said) : "");
                TextScale.Probe(line);
            }
            _shortcutsDrawnWidth = WidthOf(labels);
        }
        FitStatusBar();
    }

    // The room the shortcuts take in the bar with everything that works, so the place doesn't follow the view.
    private double ShortcutsWidth()
    {
        var works = Hotkeys.Actions.Where(HotkeyWorks).ToList();
        var key = string.Join(' ', works.Select(a => _hotkeyMap[a].Format())) + TextScale.Effective + UiLanguage.Culture.Name;
        if (_shortcutsAll.Key != key)
        {
            _shortcutsAll = (key, WidthOf(ShortcutLabels.Labels(works, _hotkeyMap)));
        }
        return _shortcutsAll.Width;
    }

    private static double WidthOf(IReadOnlyList<ShortcutLabel> labels)
    {
        var probe = new ShortcutLine();
        probe.Show(labels, "");
        TextScale.Probe(probe);
        probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return Math.Ceiling(probe.DesiredSize.Width);
    }

    // The widest the raid's words and the last fix get: the longest map's name and two-digit minutes, an underground fix.
    private (double Raid, double Fix) StatusLongest()
    {
        var data = _snapshot?.Data;
        if (!ReferenceEquals(_statusLongest.Data, data) || _statusLongest.Scale != TextScale.Effective || _statusLongest.Fix <= 0)
        {
            var now = DateTime.Now;
            var state = new RaidState { Phase = RaidPhase.InRaid, Side = RaidSide.Pmc, RaidStartedAt = now.AddMinutes(-50) };
            var raid = data is null ? 0 : Planning.Maps(data).Select(m => StatusWidth(RaidStatus.Text(state, m.Name, now))).DefaultIfEmpty(0).Max();
            var fix = StatusWidth(AppTexts.StatusFix(age: FixAge.Text(TimeSpan.FromSeconds(59)), floor: AppTexts.StatusFloorGround, height: (-12).ToString("0", UiLanguage.Culture)));
            _statusLongest = (data, TextScale.Effective, raid, fix);
        }
        return (_statusLongest.Raid, _statusLongest.Fix);
    }

    /// <summary>
    /// Where the shortcuts stand, from <see cref="FitStatusBar"/>, which counts everything else in the bar: in the bar where
    /// the longest it says leaves them their width, else under it. The line under the bar keeps its place while the view has
    /// no shortcut, so the map keeps its height. Returns the width they take from the bar now, their gap included.
    /// </summary>
    /// <param name="before">The bar's width up to the raid's words.</param>
    /// <param name="after">The lights with their words, the buttons and the gaps around them.</param>
    private double PlaceShortcuts(double before, double after)
    {
        var on = ShortcutsOn;
        if (on)
        {
            var (raid, fix) = StatusLongest();
            var needed = before + Math.Max(raid, StatusWidth(ViewModel.RaidText)) + StatusSpacing + Math.Max(fix, StatusWidth(ViewModel.FixText))
                + StatusSpacing + ShortcutsWidth() + StatusSpacing + after;
            _shortcutsNeeded = needed;
            _shortcutsInBar = StatusBarFit.Words(_shortcutsInBar, StatusBar.ActualWidth, needed);
        }
        var shown = on && _shortcutsInBar && _shortcutsDrawn.Length > 0;
        ShortcutsInBar.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        ShortcutsStrip.Visibility = on && !_shortcutsInBar ? Visibility.Visible : Visibility.Collapsed;
        ShortcutsUnderBar.Visibility = _shortcutsDrawn.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        return shown ? _shortcutsDrawnWidth + StatusSpacing : 0;
    }

    // Where there is room for it, "· Reading" has its place free before the lights, so the shortcuts stand still when it comes.
    private void PlaceShortcutsClear(double spare)
    {
        var reading = ViewModel.ScreenshotReading ? 0 : StatusWidth(AppTexts.StatusScreenshotsReading) + LightGap - 2;
        var right = Math.Floor(Math.Clamp(spare, 0, reading));
        if (Math.Abs(ShortcutsInBar.Margin.Right - right) >= 1)
            ShortcutsInBar.Margin = new Thickness(0, 0, right, 0);
    }
}
