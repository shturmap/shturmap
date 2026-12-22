#if DEVTOOLS
using Microsoft.UI.Xaml;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Session;
using Shturmap.Session.Dev;
using Shturmap.Session.Reporting;

namespace Shturmap.App;

// The developer view's ways into the main window (docs/DESIGN.md §8, "Developer aids"): F12 opens the view, F9 takes
// the last position again, F11 takes a request (MainWindow.Request); the view's triggers open the window's own dialogs and lines.
public sealed partial class MainWindow
{
    private Dev.DevController? _dev;
    private Dev.DevView? _devView;

    /// <summary>Called once the session has started: the developer view's controller, on the session's fake game
    /// (null when this session reads the real game).</summary>
    public void DevInstall(GameSession session, FakeGame? game)
    {
        _dev = new Dev.DevController(this, session, game);
        if (game is not null)
            Title = "Shturmap · developer view";
    }

    private void AddDevShortcuts(Action<Windows.System.VirtualKey, Action> add)
    {
        add(Windows.System.VirtualKey.F12, DevOpenView);
        add(Windows.System.VirtualKey.F9, () => _dev?.Repeat());
        AddRequestShortcut();
    }

    public void DevOpenView()
    {
        if (_dev is null)
            return;
        if (_devView is null)
        {
            _devView = new Dev.DevView(_dev);
            _devView.Closed += (_, _) =>
            {
                _dev.Picking = false;
                _devView = null;
            };
        }
        if (Quiet)
        {
            // A script's run takes pictures (owner, 2026-10-15, "quiet local runs"): the view stands beside the main
            // window, off every monitor as that one is and not over it, shown without activation and out of the
            // taskbar and Alt+Tab. Its two pictures are rendered from its XAML (DevView.SaveSnapshotsAsync).
            var size = _devView.AppWindow.Size;
            var place = WindowPlace.Beside(BoundsNow(), size.Width, size.Height);
            _devView.AppWindow.IsShownInSwitchers = false;
            _devView.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(place.X, place.Y, place.Width, place.Height));
            _devView.AppWindow.Show(activateWindow: false);
            AppLog.Info($"Developer view off every monitor, beside the window: {place.Width}×{place.Height} at {place.X},{place.Y}");
        }
        else
        {
            _devView.Activate();
        }
    }

    private Dev.ReviewWindow? _review;

    internal Dev.ReviewWindow? DevReview => _review;

    /// <summary>The review of quest facts (docs/DESIGN.md §8, "Developer aids", *The review window*), opened on a place's
    /// runs, or the open one read again from it. In a script's quiet run it stands off every monitor, as the view does.</summary>
    internal void DevOpenReview(Dev.Review.ReviewPlace place)
    {
        if (_dev is null)
            return;
        if (_review is not null)
        {
            _review.Load(place);
            if (!Quiet)
                _review.Activate();
            return;
        }
        _review = new Dev.ReviewWindow(place, _dev.QuestFacts, _dev.ReviewMaps());
        _review.Closed += (_, _) => _review = null;
        var scale = Content.XamlRoot?.RasterizationScale ?? 1;
        var (width, height) = ((int)Math.Round(1280 * scale), (int)Math.Round(820 * scale));
        if (Quiet)
        {
            var at = WindowPlace.Beside(BoundsNow(), width, height);
            _review.AppWindow.IsShownInSwitchers = false;
            _review.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(at.X, at.Y, at.Width, at.Height));
            _review.AppWindow.Show(activateWindow: false);
            AppLog.Info($"Review window off every monitor, beside the window: {at.Width}×{at.Height} at {at.X},{at.Y}");
        }
        else
        {
            _review.AppWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
            _review.Activate();
        }
    }

    /// <summary>A map drawing for the review's card (by its definition's key): a scene of its own with the artwork or tiles
    /// as the main map gets them (the session's cache and rules), nothing else on it; null without game data or a
    /// definition.</summary>
    internal async Task<Shturmap.Map.MapScene?> DevReviewSceneAsync(string mapKey)
    {
        if (_snapshot?.Data is not { } data || data.DefinitionFor(mapKey) is not { } definition || _session.Artwork is null)
            return null;
        var name = data.MapByNormalizedName(mapKey)?.Name;
        var artwork = await ArtworkFor(definition, name);
        return new Shturmap.Map.MapScene(definition, artwork, artwork is null ? TilesFor(definition, name) : null);
    }

    /// <summary>Plays a script (<see cref="Dev.DevController.RunScriptAsync"/>); true when its "exit" ended the app.</summary>
    public Task<bool> DevRunScriptAsync(string path) => _dev?.RunScriptAsync(path) ?? Task.FromResult(false);

    internal MapView DevMapView => Map;

    internal SessionSnapshot? DevSnapshot => Volatile.Read(ref _snapshot);

    internal void DevShowReport() => OpenReport(ReportKind.Problem, null, "devview");

    /// <summary>
    /// Holds a trader's focus as a click on its portrait in the strip does (by its name in the data's language, its
    /// normalized name or its id); null lets go, as Esc does with no card open. Returns what it couldn't find, or null.
    /// </summary>
    internal string? DevHoldTrader(string? name)
    {
        if (name is null)
        {
            HoldTrader(null, "dev");
            return null;
        }
        if (_snapshot?.Data is not { } data)
            return "no game data yet";
        if (TraderNamed(data, name) is not { } trader)
            return "no trader by that name";
        HoldTrader(trader.Id, "dev");
        return null;
    }

    /// <summary>Settings' Text size set to a step ("normal", "larger", "largest"), as its row sets it; what the factor
    /// comes to, for the view's log ("Text size: ×1.5 (Windows 1, settings largest)").</summary>
    internal string DevTextSize(string step)
    {
        ChooseTextSize(Rules.TextSize.Parse(step));
        return TextScale.Said("Text size");
    }

    /// <summary>Settings' Language set to a culture's language for this run, as a choice there sets it, not saved; what
    /// the session chose, for the view's log. The game data comes in it a moment later, when its language changed.</summary>
    internal async Task<string> DevLanguageAsync(string culture)
    {
        if (Shturmap.Core.UiLanguage.CodeOf(culture) is not { } code)
            return $"language {culture}: not a culture this Windows knows";
        await SwitchLanguageAsync(code, save: false);
        return "Language: " + GameSession.Describe(_session.Language);
    }

    /// <summary>A quest's card held, as "--show-quest" does (for a script's snapshot).</summary>
    internal void DevShowQuest(string name)
    {
        ShowQuest = name;
        if (_snapshot is { } s)
            ShowQuestForSnapshot(s);
    }

    /// <summary>
    /// Points at a quest, one of its objectives or an item as the pointer on one of its places on the map would (for a
    /// script's snapshot): the same focus, its rows lit and a list one of them stands in out of view scrolled to it, with no
    /// mouse to hold it or to let go of it. With <paramref name="card"/>, a quest's hover card opens too, at the map's middle,
    /// as a rest on its place opens it (owner, 2026-11-01). Null points at nothing again.
    /// </summary>
    internal void DevPoint(Focus? focus, bool card = false)
    {
        ScriptedPointer = focus is not null;
        if (_devPlace is { } before)
            _cards.Exit(before);
        _devPlace = null;
        // As OnMarkerHovered does: the rail's place is kept as the light comes on, and in a raid it goes back there as
        // the light goes out (Rules.LitRowReturn).
        if (focus is not null)
            KeepRailHome();
        Linked.Set(focus, bringIntoView: true);
        if (focus is null)
            RailBack();
        if (!card || focus?.Quests.FirstOrDefault() is not { } quest)
            return;
        _devPlace = new object();
        var middle = Map.TransformToVisual(Content).TransformPoint(new Windows.Foundation.Point(Map.ActualWidth / 2, Map.ActualHeight / 2));
        _cards.Enter(_devPlace, new CardKey.Quest(quest, focus.Objective), MarkAt(middle));
    }

    // The place a "point … card" stands for, while its hover card is open.
    private object? _devPlace;

    /// <summary>
    /// Moves the pointer, as far as the linked highlight goes, onto a quest's block in the lists and from there into
    /// one of its objectives' lines ("&lt;objective id&gt;"), its first need cell ("cell") or a gold line that is a
    /// key ("key"); with no quest, out of the innermost thing it is in. It runs the code the pointer's own events
    /// call, so a script can check what a mouse would do without one. Returns what it couldn't find, or null.
    /// </summary>
    internal string? DevHover(string? questId, string? objectiveId = null, string? part = null)
    {
        if (questId is null)
        {
            if (Linked.DevSource is { } source)
                Linked.DevPointer(source, enters: false);
            ScriptedPointer = Linked.DevSource is not null;
            return null;
        }
        var root = Content.XamlRoot;
        if (DevQuestRow(questId) is not { } row)
            return "no row of that quest in the lists";
        // In view first, as a player scrolls to a row before resting on it.
        row.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        ((FrameworkElement)Content).UpdateLayout();
        var inside = Linked.DevLive(root, row).ToList();
        var chain = new List<FrameworkElement> { row };
        switch (part)
        {
            case "cell":
                if (inside.OfType<Picture>().FirstOrDefault(e => Linked.GetItem(e) is not null) is not { } cell)
                    return "no need cell on that quest's row";
                chain.Add(cell);
                break;
            case "key":
                if (inside.FirstOrDefault(e => e is Microsoft.UI.Xaml.Controls.Border && Linked.GetItem(e) is not null) is not { } key)
                    return "no line that is one key under that quest";
                chain.AddRange(inside.Where(e => Linked.GetObjective(e) is not null && Linked.DevLive(root, e).Contains(key)));
                chain.Add(key);
                break;
            default:
                if (objectiveId is null)
                    break;
                if (inside.FirstOrDefault(e => Linked.GetObjective(e) == objectiveId) is not { } line)
                    return "no line of that objective under the quest";
                chain.Add(line);
                break;
        }
        ScriptedPointer = true;
        foreach (var element in chain)
            Linked.DevPointer(element, enters: true);
        return null;
    }

    /// <summary>
    /// "pointer &lt;fx&gt; &lt;fy&gt; | leave" (2026-10-26): the mouse onto the map at those fractions of its size, through
    /// the code its own moves call, or off it; a script's pointer stays whichever window is active, as "hover"'s does
    /// (<see cref="ScriptedPointer"/>). Says the square under it.
    /// </summary>
    internal string DevPointerOnMap((double X, double Y)? at)
    {
        ScriptedPointer = true;
        return Map.DevPointer(at);
    }

    /// <summary>
    /// "deco &lt;figure&gt; [&lt;n&gt;] hover|click | hits" (owner, 2026-11-01; docs/DESIGN.md "Halloween", *The reactions*): the
    /// pointer over one of Halloween's figures, or a click on it, through the code the pointer's own events call; or what the
    /// window's hit test finds over the decoration. Says what it did.
    /// </summary>
    internal string DevDeco(DevScript.DecoAct act, string figure, int n)
    {
        if (_mapDeco is null)
            return "no decoration: not the season (--halloween dresses a run up)";
        if (act == DevScript.DecoAct.Hits)
            return _mapDeco.DevHits();
        var which = figure switch
        {
            "stone" => DecoFigure.Stone,
            "cross" => DecoFigure.Cross,
            "pumpkin" => DecoFigure.Pumpkin,
            _ => DecoFigure.Spider,
        };
        return _mapDeco.DevTouch(which, n, act == DevScript.DecoAct.Click ? DecoTouch.Click : DecoTouch.Hover);
    }

    // A quest's own block in the lists: not the glance's NEXT (an objective's row), not a glyph on a folded card.
    private FrameworkElement? DevQuestRow(string questId) =>
        Linked.DevLive(Content.XamlRoot)
            .Where(e => Linked.GetQuest(e) == questId && Linked.GetObjective(e) is null && !Linked.GetInline(e) && e.ActualHeight > 0 && !_cards.Contains(e))
            .OrderByDescending(e => e.ActualHeight).FirstOrDefault();

    /// <summary>
    /// "show &lt;quest&gt; at row" (owner, 2026-10-15, D10): the quest's card held at its own row in the rail, as a click on
    /// the row holds it: the pointer onto the row, then the tap, through the code the pointer's own events call, so the
    /// card opens where a click opens it (a row near the window's foot: the card's place and its move up can be pictured).
    /// The row is scrolled into view first, as a player would scroll to it. Returns what it couldn't find, or null.
    /// </summary>
    internal string? DevHoldAtRow(string questId)
    {
        if (DevQuestRow(questId) is not { } row)
            return "no row of that quest in the lists";
        row.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        ((FrameworkElement)Content).UpdateLayout();
        ScriptedPointer = true;
        Linked.DevPointer(row, enters: true);
        Linked.DevClick(row);
        return null;
    }

    /// <summary>
    /// "focus &lt;part&gt;" (QA pass, 2026-10-15: no step could focus a status bar button, so no still showed a focus ring):
    /// the keyboard focus on the control of that x:Name, or, where it takes none itself (the map, the rail), on the first
    /// control inside it that does, as Tab moves it there (FocusState.Keyboard: its ring shows). The window isn't activated.
    /// Returns what it couldn't do, or null.
    /// </summary>
    internal async Task<string?> DevFocusAsync(string name)
    {
        if (name.ToLowerInvariant() is "next" or "previous")
        {
            // As Tab and Shift+Tab move it, sent to nothing: the app's own focus manager is asked.
            var way = name.Equals("next", StringComparison.OrdinalIgnoreCase) ? Microsoft.UI.Xaml.Input.FocusNavigationDirection.Next
                : Microsoft.UI.Xaml.Input.FocusNavigationDirection.Previous;
            var stepped = await Microsoft.UI.Xaml.Input.FocusManager.TryMoveFocusAsync(way, new Microsoft.UI.Xaml.Input.FindNextElementOptions { SearchRoot = Content });
            AppLog.Info($"Developer view: focus {name}: {DevFocused()}");
            return stepped.Succeeded ? null : "it didn't move";
        }
        if (((FrameworkElement)Content).FindName(name) is not FrameworkElement element || !Shown(element))
            return "no such control shown in the window";
        DependencyObject? target = element is Microsoft.UI.Xaml.Controls.Control { IsTabStop: true, IsEnabled: true } ? element
            : Microsoft.UI.Xaml.Input.FocusManager.FindFirstFocusableElement(element);
        if (target is null)
            return "nothing in it takes the focus";
        var moved = await Microsoft.UI.Xaml.Input.FocusManager.TryFocusAsync(target, FocusState.Keyboard);
        AppLog.Info("Developer view: focus on " + DevFocused());
        return moved.Succeeded ? null : "it didn't take the focus";
    }

    // What has the keyboard's focus: its x:Name or its type, what a screen reader calls it and its status.
    private string DevFocused()
    {
        var now = Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(Content.XamlRoot);
        var named = (now as FrameworkElement)?.Name is { Length: > 0 } n ? n : now?.GetType().Name ?? "nothing";
        if (now is not UIElement element || Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(element) is not { } peer)
            return named;
        return $"{named} [{peer.GetName()}] {peer.GetAutomationControlType()} {peer.GetItemStatus()}".TrimEnd();
    }

    /// <summary>A "key" step: a key on the quest row, marker or tab that has the focus, through the code its own key press
    /// calls (docs/QUESTVIEW.md §15). Nothing is sent to the system.</summary>
    internal string DevKey(string key)
    {
        var code = Enum.Parse<Windows.System.VirtualKey>(key, ignoreCase: true);
        var now = Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(Content.XamlRoot) as DependencyObject;
        var row = now;
        while (row is not null and not Controls.QuestLineRow)
            row = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(row);
        var taken = now is Controls.QuestTabButton tab ? tab.Press(code) : row is Controls.QuestLineRow line && line.Press(code);
        return $"key {key}: {(taken ? "taken" : "not taken")}, focus on {DevFocused()}";
    }

    /// <summary>
    /// Tells the cards where the pointer has been, in the window's coordinates, as the window does with every move
    /// of the mouse: a script can then check what a pointer heading for a card does (CardAim) without one.
    /// </summary>
    internal void DevTrail(IEnumerable<Windows.Foundation.Point> places)
    {
        foreach (var place in places)
            _cards.PointerAt(place);
    }

    /// <summary>"cards enter | leave | tick &lt;n&gt;": the pointer onto the open card or off it, or a click on a box of a quest's
    /// short card. Then the open cards' titles, first to last ("none" without any), a held one marked, and a short card's lines.</summary>
    internal string DevCards(string act = "", int n = 1)
    {
        if (act is "enter" or "leave")
            _cards.DevOver(act == "enter");
        else if (act == "tick" && _cards.Cards.OfType<ShortCard>().FirstOrDefault()?.DevTick(n) != true)
            return "no such box";
        var cards = _cards.Cards.OfType<ICard>().Select((c, i) => c.Mode == CardMode.Held ? c.Title + " (held)" : c is ShortCard card ? $"{c.Title} ({card.DevLines()}) at {_cards.DevPlace(i)}" : c.Title).ToList();
        return cards.Count == 0 ? "none" : string.Join(" > ", cards);
    }
    /// <summary>
    /// "trigger contend": the window's thread waits <paramref name="hold"/> for a lock another thread holds, from inside a
    /// frame XAML is drawing (its Rendering event), as XAML's layout of a template waited for the runtime's table of COM
    /// wrappers in the crash of 2026-11-04 (Rules.WindowThreadContext): with the runtime's own wait, which dispatches window
    /// messages, XAML could be entered again from it and end the process; through the window's context the wait dispatches
    /// nothing. What the wait went through goes into the app log once it's over.
    /// </summary>
    internal string DevContend(TimeSpan hold)
    {
        var gate = new object();
        var holding = 0;
        EventHandler<object>? frame = null;
        frame = (_, _) =>
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= frame;
            var holder = new Thread(() =>
            {
                lock (gate)
                {
                    Volatile.Write(ref holding, 1);
                    Thread.Sleep(hold);
                }
            }) { IsBackground = true, Name = "Developer view: contend" };
            holder.Start();
            while (Volatile.Read(ref holding) == 0)
                Thread.SpinWait(50);
            var context = SynchronizationContext.Current as WindowThreadContext;
            var before = context?.Waits ?? 0;
            // Work queued for the window's thread before the wait, as XAML's own was: it runs inside the wait only if the
            // wait dispatches, and then it lays the window out again from inside XAML's frame.
            var waiting = false;
            var ranInside = false;
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.High, () =>
            {
                ranInside = waiting;
                if (waiting)
                    ((FrameworkElement)Content).UpdateLayout();
            });            var started = DateTime.Now;
            waiting = true;
            lock (gate)
            {
            }
            waiting = false;
            var waited = (DateTime.Now - started).TotalMilliseconds;
            AppLog.Info(FormattableString.Invariant($"Developer view: contend: the window's thread waited {waited:0} ms for a held lock inside a frame, ")
                        + (context is null ? "with the runtime's own wait" : FormattableString.Invariant($"through the window's context ({context.Waits - before} waits)"))
                        + (ranInside ? "; work queued for the thread ran inside the wait" : "; nothing ran inside the wait"));
        };
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += frame;
        Map.Redraw();
        return FormattableString.Invariant($"contend: the window's thread waits {hold.TotalMilliseconds:0} ms for a held lock in the next frame");
    }

    internal void DevShowCrash()
    {
        CrashRecord record;
        try
        {
            throw new InvalidOperationException("Example crash from the developer view");
        }
        catch (InvalidOperationException e)
        {
            record = CrashRecords.FromException(e, "devview", "ui", true, App.Reporter.Info, AppLog.Tail(5), DateTime.Now, null);
        }
        AskAboutCrashes([record]);
    }

    /// <summary>
    /// An update ready to apply, as a download that just completed leaves it (Updater.DevReady): the band, and the
    /// UPDATE READY cue where it is due, never in a snapshot run (RESTART NOW finds no download here and says so). The
    /// version is the next patch of this one, so both say its line's name ("0.6.1 · OKAMI"); "0.2.1" where this one has
    /// no number. Returns it, or null before the updates have started.
    /// </summary>
    internal string? DevShowUpdateReady()
    {
        if (_updater is null)
            return null;
        var version = WhatsNew.VersionOf(GameSession.Version) is { } v ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build) + 1}" : "0.2.1";
        _updater.DevReady(version);
        return version;
    }

    /// <summary>
    /// The window and the map as PNGs (as "--snapshot" does), the cue alone while one is up, and the developer view's two
    /// tabs when it is open. The step ends with the window's pictures: the view's tabs are taken after them while the
    /// script goes on (release UI QA pass of 0.7.0, F2: with the PC busy each picture waited some 0.3 to 0.5 s for a
    /// frame, so the tabs made a step of about 3 s, and a still after another inside a motion, the roll call's t1 and
    /// t3, came after the cue had gone).
    /// </summary>
    internal async Task DevSnapshotAsync(string folder)
    {
        await SaveSnapshotAsync(folder);
        // The cue alone, with its transparency (cue.png), right after map.png: window.png shows the map's panel empty, so
        // a cue's dark band (YOUR EXTRACTS THIS RAID's going with its rows, its title's halo) shows only over map.png, put
        // in at the place the log line gives.
        if (CuePanel.Visibility == Visibility.Visible && CuePanel.ActualHeight > 0)
            await DevCueSnapshotAsync(folder);
        await DevRequestSnapshotAsync(folder);
        // The review window, when open, at the step's own moment (review.png).
        if (_review is not null)
        {
            try
            {
                await _review.SaveSnapshotAsync(this, folder);
            }
            catch (Exception e)
            {
                AppLog.Warn("Snapshot: the review window's picture failed", e);
            }
        }
        if (_devView is not null)
            _devViewPictures = DevViewPicturesAsync(_devViewPictures, _devView, folder);
    }

    // A cue on its way out: once its fade has ended, until it is taken away a moment later, a still draws it with no pixel
    // (not written); taken away while it is drawn (the fade's end collapses it), the render fails with "Value does not
    // fall within the expected range" (release UI QA pass of 0.7.0, F2: the step failed, and the view's tabs went with
    // it). Each says so in the app log instead.
    private async Task DevCueSnapshotAsync(string folder)
    {
        var at = CuePanel.TransformToVisual(Map).TransformPoint(new Windows.Foundation.Point(0, 0));
        try
        {
            if (await RenderToPngAsync(CuePanel, Path.Combine(folder, "cue.png"), unlessEmpty: true))
                AppLog.Debug(FormattableString.Invariant($"Snapshot: cue.png at {at.X:0},{at.Y:0} DIP in the map's panel"));
            else
                AppLog.Debug("Snapshot: no cue.png, the cue faded out (drawn empty)");
        }
        catch (ArgumentException e)
        {
            AppLog.Debug("Snapshot: no cue.png, the cue gone while it was drawn (" + e.Message + ")");
        }
    }

    // The developer view's tabs of each still, one still's after the other's.
    private Task _devViewPictures = Task.CompletedTask;

    private static async Task DevViewPicturesAsync(Task before, Dev.DevView view, string folder)
    {
        await before;
        try
        {
            await view.SaveSnapshotsAsync(folder);
        }
        catch (Exception e)
        {
            AppLog.Warn("Snapshot: the developer view's pictures failed", e);
        }
    }

    internal Task<bool> DevRenderAsync(UIElement element, string path) => RenderToPngAsync(element, path);

    /// <summary>The standing notice's UNDO clicked, through the code the click calls (a script's "story undo"). What was done.</summary>
    internal Task<string> DevUndoNoticeAsync() => UndoNoticeAsync("dev");

    /// <summary>What's New of the newest version, as help's link shows it, or of the version named (its card alone; owner,
    /// 2026-10-15, D10: 0.4.0's extracts preview); with a line (counted from 1), the pointer on it: its preview starts at
    /// once.</summary>
    internal string? DevWhatsNew(int line, string? version = null)
    {
        if (DevWhatsNewSection(version) is not { } newest)
            return version is null ? "no What's New in this build" : $"no What's New {version} in this build";
        ShowWhatsNew([newest], "dev");
        // The pointer off the line it was on: its tint goes, but on the line held (WhatsNewPointerExited).
        if (_devWhatsNewRow is { } was && !ReferenceEquals(was, _whatsNewHeldRow))
            was.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _devWhatsNewRow = null;
        if (line < 1)
        {
            // The pointer off the card: a preview ends, as it does when the pointer leaves a line.
            Preview(null, TimeSpan.FromMilliseconds(1));
            return null;
        }
        if (line > newest.Items.Count)
            return $"What's New {newest.Label} has {newest.Items.Count} lines";
        // The line takes the linked tint, as the pointer's way onto it gives it (WhatsNewPointerEntered; release UI QA pass of
        // 0.8.0, 2026-11-04: "the line tinted" couldn't be checked), and "whatsnew leave" takes it off again.
        ((FrameworkElement)Content).UpdateLayout();
        var key = $"{newest.Label}:{line - 1}";
        if (DevWhatsNewRows(Content).FirstOrDefault(r => r.Tag as string == key) is { } row)
        {
            row.Background = Resource("LinkBrush");
            _devWhatsNewRow = row;
        }
        // As the pointer's way onto the line asks (WhatsNewPreviewOf): a line about the tour previews nothing, and the
        // preview of the line before ends, as the pointer's leaving that line ends it; no label over nothing staged.
        Preview(WhatsNewPreviewOf(key), TimeSpan.FromMilliseconds(1));
        return null;
    }

    // The What's New line a script's "whatsnew click" put the pointer on, for its "whatsnew leave".
    private Microsoft.UI.Xaml.Controls.Grid? _devWhatsNewRow;

    /// <summary>
    /// A click on the newest version's n-th What's New line (counted from 1), as the mouse makes it: the pointer onto
    /// the line, then the tap, through the code the pointer's own events call, so the tap holds the line's preview, or
    /// on the line held lets it go (owner, 2026-10-27, D4 B; Rules.WhatsNew.Click). The card shows first if it isn't up.
    /// Returns what it couldn't find, or null.
    /// </summary>
    internal string? DevWhatsNewClick(int line, string? version = null)
    {
        if (DevWhatsNewSection(version) is not { } newest)
            return version is null ? "no What's New in this build" : $"no What's New {version} in this build";
        if (line < 1 || line > newest.Items.Count)
            return $"What's New {newest.Label} has {newest.Items.Count} lines";
        if (!ViewModel.WhatsNewShown || !_whatsNewShown.Contains(newest))
        {
            ShowWhatsNew([newest], "dev");
            ((FrameworkElement)Content).UpdateLayout();
        }
        var key = $"{newest.Label}:{line - 1}";
        if (DevWhatsNewRows(Content).FirstOrDefault(r => r.Tag as string == key) is not { } row)
            return $"line {line} of What's New {newest.Label} isn't in the window";
        _devWhatsNewRow = row;
        WhatsNewPointerEntered(row);
        WhatsNewTapped(row);
        return null;
    }

    // The newest version's section, or the one a script names ("0.4.0", as docs/whats-new.md heads it).
    private WhatsNew.Section? DevWhatsNewSection(string? version) =>
        version is null ? WhatsNewSections.FirstOrDefault() : WhatsNewSections.FirstOrDefault(s => s.Label == version);

    /// <summary>The pointer leaves the line a script's "whatsnew click" put it on (or, with none, the card), as moving
    /// off it does, the tour's layer coming over it too: what the line's PointerExited does.</summary>
    internal string? DevWhatsNewLeave()
    {
        var row = _devWhatsNewRow;
        _devWhatsNewRow = null;
        WhatsNewPointerExited(row);
        return null;
    }

    // What's New's lines in the window: the rows its card's template made (MainWindow.xaml, WhatsNewRow).
    private static IEnumerable<Microsoft.UI.Xaml.Controls.Grid> DevWhatsNewRows(DependencyObject under)
    {
        for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(under); i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(under, i);
            if (child is Microsoft.UI.Xaml.Controls.Grid { DataContext: WhatsNewRow, Tag: string } row)
            {
                yield return row;
                continue;
            }
            foreach (var deeper in DevWhatsNewRows(child))
                yield return deeper;
        }
    }

    /// <summary>Ends the tour as Esc does ("tour end"); false when none is up.</summary>
    internal bool DevEndTour()
    {
        if (!TourOpen)
            return false;
        CloseTour("dev");
        return true;
    }

    /// <summary>The made-up raid of the previews replayed on Customs, as at a raid's end (the map switches to Customs).</summary>
    internal async Task<string?> DevReplayAsync()
    {
        if (_snapshot?.Data is not { } data || data.MapByNormalizedName("customs") is not { } customs)
            return "no data for Customs";
        var content = Shturmap.Map.MapContentBuilder.Build(data, customs.Id, [], new HashSet<string>());
        if (ReplayExample(data, content) is not { } example)
            return "no example raid on Customs";
        if (_snapshot.Map?.NormalizedName != "customs")
            await _session.SelectMapAsync("customs");
        // The artwork of a map just picked takes a moment; the replay waits for its scene (ApplyReplay).
        ShowCue(new ViewCue(CueKind.RaidOver, example.MapName, TimeSpan.FromMinutes(example.Minutes), Replay: example), "dev");
        return null;
    }

    /// <summary>SEEN IN YOUR STASH with the example items (MainWindow.StashCue), as a reading shows it.</summary>
    internal string? DevStashCue()
    {
        if (_snapshot?.Data is not { } data)
            return "no data";
        ShowCue(StashExampleCue(data), "dev");
        return null;
    }

    /// <summary>The developer script's "glance" (DevScript.GlanceOf): the made-up in-raid glance's reading n, or its screenshot being read, in a raid; what
    /// was done, or why not.</summary>
    internal string DevGlance(int reading)
    {
        if (_snapshot is not { } s)
            return "glance: no snapshot yet";
        if (s.Data is null)
            return "glance: no data yet";
        if (!ViewModel.InRaid)
            return "glance: not in a raid";
        if (reading <= DevScript.GlanceReading)
        {
            HoldGlanceUnderway(reading == DevScript.GlanceReading, s);
            return "glance: " + (reading == DevScript.GlanceReading ? "a screenshot being read" : "read, nothing to show")
                   + (GlanceUp ? " (the plate up)" : _glanceUnderwayWaits ? " (waiting for the cue to go)" : " (no plate)");
        }
        ShowGlanceExample(reading, s);
        return $"glance: reading {reading}" + (GlanceUp ? "" : _glanceWaiting is not null ? " (waiting for the cue to go)" : " (not shown)");
    }

    /// <summary>
    /// The developer script's "desk prices" and "desk probe &lt;n&gt;" (2026-10-26): the step, with the page's pictures looked
    /// at in the frame before it and in the first frame after it (DeskBoard.PicturesDrawnAsync), so a page built again is
    /// seen to draw them at once, not blank until their files are decoded again.
    /// </summary>
    internal async Task<string> DevDeskProbedAsync(DevScript.DeskStep step)
    {
        (int Drawn, int Judged, int Entering) before = _deskChosen ? await StashDesk.PicturesDrawnAsync() : (0, 0, 0);
        var head = StashDesk.View?.Sheet.Totals;
        // The step and the page built again, all before the next frame; the render asked for at once is that frame.
        var done = DevDesk(step);
        var after = StashDesk.PicturesDrawnAsync();
        var drawn = await after;
        var now = StashDesk.View?.Sheet.Totals;
        var line = $"{done}; pictures drawn in the frame before: {before.Drawn} of {before.Judged}, in the first frame after: {drawn.Drawn} of {drawn.Judged}" +
                   (drawn.Entering > 0 ? $" ({drawn.Entering} more coming in)" : "") +
                   (head is not null && now is not null ? $"; totals {head.OnYou:0}/{head.Stash:0} -> {now.OnYou:0}/{now.Stash:0}" : "");
        AppLog.Info("Developer view: " + line);
        return line;
    }

    /// <summary>
    /// The developer script's "desk clear" (2026-11-01): settings opened as the gear opens it (without the focus, in a quiet
    /// run), unless it is open, and its CLEAR THE DESK clicked through the code the click calls, which closes settings. What
    /// was done, with where the notice and its UNDO stand in the window (DIP) and whether settings, a popup a still of the
    /// window doesn't show, still stands over them (design review of 0.7.5: it covered the notice before the click closed it).
    /// </summary>
    internal async Task<string> DevDeskClearAsync()
    {
        if (!SettingsFlyout.IsOpen && !await OpenSettingsForSnapshotAsync())
            return "desk: settings didn't open";
        if (!ViewModel.HasDeskPage)
            return "desk: CLEAR THE DESK is dead, no page in this mode";
        var done = await ClearDeskAsync("dev");
        await Task.Delay(150); // the notice laid out
        var root = (UIElement)Content;
        Windows.Foundation.Rect? Place(FrameworkElement? e) => e is { ActualWidth: > 0 } && (e.Visibility == Visibility.Visible)
            ? e.TransformToVisual(root).TransformBounds(new Windows.Foundation.Rect(0, 0, e.ActualWidth, e.ActualHeight)) : null;
        static string Say(Windows.Foundation.Rect? r) => r is { } b ? FormattableString.Invariant($"{b.X:0},{b.Y:0} {b.Width:0}×{b.Height:0}") : "none";
        var notice = Place(MapNotes.Children.FirstOrDefault() as FrameworkElement);
        var undo = ViewModel.NoticeOffersUndo ? Place(NoticeUndo) : null;
        // The flyout's frame: its content's parents up to the presenter that draws its border and padding.
        var frame = SettingsFlyout.Content as FrameworkElement;
        while (frame is not null and not Microsoft.UI.Xaml.Controls.FlyoutPresenter)
            frame = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(frame) as FrameworkElement;
        var settings = SettingsFlyout.IsOpen ? Place(frame ?? SettingsFlyout.Content as FrameworkElement) : null;
        static bool Meet(Windows.Foundation.Rect? a, Windows.Foundation.Rect? b) => a is { } x && b is { } y
            && x.X < y.X + y.Width && y.X < x.X + x.Width && x.Y < y.Y + y.Height && y.Y < x.Y + x.Height;
        var line = $"{done}; the notice at {Say(notice)}, its UNDO at {Say(undo)}, "
            + (settings is null ? "settings closed" : $"settings at {Say(settings)}"
               + (Meet(settings, undo) ? ": settings covers UNDO" : Meet(settings, notice) ? ": settings covers part of the notice" : ": settings covers none of the notice"));
        AppLog.Info("Developer view: " + line);
        return line;
    }

    /// <summary>
    /// The developer script's "desk remove" (owner, 2026-12-22): the × at a window's head clicked as the pointer clicks it,
    /// or the keyboard put on it. What was done, with how far the page was scrolled before and after (the page doesn't jump)
    /// and the totals.
    /// </summary>
    internal async Task<string> DevDeskRemoveAsync(DevScript.DeskStep step)
    {
        var region = Core.Desk.DeskRegion.WindowKey(step.Region);
        var focus = step.Act == DevScript.DeskAct.FocusRemove;
        var (from, had) = (StashDesk.ScrolledTo, StashDesk.View?.Sheet.Totals);
        if (!_deskChosen || !StashDesk.Close(region, focus))
            return "desk: no × for " + step.Region;
        await Task.Delay(150); // the page laid out anew
        var has = StashDesk.View?.Sheet.Totals;
        var line = FormattableString.Invariant($"desk: {(focus ? "the keyboard on the × of" : "removed")} {step.Region}, the page scrolled {from:0} -> {StashDesk.ScrolledTo:0} DIP, ")
            + FormattableString.Invariant($"totals {had?.OnYou:0}/{had?.Stash:0} -> {has?.OnYou:0}/{has?.Stash:0}, UNDO {(ViewModel.NoticeOffersUndo ? "offered" : "not offered")}");
        AppLog.Info("Developer view: " + line);
        return line;
    }

    /// <summary>The developer script's "desk" (DevScript.DeskOf): what was done, or why not.</summary>
    internal string DevDesk(DevScript.DeskStep step)
    {
        if (_snapshot is not { } s)
            return "desk: no snapshot yet";
        switch (step.Act)
        {
            case DevScript.DeskAct.Prices:
                // New prices, as tarkov.dev's next item file brings them: the made-up desk's flea prices a tenth up,
                // the same reading, so nothing comes in.
                if (_deskExample is not { } shown)
                    return "desk: the made-up desk isn't up";
                _deskExamplePriced *= 1.1;
                _deskExample = MadeUpDesk(s, shown.Reading) with { Changed = shown.Changed, First = shown.First };
                UpdateDesk(s);
                return $"desk: prices ×{_deskExamplePriced:0.###}, the same reading";
            case DevScript.DeskAct.Reading:
                if (s.Data is null)
                    return "desk: no data yet";
                ShowDeskExample(step.Reading, s);
                return $"desk: reading {step.Reading}" + (_deskChosen ? "" : " (not shown: " + State + ")");
            case DevScript.DeskAct.Read:
                if (s.Data is null)
                    return "desk: no data yet";
                return StageDeskReading(step.Reading, step.N, s);
            case DevScript.DeskAct.Plan:
                LeaveDesk("dev");
                return "desk: plan";
            case DevScript.DeskAct.Show:
                SetDesk(true, "dev");
                return "desk: shown" + (_deskChosen ? "" : " (not: " + State + ")");
            case DevScript.DeskAct.ShowPin:
                // The n-th pinned line in the rail's foot clicked, from the top, as the pointer's click does.
                if (!_deskChosen)
                    return "desk: the desk isn't up";
                if (step.N > _deskFootKeys.Count)
                    return $"desk: no pinned line {step.N} in the rail's foot ({_deskFootKeys.Count} there)";
                var line = _deskFootKeys[step.N - 1];
                ShowDeskPin(line, "dev");
                return $"desk: showed the pinned {line}";
            case DevScript.DeskAct.Rule:
                SetDeskRule(Core.Desk.DeskCopyRule.Of(step.Rule), "dev");
                return "desk: rule " + _deskRule.Format();
            case DevScript.DeskAct.UnpinAll:
                UnpinAllDesk();
                return "desk: every pin taken";
        }
        if (_deskShown is not { } view || !_deskChosen)
            return "desk: the desk isn't up";
        var key = view.Sheet.Regions.Select(r => r.Region.Key)
            .FirstOrDefault(k => k == step.Region || k == Core.Desk.DeskRegion.WindowKey(step.Region));
        if (key is null)
            return "desk: no region " + step.Region;
        var cell = step.Slot is { } named ? StashDesk.CellOf(new DeskCellKey(key, named, 0, 0))
            : step.I < 0 ? StashDesk.FirstCellOf(key) : StashDesk.CellAt(key, step.I, step.J);
        if (cell is null)
            return $"desk: no cell of {key} at {step.Slot ?? $"{step.I},{step.J}"} on the page";
        var at = cell.Key.ToString();
        switch (step.Act)
        {
            case DevScript.DeskAct.Pin:
                StashDesk.Point(cell);
                return $"desk: {ToggleDeskPin(cell.Key, "dev")} {at}";
            case DevScript.DeskAct.Unpin:
                if (!DeskPins.IsPinned(_deskPins, cell.Key))
                    return $"desk: {at} isn't pinned";
                return $"desk: {ToggleDeskPin(cell.Key, "dev")} {at}";
            case DevScript.DeskAct.Copy:
                StashDesk.Point(cell);
                var copy = CopyDeskCell(cell, "dev", clipboard: false);
                return $"desk: clicked {at}: {copy.State}" + (copy.Copies ? " " + DeskCards.Clipboard(copy) : "");
            case DevScript.DeskAct.Pick:
                var ids = cell.Sheet.Cell.Ids;
                if (ids.Count < 2 || step.N > ids.Count)
                    return $"desk: {at} has no candidate {step.N}";
                // The candidates as its card lists them.
                if (DeskCards.Of(cell.Region, cell.Sheet, DeskContext(view)).Candidates is not { Count: > 0 } candidates || step.N > candidates.Count)
                    return $"desk: {at}'s card lists no candidate {step.N}";
                PickDeskCell(cell.Key, candidates[step.N - 1].ItemId, "dev");
                return $"desk: picked {candidates[step.N - 1].Name} for {at}";
        }
        StashDesk.Point(cell);
        return $"desk: pointed at {at}";
    }

    // After the developer view's last pictures (DevSnapshotAsync).
    internal async Task DevExitAsync()
    {
        await _devViewPictures;
        _devView?.Close();
        ((App)Application.Current).EndSession();
        Application.Current.Exit();
    }
}
#endif
