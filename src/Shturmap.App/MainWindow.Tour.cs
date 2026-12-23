using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Core;
using Shturmap.Core.Navigation;
using Shturmap.Core.Text;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Settings;
using Shturmap.Map;
using Shturmap.Session;
using Path = Microsoft.UI.Xaml.Shapes.Path;
using Point = Windows.Foundation.Point;
using Rect = Windows.Foundation.Rect;

namespace Shturmap.App;

// The tour (owner, 2026-10-09: "a proper first-time-opening tour of the app ... later accessible through the help menu";
// from the panel, the briefing (A) told through an example raid (B), with first-time lines (E); docs/DESIGN.md §4,
// "Screen anatomy", *The tour*). Seven chapters from docs/tour.md over the real window: the rest dims, the parts a chapter
// is about are cut out of the dim and framed with the map sheet's corner marks, which glide from part to part; the
// chapter's title decodes in a band at the map's foot as the cue's does; and an example is staged on the map by the app's
// own drawing, from the cache, as What's New's previews are: nothing is bundled (§3), and nothing of the player's
// changes. It starts by itself at a first start, in help's place, outside a raid; a raid closes it and it comes back
// after, at its chapter; help brings it back. With Windows' animation effects off, and in snapshots, each chapter shows
// its end at once.
public sealed partial class MainWindow
{
    private const string TourPreviewPrefix = "tour:";
    private const string FirstRaidSetting = "firstRaid";
    private const string FirstFixSetting = "firstFix";
    // The tour in the language it was last read in (TourChapters).
    private (string Language, IReadOnlyList<Tour.Chapter> Chapters)? _tourChapters;
    private int _tourAt = -1;
    // A raid closed the tour at this chapter: it comes back there once the raid is over.
    private int? _tourResume;
    private bool _tourChecked;
    private bool _tourMotion;
    // Counts the stages shown, and the cut-outs set: a stage's later steps stop once another has begun.
    private int _tourRun;
    private int _tourHolesRun;
    private List<Rect> _tourHoles = [];
    // The cut-outs as drawn this moment, mid-glide too: the next move starts from here.
    private List<Rect> _tourDrawn = [];
    private Func<List<Rect>>? _tourHolesNow;
    private bool _tourCue;
    private DispatcherQueueTimer? _tourTitleTimer;
    private Path? _tourPointer;
    private Point _tourPointerAt;
    private TourExampleSet? _tourExample;
    // The game data the chapter on screen was staged from.
    private GameData? _tourStagedWith;
    // The view of the player's own map when the tour opened: every map the tour stages gives it back as it was. Kept
    // apart from the previews' own, which a stage beginning while the last one's map is still coming back would take
    // from the staged view.
    private (Shturmap.Core.Maps.MapPoint Center, double Zoom)? _tourRestore;

    /// <summary>"--tour &lt;n&gt;" (snapshots): opens the tour at its n-th chapter, at the chapter's end.</summary>
    public int? TourOnStart { get; set; }

    private bool TourOpen => _tourAt >= 0;

    // The tour in the language in use, read again when that has changed (Rules.BuiltDocs): a switch shows at the next
    // chapter, and at once while the tour is up (OnTourLanguageChanged).
    private IReadOnlyList<Tour.Chapter> TourChapters
    {
        get
        {
            var language = UiLanguage.Code;
            if (_tourChapters is { } known && known.Language == language)
                return known.Chapters;
            var chapters = LoadTour(language);
            _tourChapters = (language, chapters);
            return chapters;
        }
    }

    // Its translation where the language has one with the English tour's chapters, else the English tour; the
    // pseudo-language's accented (docs/LANGUAGES.md, "Layout check").
    private static IReadOnlyList<Tour.Chapter> LoadTour(string language)
    {
        static IReadOnlyList<Tour.Chapter>? Read(string? name) =>
            BuiltDoc(name) is { } text ? Tour.Parse(text).Where(c => Tour.Stages.Contains(c.Stage)).ToList() : null;
        var chapters = Tour.InLanguage(Read(BuiltDocs.Tour) ?? [], Read(BuiltDocs.TranslationOf(BuiltDocs.Tour, language)));
        return language == UiLanguage.Pseudo ? Tour.Map(chapters, PseudoText.Of) : chapters;
    }

    // Once the app has its data: at a first start the tour, in help's place, outside a raid; one a raid closed comes back
    // after it, at its chapter; "--tour <n>" opens it for a snapshot. Never in the website demo.
    private void ShowTourWhenDue(SessionSnapshot s)
    {
        if (s.Data is null || DemoMode)
            return;
        if (TourOpen)
        {
            // The game data came anew (in another language after a switch): the chapter's example is staged again from
            // it, so its names are the new data's (review of 2026-10-10: the example raid card kept the English names).
            if (!ReferenceEquals(s.Data, _tourStagedWith))
            {
                _tourExample = null;
                ShowChapter(_tourAt);
            }
            return;
        }
        if (TourOnStart is { } n)
        {
            TourOnStart = null;
            _tourChecked = _helpShownOnce = true;
            OpenTour(n - 1, "snapshot");
            return;
        }
        if (SnapshotMode || WhileInRaid.Waits(s.Raid.Phase))
            return;
        if (_tourResume is { } at)
        {
            _tourResume = null;
            OpenTour(at, "resume");
            return;
        }
        if (_tourChecked)
            return;
        _tourChecked = true;
        if (!Tour.StartsByItself(_session.GetSetting(Tour.SeenSetting), _session.GetSetting("help.seen")))
            return;
        // A first start: the tour takes help's place, and the first raid and the first position each get their line.
        _helpShownOnce = true;
        _session.SetSetting(FirstRaidSetting, "due");
        _session.SetSetting(FirstFixSetting, "due");
        OpenTour(0, "start");
    }

    private void OpenTour(int at, string how)
    {
        if (TourChapters.Count == 0 || TourLayer.XamlRoot is null || ReportOpen)
            return;
        // A run that takes pictures opens it only when asked ("--tour <n>"), or again after a raid closed it: its pictures
        // are of the view asked for, whatever else asks (release QA pass of 2026-10-19, F3: the quest's and the desk's
        // pictures showed chapter 1 in one run of the layout check, opened with no one asking for it).
        if (SnapshotMode && how is not ("snapshot" or "resume"))
        {
            AppLog.Info($"Tour not opened ({how}): a snapshot run opens it only with --tour");
            return;
        }
        // Never in a raid (review of 2026-10-09: help's links and What's New opened it there): it covers the window. TAKE
        // THE TOUR is hidden then; a SHOW ME in help's text, or a What's New line, says why nothing opens.
        if (ViewModel.RaidHoldsBack)
        {
            if (how is "showme" or "whatsnew" or "help")
                ShowNotice(AppTexts.NoticeTourWaits);
            return;
        }
        at = Math.Clamp(at, 0, TourChapters.Count - 1);
        // The tour stages its chapters on the map and Plan's rail: the desk gives them their place back.
        LeaveDesk("tour");
        if (HelpFlyout.IsOpen)
            HelpFlyout.Hide();
        if (SettingsFlyout.IsOpen)
            SettingsFlyout.Hide();
        _cards.CloseAll();
        _tourMotion = !SnapshotMode && new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
        // The tour owns the map from here until it ends (Rules.PreviewOwner): what the pointer asked for and that hasn't
        // come yet is dropped, a preview showing ends with the chapter's own stage (EndTourStage), and Follow my position
        // stands still, since each chapter frames its example itself (owner, 2026-10-15, on the tour:5 line: "the
        // highlight does weird movements and highlights the wrong things sometimes"; MapView.FollowHeld).
        _previewTimer?.Stop();
        _previewWanted = null;
        // A What's New line held keeps its preview up with the pointer away from the card: it ends as the tour opens, and
        // lets go (Rules.WhatsNew.Click; owner, 2026-10-27, D4 B).
        if (_previewing?.StartsWith(WhatsNewPreviewPrefix, StringComparison.Ordinal) == true)
            EndPreview(restore: true);
        _tourHoldsFollow = true;
        HoldFollow();
        if (!TourOpen)
        {
            Study.Ui("tour.open", ("how", how), ("chapter", at + 1));
            // How it opened, in the app log too: the study log is off in the runs that take pictures.
            AppLog.Info($"Tour opened ({how}) at chapter {at + 1}");
            // Null where no map was drawn yet (a first start): the map then comes back fitted, not at the camera's default.
            _tourRestore = _previewing is not null ? _restoreView : Map.HasView ? Map.View : null;
            ViewChanged();
            ((FrameworkElement)Content).UpdateLayout();
            TourLayer.Visibility = Visibility.Visible;
            _tourHoles = [];
            _tourDrawn = [];
            TourLayer.Opacity = _tourMotion ? 0 : 1;
            if (_tourMotion)
                _ = Animate(350, t => TourLayer.Opacity = Math.Max(TourLayer.Opacity, t));
            TourLayer.UpdateLayout();
        }
        ShowChapter(at);
        // Halloween's figures hold still while it is open and take no pointer (the owner's Q2, 2026-11-01).
        AnswerHalloweenPointer();
        PlaceTour();
    }

