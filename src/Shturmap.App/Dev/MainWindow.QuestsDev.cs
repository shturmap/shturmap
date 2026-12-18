#if DEVTOOLS
using System.Globalization;
using Microsoft.UI.Xaml;
using Shturmap.Session;

namespace Shturmap.App;

// The developer script's "quests" (docs/QUESTVIEW.md; tools\qa\quest-view.devscript): the quest view driven as the
// player's clicks, keys and typing drive it, through the code they call.
public sealed partial class MainWindow
{
    /// <summary>One "quests" step: what was done, for the developer view's lines and the app log.</summary>
    internal string DevQuests(string act, string arg, string? quest)
    {
        if (_snapshot?.Data is not { } data)
            return "quests: no game data yet";
        switch (act)
        {
            case "show":
                PickView(Rules.WindowState.Quests, "dev");
                break;
            case "plan":
                PickView(Rules.WindowState.Plan, "dev");
                break;
            case "choose":
                if (quest is null)
                    return $"quests choose {arg}: no such quest";
                ChooseQuest(quest, "dev");
                break;
            case "card":
                if (quest is null)
                    return $"quests card {arg}: no such quest";
                OpenQuestsFor(quest, "dev");
                break;
            case "search":
                // Typed: the field has the focus, then each change is the player's own.
                QuestSearch.Focus(FocusState.Keyboard);
                QuestSearch.Text = arg;
                break;
            case "chip":
                var chip = Enum.Parse<QuestChip>(arg, ignoreCase: true);
                SetQuestFilter(_questFilter.WithChip(chip));
                break;
            case "trader":
                if (arg.Length == 0)
                    SetQuestFilter(_questFilter with { Trader = null });
                else if (TraderNamed(data, arg) is { } trader)
                    SetQuestFilter(_questFilter.WithTrader(trader.Id));
                else
                    return $"quests trader {arg}: no trader by that name";
                break;
            case "scroll":
                DevScrollTo(QuestListRows.Scroll, arg);
                break;
            case "details":
                if (_questDetails is { } details)
                    DevScrollTo(details.Scroll, arg);
                break;
            case "tile":
                // A tile in the web clicked (docs/QUESTVIEW.md §5).
                if (quest is null || !QuestWebPane.DevClick(quest))
                    return $"quests tile {arg}: no such tile in the web";
                break;
            case "focus":
                // A tile in the web given the keyboard's focus, as Tab brings it there, and into view.
                if (quest is null || QuestWebPane.TileOf(quest) is not { } tile)
                    return $"quests focus {arg}: no such tile in the web";
                tile.Focus(FocusState.Keyboard);
                tile.StartBringIntoView(new Microsoft.UI.Xaml.BringIntoViewOptions { AnimationDesired = false });
                break;
            case "web":
                DevScrollWeb(arg);
                break;
            case "esc":
                if (TypingText)
                    QuestSearch.Text = "";
                else
                    OnEscape();
                break;
            case "pointer":
                QuestListRows.DevPointer(arg == "on");
                break;
        }
        var line = $"quests {act} {arg}".TrimEnd() + $": {State}, chosen {_questChosen ?? "none"}, "
            + $"filter [{string.Join(' ', _questFilter.Chips)}] trader {_questFilter.Trader ?? "none"} search \"{_questFilter.Search}\", "
            + $"{QuestListRows.Order.Count(k => k.StartsWith("row:", StringComparison.Ordinal))} rows, web {DevWeb()}";
        AppLog.Info("Developer view: " + line);
        return line;
    }

    // The web's columns as laid out: "-1:2 0:1 1:2+3" (depth: tiles shown, + those a summary stands for), its size and
    // where it is scrolled.
    private string DevWeb()
    {
        if (QuestWebPane.Layout is not { } layout)
            return "none";
        var columns = string.Join(' ', layout.Columns.Select(c => $"{c.Depth}:{c.Tiles.Count}" + (c.More > 0 ? $"+{c.More}" : "")));
        var scroll = QuestWebPane.Scroll;
        return string.Create(CultureInfo.InvariantCulture,
            $"[{columns}] {layout.Width:0}x{layout.Height:0} in {scroll.ViewportWidth:0}x{scroll.ViewportHeight:0} at {scroll.HorizontalOffset:0},{scroll.VerticalOffset:0}");
    }

    // "quests web left|right|top|end|<x> <y>": the web's scroller moved, as the wheel, the keys or a drag move it.
    private void DevScrollWeb(string where)
    {
        var scroll = QuestWebPane.Scroll;
        scroll.UpdateLayout();
        var parts = where.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        (double? X, double? Y) to = where switch
        {
            "left" => (0, null),
            "right" => (scroll.ScrollableWidth, null),
            "top" => (null, 0),
            "end" => (null, scroll.ScrollableHeight),
            _ when parts.Length == 2 => (double.Parse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture), double.Parse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture)),
            _ => (null, null),
        };
        scroll.ChangeView(to.X, to.Y, null, disableAnimation: true);
    }

    private static void DevScrollTo(Microsoft.UI.Xaml.Controls.ScrollViewer scroll, string where)
    {
        scroll.UpdateLayout();
        var offset = where == "top" ? 0 : where == "end" ? scroll.ScrollableHeight
            : double.Parse(where, NumberStyles.Float, CultureInfo.InvariantCulture);
        scroll.ChangeView(null, offset, null, disableAnimation: true);
    }
}
#endif
