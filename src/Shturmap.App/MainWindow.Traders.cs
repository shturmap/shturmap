using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Core;
using Shturmap.Core.Quests;
using Shturmap.Core.Raid;
using Shturmap.Data.TarkovDev;
using Shturmap.Session;

namespace Shturmap.App;

// The trader strip under the MAP list (owner, 2026-10-17: "some players want to level a specific trader or want to
// work towards specific unlocks of these traders ... you can only select by map and not by trader. I at the same time
// want to keep the UI footprint lean"; from a panel of three, "B"; docs/DESIGN.md §4, "Screen anatomy", *The trader
// strip*). A portrait per trader with active quests and their count; pointing at one lights that trader's quests, a
// click holds the focus. The focus is this run's: never saved, kept until let go (Rules.TraderFocus).
public sealed partial class MainWindow
{
    // The trader whose focus is held, or null.
    private string? _heldTrader;

    /// <summary>"--trader-focus &lt;name&gt;" (snapshots): holds that trader's focus once the data is there, as a click
    /// on the portrait does (by the trader's name in the data's language or tarkov.dev's normalized name, "ragman").</summary>
    public string? TraderFocusOnStart { get; set; }

    // Each active quest and the trader who gave it, as the data names them; a story chapter or step counts for no trader
    // (docs/QUESTVIEW.md §3's build ruling, 2026-12-19).
    private static IEnumerable<(string QuestId, string? TraderId)> ActiveByTrader(SessionSnapshot s) =>
        s.Data is not { } data ? []
            : s.Quests.Values.Where(q => q.State == QuestState.Active && data.Tasks.GetValueOrDefault(q.QuestId)?.Story is null)
                .Select(q => (q.QuestId, data.Tasks.GetValueOrDefault(q.QuestId)?.Trader));

    // The trader who gave a quest, or null; none for a story chapter or step.
    private static string? TraderOf(SessionSnapshot s, string questId) =>
        s.Data?.Tasks.GetValueOrDefault(questId) is { Story: null } task ? task.Trader : null;

    // The held trader's name, for the maps' counts ("Ragman 2"); null without a focus.
    private string? HeldTraderName(SessionSnapshot s) =>
        _heldTrader is not { } trader ? null : s.Data?.TraderName(trader) is { Length: > 0 } name ? name : trader;

    // How many of the held trader's quests a map's row holds, to complete or to progress.
    private int HeldCountOn(MapPlanView plan) =>
        _heldTrader is { } trader ? PlanList.ByTrader(plan.Finish.Concat(plan.Progress).Select(q => q.TraderId)).GetValueOrDefault(trader) : 0;

    // What the map draws as the held focus: the trader's active quests (in a raid too).
    private IReadOnlySet<string> HeldOnMap(SessionSnapshot s) => TraderFocus.OnMap(_heldTrader, ActiveByTrader(s));

    private static readonly IReadOnlySet<string> NoQuests = new HashSet<string>();

    // The strip: every trader with active quests between raids; in a raid (or while one loads) only the held one.
    private void UpdateTraders(SessionSnapshot s)
    {
        if (s.Data is not { } data)
        {
            ViewModel.Traders = [];
            Linked.Held = NoQuests;
            return;
        }
        // Between raids the held trader's own rows wear the static look's bar (a hold never breathes); in a raid the raid
        // card is unchanged.
        Linked.Held = s.Raid.Phase == RaidPhase.Menu ? HeldOnMap(s) : NoQuests;
        var strip = TraderFocus.Strip(ActiveByTrader(s), data.Traders.Keys.ToList(), _heldTrader);
        var shown = TraderFocus.Shown(strip, _heldTrader, s.Raid.Phase != RaidPhase.Menu);
        // One row, never two: the cells share the rail's width, the portraits and counts scaling with them (TraderStrip).
        var cells = TraderStrip.Layout(shown.Count, StripWidth(), TwoDigits());
        var chips = shown
            .Select((t, i) => new TraderChip(t.TraderId, t.Count.ToString(UiLanguage.Culture), t.Quests,
                TraderFocus.Tip(data.TraderName(t.TraderId) is { Length: > 0 } name ? name : t.TraderId, t.Count, t.TraderId == _heldTrader),
                t.TraderId == _heldTrader, cells, i == shown.Count - 1))
            .ToList();
        ViewModel.Traders = RowLists.Keep(ViewModel.Traders, chips, TraderChip.Same);
    }

    // The rail's inner width the strip has: the rail's column less its border and the strip's margins (351 DIP).
    private double StripWidth()
    {
        // The rail's column, which a raid widens at once (docs/QUESTVIEW.md §8), while the rail's own width follows a layout later.
        var rail = RailColumn.Width.Value;
        return rail - Rail.BorderThickness.Left - Rail.BorderThickness.Right - TraderPortraits.Margin.Left - TraderPortraits.Margin.Right;
    }