    /// <summary>Closes the tour: "done" (its last chapter), "esc", "end" (its link), or "raid" (a raid began: it comes back).</summary>
    private void CloseTour(string how)
    {
        if (!TourOpen)
            return;
        var at = _tourAt;
        _tourRun++;
        _tourHolesRun++;
        // Follow my position is the player's again before their map comes back, so it comes back as after any preview.
        _tourHoldsFollow = false;
        HoldFollow();
        // And the quest pane is back first, so the map comes back into the room it had.
        ViewChanged();
        ((FrameworkElement)Content).UpdateLayout();
        EndTourStage();
        _tourAt = -1;
        _tourHoles = [];
        _tourDrawn = [];
        _tourHolesNow = null;
        _tourTitleTimer?.Stop();
        Study.Ui("tour.close", ("how", how), ("chapter", at + 1));
        // Halloween's figures answer the pointer again (Rules.DecoReactions.MayAnswer).
        AnswerHalloweenPointer();
        if (how == "raid")
        {
            _tourResume = at;
            TourLayer.Visibility = Visibility.Collapsed;
            return;
        }
        if (!SnapshotMode)
        {
            // Seen, and so is help: the tour took its place.
            _session.SetSetting(Tour.SeenSetting, GameSession.Version);
            _session.SetSetting("help.seen", "1");
        }
        if (_tourMotion)
            _ = FadeTourOut();
        else
            TourLayer.Visibility = Visibility.Collapsed;
        ShowNotice(AppTexts.NoticeTourStaysInHelp, TimeSpan.FromSeconds(6));
    }

    private async Task FadeTourOut()
    {
        await Animate(300, t => TourLayer.Opacity = 1 - t);
        if (!TourOpen)
            TourLayer.Visibility = Visibility.Collapsed;
    }

    private void TourStep(bool forward)
    {
        if (!TourOpen)
            return;
        if (Tour.Step(_tourAt, forward, TourChapters.Count) is not { } next)
            CloseTour("done");
        else if (next != _tourAt)
            ShowChapter(next);
    }

    /// <summary>A key while the tour is up: → Space Enter next, ← back, Esc ends it; every other key does nothing then.</summary>
    private bool TourKey(Windows.System.VirtualKey key)
    {
        switch (key)
        {
            case Windows.System.VirtualKey.Right or Windows.System.VirtualKey.Space or Windows.System.VirtualKey.Enter:
                Study.Ui("tour.key", ("key", key.ToString()));
                TourStep(forward: true);
                break;
            case Windows.System.VirtualKey.Left:
                Study.Ui("tour.key", ("key", key.ToString()));
                TourStep(forward: false);
                break;
            case Windows.System.VirtualKey.Escape:
                CloseTour("esc");
                break;
        }
        return true;
    }

    private void OnTourNextClick(object sender, RoutedEventArgs e) => TourStep(forward: true);

    private void OnTourBackClick(object sender, RoutedEventArgs e) => TourStep(forward: false);

    private void OnTourEndClick(object sender, RoutedEventArgs e) => CloseTour("end");

    // Help's TAKE THE TOUR: from its start.
    private void OnTakeTourClick(object sender, RoutedEventArgs e) => OpenTour(0, "help");

    // Help's SHOW ME beside a paragraph: the chapter that shows it (its stage, in the hyperlink's AutomationId).
    private void OnTourShowMeClick(Microsoft.UI.Xaml.Documents.Hyperlink sender, Microsoft.UI.Xaml.Documents.HyperlinkClickEventArgs e)
    {
        var stage = Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(sender);
        var at = TourChapters.ToList().FindIndex(c => c.Stage == stage);
        OpenTour(Math.Max(0, at), "showme");
    }

    // ---- one chapter ----

    private void ShowChapter(int at)
    {
        var run = ++_tourRun;
        EndTourStage();
        _tourAt = at;
        _tourStagedWith = _snapshot?.Data;
        var chapter = TourChapters[at];
        var count = TourChapters.Count;
        TourEyebrow.Text = Tour.Eyebrow(at, count);
        TourText.Text = string.Join("\n", chapter.Lines);
        TourNextText.Text = at + 1 < count ? ViewTexts.TourNext : AppTexts.TourDone;
        TourBack.Visibility = at > 0 ? Visibility.Visible : Visibility.Collapsed;
        TourTicks.ColumnDefinitions.Clear();
        TourTicks.Children.Clear();
        for (var i = 0; i < count; i++)
        {
            TourTicks.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var tick = new Rectangle { Height = 4, Fill = Resource(i <= at ? "AmberBrush" : "LineStrongBrush"), Opacity = i < at ? 0.45 : 1 };
            Grid.SetColumn(tick, i);
            TourTicks.Children.Add(tick);
        }
        _tourTitleTimer?.Stop();
        // The band laid out with the chapter's title as it ends and its lines before the stage frames the map above it
        // (TourFoot): read before, its height was the last chapter's, or the empty band's when the tour opened (owner,
        // 2026-10-11: at 900×560 German "PICKEN UND DRAUFZEIGEN" takes two lines, and the band covered PICK AND
        // POINT's pointer). The title then decodes in the room it ends in.
        TourTitle.Text = chapter.Title;
        PlaceTourTitle();
        TourLayer.UpdateLayout();
        if (_tourMotion)
        {
            _tourTitleTimer = Decode(TourTitle, chapter.Title, TimeSpan.FromMilliseconds(700));
            // The band's gold rule shoots out from the middle with a slight overshoot, as the cue's rules do.
            _ = Animate(650, t =>
            {
                if (run == _tourRun)
                    TourRuleScale.ScaleX = Spring(t);
            });
        }
        else
            TourRuleScale.ScaleX = 1;
        Study.Ui("tour.chapter", ("n", at + 1), ("stage", chapter.Stage));
        _ = StageAsync(chapter, run);
    }

    // Ease out with a slight overshoot, settling at 1.
    private static double Spring(double t)
    {
        const double c1 = 1.2, c3 = c1 + 1;
        return 1 + c3 * Math.Pow(t - 1, 3) + c1 * Math.Pow(t - 1, 2);
    }

    // What a stage put up goes: its plate, its pointer and marks, its cue, and the map it staged (the map comes back as
    // it was, view and all).
    private void EndTourStage()
    {
        TourCanvas.Children.Clear();
        _tourPointer = null;
        TourPlate.Child = null;
        TourPlate.Visibility = Visibility.Collapsed;
        if (_tourCue)
        {
            _tourCue = false;
            if (_rollRows.Count > 0 && _rollOwner == RollOwner.Tour)
                EndRollCall();
            _cueStory?.Stop();
            _cueTimer?.Stop();
            CuePanel.Visibility = Visibility.Collapsed;
        }
        if (_previewing is not null)
        {
            _previewTimer?.Stop();
            _restoreView = _tourRestore;
            EndPreview(restore: true);
        }
    }

    private async Task StageAsync(Tour.Chapter chapter, int run)
    {
        try
        {
            switch (chapter.Stage)
            {
                case "safe":
                    await StageSafe(chapter, run);
                    break;
                case "follows":
                    await StageFollows(chapter, run);
                    break;
                case "next":
                    await StageNext(chapter, run);
                    break;
                case "pick":
                    await StagePick(chapter, run);
                    break;
                case "key":
                    await StageKey(chapter, run);
                    break;
                case "raid":
                    await StageRaid(chapter, run);
                    break;
                case "know":
                    await StageKnow(chapter, run);
                    break;
            }
        }
        catch (Exception e)
        {
            AppLog.Error($"Tour: the stage '{chapter.Stage}' failed", e);
        }
    }

    // A stage's pause: none without motion (the chapter's end shows at once); false once another stage has begun.
    private async Task<bool> TourWait(int milliseconds, int run)
    {
        if (_tourMotion && milliseconds > 0)
            await Task.Delay(milliseconds);
        return run == _tourRun && TourOpen;
    }

    // ---- the stages ----

    // What Shturmap reads and what it never does, one line after another (the tour's words; SafetyTests holds the code to
    // the second list).
    private async Task StageSafe(Tour.Chapter chapter, int run)
    {
        TourHoles(() => []);
        var columns = new Grid { ColumnSpacing = 64 };
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        // Side by side in the map's width; in a narrow one a long line wraps in its column (review of 2026-10-10:
        // German "Sendet Tastendrücke oder Klicks" ran 95 DIP past the plate at the smallest window).
        var widest = Math.Max(160, (Map.ActualWidth - TourPlate.Padding.Left - TourPlate.Padding.Right - 2 - columns.ColumnSpacing) / 2);
        var lines = new List<UIElement>();
        foreach (var (key, column) in new[] { ("reads", 0), ("never", 1) })
        {
            var stack = new StackPanel { Spacing = 10, MaxWidth = widest };
            stack.Children.Add(TourEyebrowText(key == "reads" ? AppTexts.TourSafeReads : AppTexts.TourSafeNever, key == "reads" ? "AmberBrush" : "MutedBrush"));
            foreach (var word in chapter.Words.Where(w => w.Key == key))
            {
                var line = new TextBlock { Text = word.Text, Style = TextStyle("TitleText") };
                stack.Children.Add(line);
                lines.Add(line);
            }
            Grid.SetColumn(stack, column);
            columns.Children.Add(stack);
        }
        ShowPlate(columns);
        await Reveal(lines, 160, run);
    }

    // Plan and Raid: the status bar's raid word and the rail framed; the two states, one after the other. Their words are
    // the status bar's, the menus' first and then the raid's, in amber as the bar shows it (docs/tour.md).
    private async Task StageFollows(Tour.Chapter chapter, int run)
    {
        TourHoles(() => Anchors(chapter));
        var rows = new StackPanel { Spacing = 18 };
        var lines = new List<UIElement>();
        foreach (var (word, i) in chapter.Words.Select((w, i) => (w, i)))
        {
            var row = new StackPanel { Spacing = 5 };
            row.Children.Add(new TextBlock
            {
                Text = word.Key, Style = TextStyle("StatusText"), FontSize = 14,
                Foreground = Resource(i > 0 ? "AmberBrush" : "InkBrush"),
            });
            row.Children.Add(new TextBlock { Text = word.Text, Style = TextStyle("TitleText") });
            rows.Children.Add(row);
            lines.Add(row);
        }
        ShowPlate(rows);
        await Reveal(lines, 700, run);
    }

    // NEXT RAID's rows framed; a drawn pointer rests on one, and its map previews as it does for the player: the
    // player's own rows, nothing staged (rows that can't be shown, with no game, frame the MAP list instead).
    private async Task StageNext(Tour.Chapter chapter, int run)
    {
        TourHoles(() => Anchors(chapter));
        var current = _snapshot?.Map?.NormalizedName;
        List<Button> Rows() => PlanRows.Visibility == Visibility.Visible ? MapRows(PlanRows).Where(r => r.ActualHeight > 0).ToList() : [];
        var rows = Rows();
        // Rows made anew (the language switched, the data came in it) are laid out a moment later: wait for them, up to
        // two seconds (review of 2026-10-10: after a switch the chapter previewed no map).
        for (var i = 0; rows.Count == 0 && PlanRows.Visibility == Visibility.Visible && i < 20; i++)
        {
            await Task.Delay(100);
            if (run != _tourRun || !TourOpen)
                return;
            rows = Rows();
        }
        var row = rows.FirstOrDefault(r => r.Tag is string m && m != current) ?? rows.FirstOrDefault();
        if (row is null || !await TourWait(350, run))
            return;
        var map = MapRect();
        TourPointer(new Point(map.X + map.Width * 0.4, map.Y + map.Height * 0.55));
        await TourPointerTo(row.TransformToVisual(TourLayer).TransformPoint(new Point(row.ActualWidth * 0.7, row.ActualHeight * 0.45)), 950, run);
        if (!await TourWait(250, run))
            return;
        TourTint(row);
        if (row.Tag is string name && name != current)
        {
            StartPreview(name);
            if (_previewing is not null)
                _restoreView = _tourRestore;
        }
    }

    // An example on Customs: one quest picked (its pick colour, holding still), then another pointed at (lit, pulsing).
    private async Task StagePick(Tour.Chapter chapter, int run)
    {
        TourHoles(() => Anchors(chapter));
        if (_snapshot?.Data is not { } data || TourExample(data) is not { } example)
            return;
        MapContent? content = null;
        var first = example.QuestIds[0];
        var second = example.QuestIds.Count > 1 ? example.QuestIds[1] : first;
        // Framed on the two quests the chapter is about; the third stays on the map as one more quest.
        await TourScene(data, example, example.QuestNames, run, (_, c) => content = c,
            c => c.Markers.Where(m => (m.Group == first || m.Group == second) && m.Objective is not null).Select(m => m.Position).ToList(), 220);
        if (content is null || Map.Scene is not { } scene || !await TourWait(700, run))
            return;
        // The marker's pick: the quest takes the first pick's colour on the map, a ring leaving its place.
        scene.PickSlots = new Dictionary<string, int> { [first] = 0 };
        scene.Kept = new HashSet<string> { first };
        Map.Refresh();
        if (MarkerOf(content, first) is { } picked)
            TourRing(ToLayer(picked.Position), Linked.PickBrush(0));
        if (!await TourWait(1900, run) || MarkerOf(content, second) is not { } pointed || second == first)
            return;
        // Pointing: another quest lights up everywhere it is, and pulses. The pointer comes up from just above the band,
        // whatever its height (until 2026-10-11 from 240 DIP above the map's foot: under the German band at 900×560).
        var map = MapRect();
        TourPointer(new Point(map.X + map.Width * 0.62, map.Bottom - TourFoot - 50));
        await TourPointerTo(ToLayer(pointed.Position), 900, run);
        if (!await TourWait(100, run))
            return;
        scene.Focus = new HashSet<string> { second };
        Map.Redraw();
    }

    // The screenshot key, large, pressed; the file name it brings decodes under it; then the position on the map pings,
    // and an example extract list lights the extracts that are yours.
    private async Task StageKey(Tour.Chapter chapter, int run)
    {
        TourHoles(() => []);
        if (_snapshot?.Data is not { } data || TourExample(data) is not { } example)
            return;
        MapContent? content = null;
        RaidReplay? walk = null;
        // Framed on where "you" will be, with room around: the chapter is about that spot.
        await TourScene(data, example, [], run, (_, c) => { content = c; walk = ReplayExample(data, c); },
            c => ReplayExample(data, c)?.Fixes.TakeLast(1).Select(f => f.Position).ToList(), 420, pmc: true);
        if (content is null || walk is null || Map.Scene is not { } scene)
            return;
        var you = walk.Fixes[^1].Position;
        var key = TourKeyCap(Caps.Of((_snapshot?.ScreenshotKeys.FirstOrDefault() ?? GameKey.PrintScreen).Name), out var cap, out var name);
        ShowPlate(key);
        if (!await TourWait(950, run))
            return;
        await PressTourKey(cap, run);
        var file = FormattableString.Invariant($"…_{you.X:0.00}, {you.Y:0.00}, {you.Z:0.00}_…");
        if (_tourMotion)
            Decode(name, file, TimeSpan.FromMilliseconds(600));
        else
            name.Text = file;
        if (!await TourWait(1500, run))
            return;
        TourPlate.Visibility = Visibility.Collapsed;
        scene.Player = new PlayerFix(you, 35, DateTime.Now);
        Map.Refresh();
        TourHoles(() => [UnderHead(Square(ToLayer(you), 150))]);
        if (!await TourWait(2400, run))
            return;
        await StageExtractListRead(chapter, data, scene, content, you, run);
    }