    // How wide a count of two digits is at the figures' full size, measured once in their own face.
    private double TwoDigits()
    {
        if (_twoDigits is null)
        {
            var figure = new TextBlock { Style = (Style)Application.Current.Resources["FigureText"], FontSize = TraderStrip.FullCount, Text = "88" };
            Controls.TextScale.Probe(figure);
            figure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            _twoDigits = figure.DesiredSize.Width;
        }
        return _twoDigits.Value;
    }

    private double? _twoDigits;

    // A click on a portrait holds its trader's focus, or lets go of it on the held one; one trader at a time.
    private void OnTraderClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string trader })
        {
            // A trader's quests light on the map and in Plan's rows: the desk gives Plan its place back.
            LeaveDesk("trader");
            HoldTrader(TraderFocus.Click(_heldTrader, trader), "click");
        }
    }

    // Esc: the cards first, as before; with none open, the stash desk goes back to Plan; then the trader's held focus.
    private void OnEscape()
    {
        var (held, closeCards) = TraderFocus.Escape(_heldTrader, _cards.Cards.Count > 0);
        if (closeCards)
            _cards.CloseAll();
        // A quest's pictures close first (docs/QUESTVIEW.md §16), in a raid too.
        else if (ClosePictures("esc", focus: true))
            return;
        // A step inside the quest pane goes back one; Esc never closes the pane (docs/QUESTVIEW.md §15).
        // At an ending's details it ends its way too: one click brought both (§21).
        else if (_questsChosen && EndingLit is not null && _paneSteps is [.., { Key: CardKey.Ending { Key: var at } }] && at == "end:" + EndingLit)
            ClearAnswer("esc");
        else if (!_deskChosen && StepBack("esc"))
            return;
        else if (_questsChosen && _questAsk is not null)
            ClearAnswer("esc");
        else if (_questsChosen)
            SetQuests(false, "esc");
        else if (_deskChosen)
        {
            // A desk a stash screenshot opened over the quest view goes back to it (docs/QUESTVIEW.md §2, *Leaving*).
            var back = QuestsSwitch.Escape(WindowState.Desk, _deskOverQuests) == WindowState.Quests;
            SetDesk(false, "esc");
            if (back)
                SetQuests(true, "esc", motion: false);
        }
        else if (held != _heldTrader)
            HoldTrader(held, "esc");
    }

    /// <summary>Holds a trader's focus (null lets go): the strip, the maps' counts, the rows and the map follow at once.</summary>
    private void HoldTrader(string? trader, string how)
    {
        if (trader == _heldTrader)
            return;
        var before = _heldTrader;
        _heldTrader = trader;
        Study.Ui(trader is null ? "trader.release" : "trader.hold", ("trader", trader ?? before), ("how", how));
        if (Volatile.Read(ref _snapshot) is not { } s)
            return;
        UpdateTraders(s);
        UpdatePicker(s);
        UpdatePlan(s);
        // The click holds what the pointer lights (its portrait): the breath stops, settling to the static look; a click
        // that lets go under the pointer starts it again (LinkedBreath.Hold).
        Map.Breath.Hold(Linked.Current is { IsSet: true } && HoldsFocus(s, MapFocus()), DateTime.Now);
        Linked.BreathChanged();
        // The map on screen, or a map row's preview, takes the focus as it is now; What's New's and the tour's examples
        // aren't the player's and keep none.
        if (Map.Scene is { } scene && (_previewing is null ? _scenes.Holds(s.Definition?.Key) : !_previewing.StartsWith(WhatsNewPreviewPrefix, StringComparison.Ordinal)))
            scene.Held = HeldOnMap(s);
        Map.Redraw();
    }

    // "--trader-focus <name>": the focus held once the data names the trader.
    private void HoldTraderOnStart(SessionSnapshot s)
    {
        if (TraderFocusOnStart is not { } text || s.Data is not { } data)
            return;
        TraderFocusOnStart = null;
        if (TraderNamed(data, text) is not { } trader)
        {
            AppLog.Warn($"--trader-focus {text}: no trader by that name");
            return;
        }
        _heldTrader = trader.Id;
        AppLog.Info($"Trader focus held: {trader.Name}");
    }

    // A trader by their name in the data's language, tarkov.dev's normalized name ("ragman") or their id.
    private static ApiTrader? TraderNamed(GameData data, string name)
    {
        var text = name.Trim();
        var normalized = text.ToLowerInvariant().Replace(' ', '-');
        return data.Traders.Values.FirstOrDefault(t => t.Name.Equals(text, StringComparison.OrdinalIgnoreCase) || t.NormalizedName == normalized || t.Id == text);
    }
}