    // The extract list as its own cause and effect (owner, 2026-10-09, after "The your screenshot key panel is weird
    // after the focus on the player position"): an example of the game's list, in Shturmap's own look, decodes where
    // the game shows it (the top right) under what to press; a press reads it; then, as the list goes, it is called out
    // as any list just read is (owner, 2026-10-15, from a panel of four: A, "Roll call, then fly-out"; MainWindow.RollCall):
    // YOUR EXTRACTS THIS RAID across the map above the band, "An example, not your raid." under its title, a row per
    // extract nearest the position first, the view taking them in at 1.2 s and each icon flown to its place, while the
    // rest are struck out. The frame follows: from you to the list, to the map above the band while the cue is up, then
    // to what the view shows of the extracts.
    private async Task StageExtractListRead(Tour.Chapter chapter, GameData data, MapScene scene, MapContent content, WorldPoint you, int run)
    {
        var (listed, unsure, notListed) = ExampleExits(data, content);
        if (listed.Count == 0)
            return;
        listed = listed.OrderBy(m => m.Position.HorizontalDistanceTo(you)).ToList();
        var keyName = Caps.Of((_snapshot?.ScreenshotKeys.FirstOrDefault() ?? GameKey.PrintScreen).Name);
        // The tour's words are texts like the app's own (TextFormat): {key} the screenshot key, {n} the extracts on the
        // example list, {all} the map's, so a translation may put them where its grammar wants and give {all} plural forms.
        var how = TextFormat.Format(chapter.Words.FirstOrDefault(w => w.Key == "list")?.Text ?? "", ("key", keyName));
        var all = listed.Count + unsure.Count + notListed.Count;
        // The plate stands in the map's top right, where the game shows its list, 16 DIP in from the map's top, or under the
        // label where it would share the label's columns (QA pass, 2026-10-15: the tour's framing keeps clear of the label),
        // down to 16 DIP above the band. Where it is taller than that room, the example list names fewer extracts, the
        // farthest of the lit ones going (the list read says so, "3 OF 11", and they are struck out with the rest), down to
        // two lit and the "??:??:??" one; and where even those don't fit, it is drawn smaller to fit, never cut, as the
        // tour's plates are (QA pass, 2026-10-15: at 900×560 the band covered its last row and the list read, and its
        // cut-out ran under the band's top).
        var map = MapRect();
        var room = map.Bottom - TourFoot - 16;
        Border plate;
        List<(TextBlock Row, string Text)> rows;
        TextBlock read;
        Rect plateAt;
        for (var keep = listed.Count; ; keep--)
        {
            var names = listed.Take(keep).Select(m => (m.Label, false)).Concat(unsure.Select(m => (m.Label, true))).ToList();
            var readText = TextFormat.Format(chapter.Words.FirstOrDefault(w => w.Key == "read")?.Text ?? "", ("n", keep + unsure.Count), ("all", all));
            (plate, rows, read) = ExtractListPlate(how, names, readText);
            TourCanvas.Children.Add(plate);
            plate.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = plate.DesiredSize;
            var x = map.Right - 16 - size.Width;
            // Under the label, its cut-out (6 DIP around it) starting where the frames do (TourHead).
            var top = TourNotes() is { } notes && notes.Right > x && notes.Left < map.Right - 16 ? map.Y + TourHead + 6 : map.Y + 16;
            plateAt = new Rect(x, top, size.Width, size.Height);
            if (size.Height <= room - top || keep <= Math.Min(2, listed.Count))
            {
                notListed = [.. notListed, .. listed.Skip(keep).Select(m => m.Id)];
                listed = listed.Take(keep).ToList();
                break;
            }
            TourCanvas.Children.Remove(plate);
        }
        // Still taller than its room: drawn smaller, from its top right.
        FrameworkElement holder = plate;
        var shrink = Math.Min(1, Math.Max(0.2, (room - plateAt.Y) / plateAt.Height));
        if (shrink < 1)
        {
            TourCanvas.Children.Remove(plate);
            var drawn = new Rect(plateAt.Right - plateAt.Width * shrink, plateAt.Y, plateAt.Width * shrink, plateAt.Height * shrink);
            holder = new Viewbox { Child = plate, Width = drawn.Width, Height = drawn.Height, Stretch = Stretch.Uniform };
            TourCanvas.Children.Add(holder);
            plateAt = drawn;
        }
        Canvas.SetLeft(holder, plateAt.X);
        Canvas.SetTop(holder, plateAt.Y);
        var plateHole = new Rect(plateAt.X - 6, plateAt.Y - 6, plateAt.Width + 12, plateAt.Height + 12);
        TourHoles(() => [UnderHead(Square(ToLayer(you), 150)), plateHole]);
        if (_tourMotion)
        {
            plate.Opacity = 0;
            _ = Animate(250, t => plate.Opacity = t);
        }
        // The list's names, one after another, as the game's list fills in.
        foreach (var (row, text) in rows)
        {
            if (!await TourWait(row == rows[0].Row ? 450 : 200, run))
                return;
            row.Opacity = 1;
            if (_tourMotion)
                Decode(row, text, TimeSpan.FromMilliseconds(380));
        }
        if (!await TourWait(600, run))
            return;
        // The press: the plate's frame flashes, and it says what was read.
        plate.BorderBrush = Resource("AmberBrush");
        read.Opacity = 1;
        if (!await TourWait(350, run))
            return;
        plate.BorderBrush = Resource("LineStrongBrush");
        if (!await TourWait(1100, run))
            return;
        // Read, the list has done its part: it goes, and the map shows what it said (it would cover the extracts in the
        // map's top right).
        if (_tourMotion)
            await Animate(250, t => plate.Opacity = 1 - t);
        if (run != _tourRun || !TourOpen)
            return;
        TourCanvas.Children.Remove(holder);
        // The list is read: what it leaves out is struck out at once, and what it names waits, unlit, for its icon.
        scene.ExitsListed = listed.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        scene.ExitsUnsure = unsure.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        scene.ExitsNotListed = notListed;
        var points = listed.Concat(unsure).Select(m => m.Position).Append(you).ToList();
        // The room the view keeps around them: the roll call's, or the chapter's wider one.
        var padding = Math.Max(Camera.CallOutPadding, TourPadding);
        if (_tourMotion)
        {
            // The roll call over the map above the band, which is cut out of the dim while it plays: the cue, the icons'
            // flights and their places. The chapter waits for its end.
            TourHoles(() =>
            {
                var now = MapRect();
                var top = Math.Max(8, TourHead);
                return [new Rect(now.X + 8, now.Y + top, Math.Max(0, now.Width - 16), Math.Max(0, now.Height - TourFoot - top - 8))];
            });
            _tourCue = true;
            RollCallExample(scene, RollOwner.Tour, TourFoot, padding, TourHead);
            for (var waited = 0; _rollRows.Count > 0 && waited < 15_000; waited += 100)
            {
                await Task.Delay(100);
                if (run != _tourRun || !TourOpen)
                    return;
            }
            _tourCue = false;
        }
        else
        {
            // The chapter's end at once: the view on the listed extracts and you, above the band, as the roll call leaves
            // it; the extracts simply lit.
            if (Map.CallOutView(points.Take(points.Count - 1).ToList(), you, TourFoot, padding, TourHead) is { } call)
            {
                if (call.Moves)
                    Map.Jump(call.View);
            }
            else
                Map.Jump(Map.FramingAbove(scene, points, TourPadding, TourFoot, 300, TourHead));
            Map.Redraw();
        }
        if (run != _tourRun || !TourOpen)
            return;
        // What the view shows of them, with room for the labels the map writes to the right of its symbols (the room
        // the framing keeps there), under the label and above the band (QA pass, 2026-10-15: it reached the label).
        Rect Region()
        {
            var at = points.Select(ToLayer).ToList();
            var r = new Rect(at.Min(p => p.X) - 40, at.Min(p => p.Y) - 40, 0, 0);
            var mapNow = MapRect();
            double x0 = Math.Max(mapNow.X, r.X), y0 = Math.Max(mapNow.Y + TourHead, r.Y);
            double x1 = Math.Min(mapNow.Right, at.Max(p => p.X) + Camera.LabelRoom), y1 = Math.Min(mapNow.Bottom - TourFoot, at.Max(p => p.Y) + 40);
            return new Rect(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0));
        }
        TourHoles(() => [Region()]);
    }

    // The game's extract list as an example, in Shturmap's own look (no picture of the game's, §3): what to press over
    // the names, and under them, once read, how many are yours. The rows start hidden; the read line keeps its room.
    private static (Border Plate, List<(TextBlock Row, string Text)> Rows, TextBlock Read) ExtractListPlate(string how,
        IReadOnlyList<(string Name, bool Unsure)> names, string readText)
    {
        var stack = new StackPanel { Spacing = 6, Width = 250 };
        stack.Children.Add(new TextBlock { Text = how, Style = TextStyle("EyebrowText"), Margin = new Thickness(0), Foreground = Resource("AmberBrush"), TextWrapping = TextWrapping.Wrap });
        stack.Children.Add(new Rectangle { Height = 1, Fill = Resource("LineBrush"), Margin = new Thickness(0, 2, 0, 2) });
        var rows = new List<(TextBlock, string)>();
        foreach (var (name, unsure) in names)
        {
            var text = unsure ? $"{name} · ???" : name;
            var row = new TextBlock { Text = text, Style = TextStyle("TitleText"), FontSize = 15, TextWrapping = TextWrapping.NoWrap, Foreground = Resource(unsure ? "MutedBrush" : "InkBrush"), Opacity = 0 };
            stack.Children.Add(row);
            rows.Add((row, text));
        }
        var read = new TextBlock { Text = readText, Style = TextStyle("StatusText"), FontSize = 11.5, Foreground = Resource("GreenBrush"), TextWrapping = TextWrapping.Wrap, Opacity = 0, Margin = new Thickness(0, 6, 0, 0) };
        stack.Children.Add(read);
        var plate = new Border
        {
            Child = stack, Padding = new Thickness(18, 14, 18, 14), BorderThickness = new Thickness(1), BorderBrush = Resource("LineStrongBrush"),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0xF0, 0x0B, 0x0C, 0x0B)),
        };
        return (plate, rows, read);
    }

    // RAID LOADING with the example's kit, as the cue pictures it; then the raid card's head with example values: the
    // time left, NEXT and EXIT.
    private async Task StageRaid(Tour.Chapter chapter, int run)
    {
        TourHoles(() => Anchors(chapter));
        if (_snapshot?.Data is not { } data || TourExample(data) is not { } example)
            return;
        MapContent? content = null;
        // Framed on the whole example, above the band (fitted, the map ran under the band and its labels off the right edge).
        // A PMC raid's map, as the raid card's PMC says: the Scav extracts go, as in YOUR SCREENSHOT KEY (2026-10-15).
        await TourScene(data, example, example.QuestNames, run, (_, c) => content = c, c => c.Markers.Select(m => m.Position).ToList(), 0, pmc: true);
        if (content is null || !await TourWait(300, run))
            return;
        var plan = Planning.PlanFor(data, example.QuestIds, example.Map);
        var picks = new HashSet<string> { example.QuestIds[0] };
        var (shown, more) = Planning.CueKit(Planning.Kit(plan, picks), picks: picks);
        _tourCue = true;
        ShowCue(new ViewCue(CueKind.RaidLoading, example.MapName, KitMore: more,
            Kit: shown.Select(r => new CueItem(r.ItemId, r.Kind, Planning.ForPick(r, picks), 0, r.Count)).ToList()), example: true);
        if (!await TourWait(5200, run))
            return;
        _tourCue = false;
        _cueStory?.Stop();
        _cueTimer?.Stop();
        CuePanel.Visibility = Visibility.Collapsed;
        ShowPlate(ExampleRaidCard(data, plan, content, example));
    }

    // The three buttons at the top right, framed and named.
    private async Task StageKnow(Tour.Chapter chapter, int run)
    {
        TourHoles(() => Anchors(chapter));
        var below = 0;
        foreach (var word in chapter.Words)
        {
            if (!await TourWait(below == 0 ? 450 : 250, run))
                return;
            if (Anchor(word.Key, 0) is not { } button)
                continue;
            // Each label a step lower than the one before, right-aligned under its button, on a hairline up to it that
            // stops short of its letters (review of 2026-10-10: the lines ran into the last letters, "EINSTELLUNGEN",
            // "IDEE", "F1"): the label's box is its capitals (Tight), the line ends a few pixels above them.
            var top = button.Bottom + 16 + below * 24;
            var x = button.X + button.Width / 2;
            var label = new TextBlock
            {
                Text = word.Text, Style = TextStyle("StatusText"), FontSize = 11.5, Foreground = Resource("AmberBrush"), TextLineBounds = TextLineBounds.Tight,
            };
            label.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(label, x - label.DesiredSize.Width + 6);
            Canvas.SetTop(label, top);
            var line = new Rectangle { Width = 1, Height = top - button.Bottom - 4, Fill = Resource("AmberBrush") };
            Canvas.SetLeft(line, x);
            Canvas.SetTop(line, button.Bottom);
            TourCanvas.Children.Add(line);
            TourCanvas.Children.Add(label);
            below++;
        }
    }

    // ---- the example: Customs, the same for everyone ----

    private sealed record TourExampleSet(string Map, string MapName, IReadOnlyList<string> QuestIds, IReadOnlyList<string> QuestNames);

    // Customs, which every player knows (and What's New's previews use): up to three of its early quests with places on
    // the map (Tour.ExampleCandidates). Nobody's own quests: the same example for every player, in every language.
    private TourExampleSet? TourExample(GameData data)
    {
        if (_tourExample is { } known)
            return known;
        if (data.MapByNormalizedName("customs") is not { } map)
            return null;
        var candidates = Tour.ExampleCandidates(data.Tasks.Values.Where(t => t.NormalizedName is not null)
            .Select(t => new Tour.ExampleQuest(t.Id, t.NormalizedName!, t.MinPlayerLevel,
                t.Map == map.Id || (t.Objectives ?? []).Any(o => o.Maps?.Contains(map.Id) == true)))
            .ToList());
        var content = MapContentBuilder.Build(data, map.Id, candidates, new HashSet<string>());
        var placed = content.Markers.Where(m => m.Group is not null && m.Objective is not null).Select(m => m.Group!).ToHashSet(StringComparer.Ordinal);
        var chosen = Tour.Example(candidates, placed).Select(id => data.Tasks[id]).ToList();
        if (chosen.Count == 0)
            return null;
        return _tourExample = new TourExampleSet("customs", map.Name, chosen.Select(t => t.Id).ToList(), chosen.Select(t => t.NormalizedName!).ToList());
    }

    // DIPs around what a chapter frames on the map: room for the labels the map writes beside its symbols, which 60 cut
    // at the map's edge (review of 2026-10-09). On the right the framing keeps its label room instead
    // (Camera.LabelRoom, 150): 90 still cut the picked quest's name there (owner, 2026-10-09).
    private const double TourFraming = 90;

    // DIPs at the map's foot that a chapter frames its map above: the band, as laid out for the chapter (ShowChapter),
    // and the 46 under it.
    private double TourFoot => TourBand.ActualHeight + 46;

    // The room around what a chapter frames: TourFraming, less where the band (and the label) leave too little between
    // them, so that what is framed keeps at least TourFraming itself (2026-10-11: at 900×560 PICK AND POINT's German band,
    // 254 DIP, leaves 181 above it; 90 on each side would leave what is framed 1 DIP, and the map would shrink to a speck).
    private double TourPadding => Math.Clamp((Map.ActualHeight - TourFoot - TourHead - TourFraming) / 2, 0, TourFraming);

    // DIPs at the map's top that a chapter frames its map under: the notes there, the preview label among them ("PREVIEW ·
    // THE TOUR · CUSTOMS" with "AN EXAMPLE, NOT YOUR RAID"), 8 more and the 5 a cut-out's corner marks stand out; none
    // while they show nothing. As What's New's plate keeps clear of the label (QA pass, 2026-10-15: at 900×560 YOUR
    // SCREENSHOT KEY's last cut-out reached the label, which, nearly opaque, hid framed extracts, struck-out Railroad
    // Passage and the top of Trailer Park's lit triangle, and the cut-out's edge ran through its words).
    private double TourHead => TourNotes() is { } notes ? Math.Max(0, notes.Bottom + 8 + 5 - MapRect().Y) : 0;

    // The notes at the map's top in the tour's coordinates, or null while they show nothing.
    private Rect? TourNotes()
    {
        if (MapNotes.ActualHeight < 1 || MapNotes.ActualWidth < 1 || !Shown(MapNotes))
            return null;
        return MapNotes.TransformToVisual(TourLayer).TransformBounds(new Rect(0, 0, MapNotes.ActualWidth, MapNotes.ActualHeight));
    }

    // A cut-out on the map kept under the label: its top no higher than the head's (TourHead).
    private Rect UnderHead(Rect r)
    {
        var top = MapRect().Y + TourHead;
        return r.Y >= top ? r : new Rect(r.X, top, r.Width, Math.Max(0, r.Bottom - top));
    }

    // The example's map, staged as What's New's previews are (its label says it is an example), framed above the band;
    // with <paramref name="pmc"/>, a PMC raid's (only its side's extracts): YOUR SCREENSHOT KEY and IN THE RAID are in
    // one, PICK AND POINT is in the menus, where the map shows both sides'.
    private async Task TourScene(GameData data, TourExampleSet example, IReadOnlyCollection<string> quests, int run,
        Action<MapScene, MapContent>? stage, Func<MapContent, IReadOnlyCollection<WorldPoint>?>? frame, double minMetres, bool pmc = false)
    {
        var wanted = TourPreviewPrefix + run;
        StopReplay("preview");
        EndWhatsNewPreview();
        _restoreView = _tourRestore;
        _previewing = wanted;
        HoldFollow();
        ViewModel.PreviewText = AppTexts.PreviewTour(map: Caps.Of(example.MapName));
        ViewModel.PreviewHint = AppTexts.PreviewExample;
        // The label laid out with its words, so the framing knows how far down it reaches (TourHead).
        MapNotes.UpdateLayout();
        await PreviewSceneAsync(wanted, data, example.Map, quests, stage, frame, minMetres, TourFoot, TourPadding, pmc, TourHead);
        // One layout pass, so the view's points are where they are drawn.
        await Task.Delay(_tourMotion ? 60 : 30);
    }

    // The raid card's head, with example values: the map and side, the clock, NEXT and EXIT. Spaced as the rail's card
    // is (its clock right under the name, the glance's rows between hairlines), not looser: at the smallest window the
    // room above the band is some 240 DIP (review of 2026-10-10: the card, 12 DIP between all its parts, was taller).
    private FrameworkElement ExampleRaidCard(GameData data, MapPlanView? plan, MapContent content, TourExampleSet example)
    {
        var card = new StackPanel { Width = 352 };
        var head = new Grid();
        head.Children.Add(new TextBlock { Text = Caps.Of(example.MapName), Style = TextStyle("TitleText"), CharacterSpacing = 80 });
        head.Children.Add(new TextBlock { Text = AppTexts.RaidSidePmc, Style = TextStyle("StatusText"), Foreground = Resource("MutedBrush"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center });
        card.Children.Add(head);
        var minutes = plan is { RaidMinutes: > 0 } p ? p.RaidMinutes : 40;
        // Thirteen minutes left, as the website's picture and What's New's clock say it, of the map's own raid length
        // (tarkov.dev's: 35 min for Customs in October 2026, so 22 min in).
        card.Children.Add(new Controls.RaidClock { Reading = RaidTime.Of(true, false, DateTime.Now.AddMinutes(-(minutes - 13)), minutes, DateTime.Now) });
        // As the raid card lists them: a hand-over of what another objective gets is no line of its own (Handovers).
        var next = content.Objectives.FirstOrDefault(o => o.Places.Count > 0 && example.QuestIds.Contains(o.Quest.Id) && !Handovers.Folds(o.Quest, o.Objective.Id));
        var exit = content.Markers.FirstOrDefault(m => m.Kind == MarkerKind.ExtractPmc);
        var glance = new StackPanel { Margin = new Thickness(0, 8, 0, 0), BorderBrush = Resource("LineBrush"), BorderThickness = new Thickness(0, 0, 0, 1) };
        if (next is not null)
        {
            // In a few words, as the raid card says it ("Mark Stryker"; Planning.ObjectiveSynopses, the session's own call
            // for the card's lines); tarkov.dev's sentence only where the data isn't English (review of 2026-10-09), whole
            // and wrapping, as the raid card shows it (owner, 2026-10-11: cut at 34 characters, German showed "Besorge die
            // geschützte Dokumenten…").
            var shorts = Planning.ObjectiveSynopses(data, content.Objectives.Where(o => o.Quest.Id == next.Quest.Id && !Handovers.Folds(o.Quest, o.Objective.Id)),
                data.MapIdsSharing(example.Map));
#if DEVTOOLS
            // The layout check: a synopsis is made of the (English) data, not one of Shturmap's texts.
            _layoutTourPhrases.UnionWith(shorts.Values);
#endif
            var text = shorts.GetValueOrDefault(next.Objective.Id) ?? next.Objective.Description ?? next.Quest.Name;
            glance.Children.Add(GlanceRow(ViewTexts.RaidNextLabel, text, next.Quest.Name, Distance(86), Caps.Of(Bearing.Describe(RelativeDirection.AheadLeft)), "AmberBrush"));
        }
        if (exit is not null)
            glance.Children.Add(GlanceRow(ViewTexts.RaidExitLabel, exit.Label, Caps.Of(ExitsNote.Glance(listed: true, unsure: false, readable: true)), Distance(214),
                Caps.Of(Bearing.Describe(RelativeDirection.Behind)), "GreenBrush"));
        card.Children.Add(glance);
        card.Children.Add(new TextBlock { Text = AppTexts.TourCardExample, Style = TextStyle("EyebrowText"), Margin = new Thickness(0, 10, 0, 0) });
        return card;
    }

    // A glance row as the raid card's, on a hairline: the label in the card's own label column (Columns.Glance: the
    // longest label of the language, so German "EXTRACT" isn't cut to "EXTRA"), the name (wrapping, as there) and its
    // note, then the distance over its direction.
    private static Grid GlanceRow(string label, string name, string note, string distance, string direction, string brush)
    {
        var row = new Grid { Padding = new Thickness(0, 7, 0, 7), BorderBrush = Resource("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = Columns.Glance });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(new TextBlock { Text = label, Style = TextStyle("EyebrowText"), Margin = new Thickness(0, 4, 0, 0) });
        var what = new StackPanel { Spacing = 2 };
        what.Children.Add(new TextBlock { Text = name, Style = TextStyle("TitleText"), FontSize = 15 });
        what.Children.Add(new TextBlock { Text = note, Style = TextStyle("StatusText"), FontSize = 10.5, Foreground = Resource(brush == "GreenBrush" ? "GreenBrush" : "MutedBrush") });
        Grid.SetColumn(what, 1);
        row.Children.Add(what);
        var where = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 0, 0, 0) };
        where.Children.Add(new TextBlock { Text = distance, Style = TextStyle("FigureText"), FontSize = 22, Foreground = Resource(brush) });
        where.Children.Add(new TextBlock { Text = direction, Style = TextStyle("StatusText"), FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Right });
        Grid.SetColumn(where, 2);
        row.Children.Add(where);
        return row;
    }

    // The screenshot key, drawn large: the cap, its name, and the line its file name decodes into.
    private static FrameworkElement TourKeyCap(string key, out Border cap, out TextBlock name)
    {
        cap = new Border
        {
            MinWidth = 220, Padding = new Thickness(40, 16, 40, 20), Background = Resource("RaisedBrush"), BorderBrush = Resource("LineStrongBrush"),
            BorderThickness = new Thickness(1.5), RenderTransform = new TranslateTransform(),
            Child = new TextBlock { Text = key, FontSize = 48, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontStretch = Windows.UI.Text.FontStretch.SemiCondensed, CharacterSpacing = 120, HorizontalAlignment = HorizontalAlignment.Center },
        };
        var edge = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Padding = new Thickness(0, 0, 0, 9) };
        edge.Children.Add(new Border { Background = Resource("GroundBrush"), BorderBrush = Resource("LineStrongBrush"), BorderThickness = new Thickness(1.5), Margin = new Thickness(0, 9, 0, -9) });
        edge.Children.Add(cap);
        name = new TextBlock { FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 17, Foreground = Resource("AmberBrush"), HorizontalAlignment = HorizontalAlignment.Center, Text = " " };
        var stack = new StackPanel { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(edge);
        stack.Children.Add(new TextBlock { Text = AppTexts.TourKeyScreenshot, FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontStretch = Windows.UI.Text.FontStretch.SemiCondensed, CharacterSpacing = 400, HorizontalAlignment = HorizontalAlignment.Center });
        stack.Children.Add(new TextBlock { Text = AppTexts.TourKeyPosition, Style = TextStyle("EyebrowText"), Margin = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Center });
        stack.Children.Add(name);
        return stack;
    }

    // The press: the cap sinks onto its edge in amber and comes back up, as the website's clip shows it.
    private async Task PressTourKey(Border cap, int run)
    {
        if (!_tourMotion || cap.RenderTransform is not TranslateTransform dip)
            return;
        cap.BorderBrush = Resource("AmberBrush");
        await Animate(90, t => dip.Y = 9 * t);
        await Task.Delay(140);
        await Animate(420, t => dip.Y = 9 * (1 - Math.Min(1, t * 2.5)));
        if (run == _tourRun)
            cap.BorderBrush = Resource("LineStrongBrush");
    }

    // ---- what the tour draws ----

    private Rect MapRect() => Map.TransformToVisual(TourLayer).TransformBounds(new Rect(0, 0, Map.ActualWidth, Map.ActualHeight));

    private Point ToLayer(WorldPoint world) => Map.TransformToVisual(TourLayer).TransformPoint(Map.PointOf(world));

    private static Rect Square(Point at, double size) => new(at.X - size / 2, at.Y - size / 2, size, size);

    // The band at the map's foot, clear of the map's buttons at the right (where the replay's band stands); the stage's
    // plate in the middle of the map above it.
    private void PlaceTour()
    {
        if (TourLayer.ActualWidth <= 0 || Map.ActualWidth <= 0)
            return;
        var map = MapRect();
        TourBand.Margin = new Thickness(map.X + 16, 0, 0, 46);
        TourBand.Width = Math.Max(320, map.Width - 16 - 68 - GridStrips.Right);
        var band = TourBand.ActualHeight > 0 ? TourBand.ActualHeight : 140;
        TourStage.Margin = new Thickness(map.X, map.Y, 0, 0);
        TourStage.Width = map.Width;
        TourStage.Height = Math.Max(160, map.Height - band - 46);
        PlaceTourTitle();
        if (TourOpen && _tourHolesNow is { } now)
            DrawTourShade(_tourHoles = now(), 1);
        else
            DrawTourShade(_tourHoles, 1);
    }

    private void OnTourLayerSizeChanged(object sender, SizeChangedEventArgs e) => PlaceTour();

    // The chapter's title beside the buttons, or, where it would wrap there, under them across the band, where it wraps
    // only past that (review of 2026-10-10: at the smallest window German "WAS SHTURMAP LIEST" took three lines beside
    // them). Measured with the title as it ends, not as it decodes.
    private void PlaceTourTitle()
    {
        if (!TourOpen || double.IsNaN(TourBand.Width))
            return;
        var probe = new TextBlock
        {
            Text = TourChapters[_tourAt].Title, FontFamily = TourTitle.FontFamily, FontSize = TourTitle.FontSize, FontWeight = TourTitle.FontWeight,
            FontStretch = TourTitle.FontStretch, CharacterSpacing = TourTitle.CharacterSpacing,
        };
        probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        TourButtons.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var beside = TourBand.Width - TourBand.Padding.Left - TourBand.Padding.Right - ((Grid)TourTitle.Parent).ColumnSpacing - TourButtons.DesiredSize.Width;
        var under = probe.DesiredSize.Width > beside;
        Grid.SetRow(TourTitle, under ? 2 : 1);
        Grid.SetColumnSpan(TourTitle, under ? 2 : 1);
    }

    // A part of the window by its x:Name, in the tour's coordinates, with room around it; null when it isn't shown.
    private Rect? Anchor(string name, double pad = 6)
    {
        if (((FrameworkElement)Content).FindName(name) is not FrameworkElement element || element.ActualWidth < 1 || element.ActualHeight < 1 || !Shown(element))
            return null;
        if (element == Map)
            pad = 0;
        var r = element.TransformToVisual(TourLayer).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        return new Rect(r.X - pad, r.Y - pad, r.Width + 2 * pad, r.Height + 2 * pad);
    }

    private static bool Shown(DependencyObject element)
    {
        for (var d = element; d is not null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is UIElement { Visibility: Visibility.Collapsed })
                return false;
        }
        return true;
    }

    // A chapter's parts: for each anchor the first of its names that is shown.
    private List<Rect> Anchors(Tour.Chapter chapter) =>
        chapter.Anchors.Select(names => names.Select(n => Anchor(n)).FirstOrDefault(r => r is not null)).Where(r => r is not null).Select(r => r!.Value).ToList();

    // The cut-outs move from what is drawn now to the new parts (owner, 2026-10-09: "sometimes they transition into
    // nothingness, like from section 3 to section 4"): paired by TourFrames.Pairs, each glides to its part, eased in
    // and out, with the corner marks closing in on it. With nothing drawn the new parts fade in; with no new part the
    // drawn ones fade out under the dim. Nothing shrinks into a point.
    private void TourHoles(Func<List<Rect>> holes)
    {
        _tourHolesNow = () => TourFrames.Merged(holes().Select(AsBox)).Select(AsRect).ToList();
        var target = _tourHolesNow();
        var from = _tourDrawn.ToList();
        _tourHoles = target;
        var run = ++_tourHolesRun;
        TourVeil.Data = null;
        TourMarks.Opacity = 1;
        if (!_tourMotion || (from.Count == 0 && target.Count == 0))
        {
            DrawTourShade(target, 1);
            return;
        }
        if (from.Count == 0 || target.Count == 0)
        {
            // A fade: the parts stay where they are while a veil of the dim over them goes (or comes), and their marks
            // with it. Leaving, they count as gone at once, so a part that comes meanwhile fades in on its own.
            var opening = from.Count == 0;
            var parts = opening ? target : from;
            DrawTourShade(parts, opening ? 0 : 1);
            if (!opening)
                _tourDrawn = [];
            TourVeil.Data = ShadeGeometry(parts, outer: false);
            TourVeil.Opacity = opening ? 1 : 0;
            TourMarks.Opacity = opening ? 0 : 1;
            _ = Animate(opening ? 450 : 350, t =>
            {
                if (run != _tourHolesRun || !TourOpen)
                    return;
                var e = 1 - Math.Pow(1 - t, 2);
                TourVeil.Opacity = opening ? 1 - e : e;
                TourMarks.Opacity = opening ? e : 1 - e;
                if (opening)
                    DrawTourShade(parts, t);
                if (t < 1)
                    return;
                TourVeil.Data = null;
                TourMarks.Opacity = 1;
                DrawTourShade(target, 1);
            });
            return;
        }
        var pairs = TourFrames.Pairs(from.Select(AsBox).ToList(), target.Select(AsBox).ToList());
        _ = Animate(650, t =>
        {
            if (run != _tourHolesRun || !TourOpen)
                return;
            var e = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
            DrawTourShade(t < 1 ? pairs.Select(p => AsRect(TourFrames.Box.Lerp(p.From, p.To, e))).ToList() : target, t);
        });
    }

    private static TourFrames.Box AsBox(Rect r) => new(r.X, r.Y, r.Width, r.Height);

    private static Rect AsRect(TourFrames.Box b) => new(b.X, b.Y, b.Width, b.Height);

    // The dim with the cut-outs taken out (their union, as pieces that don't overlap: TourFrames.Disjoint), and the map
    // sheet's corner marks around each cut-out, closing in on it with a small overshoot as <paramref name="t"/> goes to 1.
    private void DrawTourShade(IReadOnlyList<Rect> holes, double t)
    {
        // Everything stays inside the window: a part at its edge (the rail, the map) has its marks clipped there.
        double w = TourLayer.ActualWidth, h = TourLayer.ActualHeight;
        var clipped = holes.Select(r => Clip(r, w, h)).Where(r => r.Width > 0 && r.Height > 0).ToList();
        _tourDrawn = clipped;
        TourShade.Data = ShadeGeometry(clipped, outer: true);
        var o = 5 + 14 * Math.Pow(1 - t, 2) - (t > 0.8 ? Math.Sin((t - 0.8) / 0.2 * Math.PI) * 2.5 : 0);
        var marks = new PathGeometry();
        foreach (var hole in clipped.Where(r => r.Width > 12 && r.Height > 12).Distinct())
            AddCorners(marks, hole, o, w, h);
        TourMarks.Data = marks;
    }

    // The window less the cut-outs (outer), or the cut-outs alone (the veil that fades them in or out).
    private Geometry ShadeGeometry(IReadOnlyList<Rect> holes, bool outer)
    {
        var group = new GeometryGroup { FillRule = FillRule.EvenOdd };
        if (outer)
            group.Children.Add(new RectangleGeometry { Rect = new Rect(0, 0, TourLayer.ActualWidth, TourLayer.ActualHeight) });
        foreach (var piece in TourFrames.Disjoint(holes.Select(AsBox)))
            group.Children.Add(new RectangleGeometry { Rect = AsRect(piece) });
        return group;
    }

    private static Rect Clip(Rect r, double w, double h)
    {
        double x0 = Math.Clamp(r.X, 0, w), y0 = Math.Clamp(r.Y, 0, h);
        return new Rect(x0, y0, Math.Clamp(r.X + r.Width, 0, w) - x0, Math.Clamp(r.Y + r.Height, 0, h) - y0);
    }

    private static void AddCorners(PathGeometry geometry, Rect r, double o, double w, double h)
    {
        const double l = 16;
        double x0 = Math.Max(1, r.X - o), y0 = Math.Max(1, r.Y - o), x1 = Math.Min(w - 1, r.X + r.Width + o), y1 = Math.Min(h - 1, r.Y + r.Height + o);
        void Corner(Point a, Point b, Point c)
        {
            var figure = new PathFigure { StartPoint = a, IsClosed = false, IsFilled = false };
            figure.Segments.Add(new LineSegment { Point = b });
            figure.Segments.Add(new LineSegment { Point = c });
            geometry.Figures.Add(figure);
        }
        Corner(new(x0, y0 + l), new(x0, y0), new(x0 + l, y0));
        Corner(new(x1 - l, y0), new(x1, y0), new(x1, y0 + l));
        Corner(new(x1, y1 - l), new(x1, y1), new(x1 - l, y1));
        Corner(new(x0 + l, y1), new(x0, y1), new(x0, y1 - l));
    }

    // The stage's plate, in the middle of the map above the band. Never cut: one taller or wider than the room there
    // (the example raid card at the smallest window, 900×560, in German; review of 2026-10-10) is drawn smaller to fit.
    private void ShowPlate(UIElement content)
    {
        TourPlate.Child = new Viewbox { Child = content, StretchDirection = StretchDirection.DownOnly };
        TourPlate.Visibility = Visibility.Visible;
        if (!_tourMotion)
            return;
        TourPlate.Opacity = 0;
        _ = Animate(260, t => TourPlate.Opacity = t);
    }

    // Lines come in one after another, rising a little as they appear.
    private async Task Reveal(IReadOnlyList<UIElement> lines, int gap, int run)
    {
        if (!_tourMotion)
            return;
        foreach (var line in lines)
        {
            line.Opacity = 0;
            line.RenderTransform = new TranslateTransform { Y = 12 };
        }
        foreach (var line in lines)
        {
            if (!await TourWait(gap, run))
                return;
            var shift = (TranslateTransform)line.RenderTransform;
            _ = Animate(380, t =>
            {
                var e = 1 - Math.Pow(1 - t, 3);
                line.Opacity = e;
                shift.Y = 12 * (1 - e);
            });
        }
    }

    // The linked highlight's tint over a row, as resting the pointer on it gives.
    private void TourTint(FrameworkElement row)
    {
        var r = row.TransformToVisual(TourLayer).TransformBounds(new Rect(0, 0, row.ActualWidth, row.ActualHeight));
        var tint = new Rectangle { Width = r.Width, Height = r.Height, Fill = Resource("LinkBrush") };
        Canvas.SetLeft(tint, r.X);
        Canvas.SetTop(tint, r.Y);
        TourCanvas.Children.Insert(0, tint);
    }

    // A ring leaving a place, as a ping does.
    private void TourRing(Point at, Brush brush)
    {
        var ring = new Ellipse { Width = 80, Height = 80, StrokeThickness = 3, Stroke = brush, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform { ScaleX = 0.2, ScaleY = 0.2 } };
        Canvas.SetLeft(ring, at.X - 40);
        Canvas.SetTop(ring, at.Y - 40);
        TourCanvas.Children.Add(ring);
        if (!_tourMotion)
        {
            ((ScaleTransform)ring.RenderTransform).ScaleX = ((ScaleTransform)ring.RenderTransform).ScaleY = 0.6;
            return;
        }
        _ = Animate(1400, t =>
        {
            var e = 1 - Math.Pow(1 - t, 2);
            var scale = (ScaleTransform)ring.RenderTransform;
            scale.ScaleX = scale.ScaleY = 0.2 + 0.9 * e;
            ring.Opacity = 1 - t;
        });
    }

    /// <summary>
    /// The drawn pointer's outline, an arrow like the system's (the website clip's), drawn white on a dark rim at 1.2
    /// times. The tour draws it, and What's New's lines about the tour carry it as their picture (owner, 2026-10-15;
    /// MainWindow.xaml). A new one at each use, one for each Path.
    /// </summary>
    public static Geometry TourPointerShape =>
        (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), "M0,0 L0,19 L4.6,14.6 L7.9,21.6 L10.6,20.4 L7.4,13.5 L13.6,13.5 Z");

    // The drawn pointer, inside the tour so a snapshot shows it.
    private void TourPointer(Point at)
    {
        if (_tourPointer is null)
        {
            _tourPointer = new Path
            {
                Data = TourPointerShape,
                Fill = new SolidColorBrush(Microsoft.UI.Colors.White),
                Stroke = Resource("GroundBrush"),
                StrokeThickness = 1.2,
                RenderTransform = new ScaleTransform { ScaleX = 1.2, ScaleY = 1.2 },
            };
            TourCanvas.Children.Add(_tourPointer);
        }
        _tourPointerAt = at;
        Canvas.SetLeft(_tourPointer, at.X);
        Canvas.SetTop(_tourPointer, at.Y);
    }

    private async Task TourPointerTo(Point to, int milliseconds, int run)
    {
        if (_tourPointer is null || !_tourMotion)
        {
            TourPointer(to);
            return;
        }
        var from = _tourPointerAt;
        await Animate(milliseconds, t =>
        {
            if (run != _tourRun || _tourPointer is null)
                return;
            var e = t * t * (3 - 2 * t);
            TourPointer(new Point(from.X + (to.X - from.X) * e, from.Y + (to.Y - from.Y) * e));
        });
    }

    private static MapMarker? MarkerOf(MapContent content, string quest) =>
        content.Markers.FirstOrDefault(m => m.Group == quest && m.Objective is not null);

    private static Style TextStyle(string name) => (Style)Application.Current.Resources[name];

    private static TextBlock TourEyebrowText(string text, string brush) =>
        new() { Text = text, Style = TextStyle("EyebrowText"), Margin = new Thickness(0), Foreground = Resource(brush) };

    // ---- first-time lines (owner, 2026-10-09, the panel's "E"): the habit, said when it matters, once ----

    // The first raid after a first start: one line under the cue's kit. Never for an example or a snapshot.
    private void FirstRaidLine(ViewCue cue, bool example)
    {
        var show = !example && !SnapshotMode && !DemoMode && cue.Kind == CueKind.RaidLoading && _session.GetSetting(FirstRaidSetting) == "due";
        CueFirst.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show)
            return;
        var key = _snapshot?.ScreenshotKeys.FirstOrDefault()?.Name ?? AppTexts.ScreenshotKeyUnknown;
        ShowCueLine(AppTexts.CueFirstRaid(key: Caps.Of(key)));
        _session.SetSetting(FirstRaidSetting, "done");
        Study.Ui("first.raid");
    }

    // The cue's amber line at its widest, where the map's column has room for it; and what joins its parts.
    private const double CueLineMost = 640;
    private const string CueLineJoint = " · ";

    /// <summary>
    /// The cue's amber line (CueFirst): the first raid's, or UPDATE READY's (MainWindow.Updates). It keeps clear of the
    /// map's buttons, as the roll call's rows do, and where its parts (what its " · " joins) don't all fit on one line it
    /// breaks between them, each part whole and each line centred, as the preview label's hint goes under its title; a
    /// part too long for a line of its own breaks between its words (owner, 2026-10-15, evening page: at the smallest
    /// window the first raid's line ran under the map's buttons and lost its last word, "IN", the German one its "MIT").
    /// </summary>
    private void ShowCueLine(string text)
    {
        var room = Map.ActualWidth > 0 ? Math.Clamp(Map.ActualWidth - 2 * RollClearOfButtons, 200, CueLineMost) : CueLineMost;
        var lines = new List<string>();
        foreach (var part in text.Split(CueLineJoint))
        {
            // A pixel to spare: the line's own layout rounds its width.
            if (lines.Count > 0 && CueLineWidth(lines[^1] + CueLineJoint + part) <= room - 1)
                lines[^1] += CueLineJoint + part;
            else
                lines.Add(part);
        }
        CueFirst.MaxWidth = room;
        CueFirst.Text = string.Join("\n", lines);
        CueFirst.Visibility = Visibility.Visible;
    }

    // How wide a text stands on one line in the cue's amber line, as CueFirst draws it.
    private double CueLineWidth(string text)
    {
        var probe = new TextBlock
        {
            Text = text, FontFamily = CueFirst.FontFamily, FontSize = CueFirst.FontSize, FontWeight = CueFirst.FontWeight,
            FontStretch = CueFirst.FontStretch, CharacterSpacing = CueFirst.CharacterSpacing,
        };
        probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return probe.DesiredSize.Width;
    }

    // The first position after a first start: one line that says what it is.
    private void FirstFixNotice(bool offScreen)
    {
        if (offScreen || TourOpen || _previewing is not null || SnapshotMode || DemoMode || _session.GetSetting(FirstFixSetting) != "due")
            return;
        _session.SetSetting(FirstFixSetting, "done");
        Study.Ui("first.fix");
        ShowNotice(AppTexts.NoticeFirstFix);
    }
}
