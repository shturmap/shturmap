#if DEVTOOLS
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
            case "plansearch":
                // Plan's field at the top of its rail, typed into as the player types (§18).
                PickView(Rules.WindowState.Plan, "dev");
                PlanSearch.UpdateLayout();
                PlanSearch.Focus(FocusState.Keyboard);
                PlanSearch.Text = arg;
                break;
            case "suggestion":
                var field = SearchSuggest.Field ?? (_questsChosen ? QuestSearch : PlanSearch);
                switch (arg.ToLowerInvariant())
                {
                    case "down" or "up":
                        if (!SearchSuggest.IsOpen)
                            return $"quests suggestion {arg}: no suggestions open";
                        SearchSuggest.Move(arg.Equals("down", StringComparison.OrdinalIgnoreCase) ? 1 : -1);
                        break;
                    case "enter":
                        SuggestionEnter(field, "dev");
                        break;
                    case "tab":
                        SearchSuggest.Hide();
                        break;
                    case "esc":
                        if (field == PlanSearch)
                            ClearPlanSearch("dev");
                        else
                            ClearQuestSearch();
                        break;
                    default:
                        var kind = Enum.TryParse<QuestSuggestionKind>(arg, ignoreCase: true, out var k) && !int.TryParse(arg, out _) ? k : (QuestSuggestionKind?)null;
                        if (!SearchSuggest.IsOpen || (kind is { } of ? SearchSuggest.Choices.FirstOrDefault(c => c.Kind == of)
                                : SearchSuggest.Choices.ElementAtOrDefault(int.Parse(arg, CultureInfo.InvariantCulture) - 1)) is not { } row)
                            return $"quests suggestion {arg}: no such row";
                        ChooseSuggestion(row, field == PlanSearch, "dev");
                        break;
                }
                break;
            case "token":
                RemoveQuestToken("dev");
                break;
            case "chip":
                var chip = Enum.Parse<QuestChip>(arg, ignoreCase: true);
                SetQuestFilter(_questFilter.WithChip(chip));
                break;
            case "trader":
                if (arg.Length == 0)
                    SetQuestFilter(_questFilter with { Trader = null, Chapter = null });
                else if (TraderNamed(data, arg) is { } trader)
                    SetQuestFilter(_questFilter.WithTrader(trader.Id));
                else
                    return $"quests trader {arg}: no trader by that name";
                break;
            case "story":
                // The Story button clicked (docs/QUESTVIEW.md §3): only the Story group; again, all.
                if (!QuestStoryButton.IsLoaded || QuestStoryButton.Visibility != Visibility.Visible)
                    return "quests story: no Story button (the data holds no story quests)";
                OnQuestStoryClick(QuestStoryButton, new RoutedEventArgs());
                break;
            case "chapter":
                if (quest is null || data.Tasks[quest].Story is not { Chapter: null })
                    return "quests chapter: no such chapter";
                SelectStoryChapter(quest);
                break;
            case "open" or "close":
                // A story chapter opened or closed, as Right and Left on its row do (docs/QUESTVIEW.md §3).
                if (quest is null || data.Tasks[quest].Story is not { Chapter: null })
                    return $"quests {act} {arg}: no such story chapter";
                SetChapterOpen(quest, act == "open", "dev");
                break;
            case "scroll":
                DevScrollTo(QuestListRows.Scroll, arg);
                break;
            case "details":
                if (ScrollOf(_questSlot.Shown) is { } details)
                    DevScrollTo(details, arg);
                break;
            case "tile":
                // A tile in the web clicked (docs/QUESTVIEW.md §5).
                if (quest is null || !QuestWebPane.DevClick(quest))
                    return $"quests tile {arg}: no such tile in the web";
                break;
            case "endings":
                // Something of a story chapter's endings clicked (docs/QUESTVIEW.md §21), by its key: stretch:codes, end:savior,
                // past; after "in:", in the details.
                if (arg.StartsWith("in:", StringComparison.Ordinal))
                {
                    OnEndingsDetailPressed(arg[3..]);
                    break;
                }
                if (EndingsPane.Visibility != Visibility.Visible || !EndingsPane.DevClick(arg))
                    return $"quests endings {arg}: nothing by that key in the middle";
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
            case "map":
                // The map menu's choice, by the map's name as the menu shows it (docs/QUESTVIEW.md §3).
                if (arg.Equals("all", StringComparison.OrdinalIgnoreCase))
                    QuestMapMenu.SelectedIndex = 0;
                else if (QuestMapMenu.Items.OfType<ComboBoxItem>().FirstOrDefault(i => string.Equals(i.Content as string, arg, StringComparison.OrdinalIgnoreCase)) is { } map)
                    QuestMapMenu.SelectedItem = map;
                else
                    return $"quests map {arg}: no such map in the menu";
                break;
            case "filters":
                SetQuestFilter(_questFilter.Cleared());
                break;
            case "ask":
                // A question asked (§6): for a quest, by its id or name, or the chosen one; Kappa's What's left?; the n-th
                // unlock row's What do I still need?.
                var words = arg.Split(' ', 2);
                switch (words[0])
                {
                    case "needs" or "opens":
                        var about = words.Length > 1 ? quest : _questChosen;
                        if (about is null)
                            return $"quests ask {arg}: no such quest";
                        Ask(words[0] == "needs" ? QuestAsk.Needs(about) : QuestAsk.Opens(about), "dev");
                        break;
                    case "kappa":
                        if (_questsList?.KappaGoal is not { } goal)
                            return "quests ask kappa: no Kappa goal in the data";
                        Ask(QuestAsk.Kappa(goal), "dev");
                        break;
                    default:
                        var n = words.Length > 1 ? int.Parse(words[1], CultureInfo.InvariantCulture) : 1;
                        if (_questsList is not { } list || list.Unlocks.Count < n)
                            return $"quests ask {arg}: no unlock row {n}";
                        Ask(QuestAsk.For(list.Unlocks[n - 1]), "dev");
                        break;
                }
                break;
            case "answer":
                // Clear answer clicked: the link takes the focus from the search, as a click does, then its click's code.
                QuestClearAnswer.Focus(FocusState.Pointer);
                OnQuestClearAnswer(QuestClearAnswer, new RoutedEventArgs());
                break;
            case "later":
                ToggleLater();
                break;
            case "done":
                ToggleDone();
                break;
            case "picture":
                if (arg == "close")
                    ClosePictures("dev", focus: true);
                else if (_questDetails is null || !_questDetails.OpenPicture(int.Parse(arg, CultureInfo.InvariantCulture)))
                    return $"quests picture {arg}: no such picture in the details";
                break;
            case "graph":
                if (_questAnswer is not { Graph: { Straight: false } graph })
                    return $"quests graph {arg}: no goal graph";
                if (arg == "first")
                    QuestWebPane.FirstSteps();
                else
                    QuestWebPane.GoTo(graph.Goal);
                break;
        }
        var line = $"quests {act} {arg}".TrimEnd() + ": " + DevQuestsNow();
        AppLog.Info("Developer view: " + line);
        return line;
    }

    // The quest view as it stands: a "quests" step's line and a request's state.
    private string DevQuestsNow() =>
        $"{State}, chosen {_questChosen ?? "none"}, "
            + $"filter [{string.Join(' ', _questFilter.Chips)}] trader {_questFilter.Trader ?? "none"} map {_questFilter.Map ?? "all"} item {_questFilter.Item ?? "none"} search \"{_questFilter.Search}\", "
            + (SearchSuggest.IsOpen ? $"suggestions [{string.Join(" | ", SearchSuggest.Choices.Select(c => $"{c.Kind} {c.Name}"))}] highlight {SearchSuggest.Highlighted?.Name ?? "none"}, " : "")
            + $"focus {(Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(Content.XamlRoot) is FrameworkElement { Name: { Length: > 0 } focused } ? focused : "elsewhere")}, "
            + $"{QuestListRows.Order.Count(k => k.StartsWith("row:", StringComparison.Ordinal))} rows, {DevAnswer()}, web {DevWeb()}";

    /// <summary>One "pictures" step (docs/QUESTVIEW.md §16): what was done, for the developer view's lines and the app log.</summary>
    internal string DevPictures(string act, string arg, string? quest, int? k)
    {
        var board = _pictures is { } open ? PicturesBoard(open.Place) : null;
        switch (act)
        {
            case "open":
                if (quest is null || _snapshot is not { Data: { } data })
                    return $"pictures open {arg}: no such quest";
                var frames = QuestPictureShelf.Board(_session.QuestPictureShelfOf(_session.QuestPictureSets(data, quest), ViewModel.InRaid),
                    data.Tasks[quest].Objectives?.Select(o => o.Id).ToList() ?? []);
                if (frames.Frames.ElementAtOrDefault((k ?? 1) - 1) is not { } frame)
                    return $"pictures open {arg}: the quest has no picture {k ?? 1}";
                // As a thumbnail outside the pane: the pane's own where it shows the quest.
                var from = !ViewModel.InRaid && _questChosen == quest ? "pane" : ViewModel.InRaid ? "raid" : "card";
                AskPictures(quest, frame.Picture, null, from);
                break;
            case "grid" when board is not null:
                board.ShowGrid("dev");
                break;
            case "large" when board is not null:
                board.ShowLarge(int.Parse(arg, CultureInfo.InvariantCulture), "dev");
                break;
            case "next" when board is not null:
                board.Step(1, "dev");
                break;
            case "previous" when board is not null:
                board.Step(-1, "dev");
                break;
            case "close":
                ClosePictures("dev", focus: true);
                break;
            default:
                return $"pictures {act}: no pictures open";
        }
        var shown = _pictures is { } now ? PicturesBoard(now.Place) : null;
        var line = $"pictures {act} {arg}".TrimEnd() + (shown is null ? ": closed" : $": {_pictures!.Quest} over the {_pictures.Place}, "
            + $"{(shown.Large ? $"one large {shown.Current} of {shown.Frames.Frames.Count}" : $"all {shown.Frames.Frames.Count}")}"
            + $"{(shown.Frames.OfflineLine is null ? "" : ", offline")}, Quests' middle {_questMiddle}");
        AppLog.Info("Developer view: " + line);
        return line;
    }

    /// <summary>One "pane" step (docs/QUESTVIEW.md §15): what was done, for the developer view's lines and the app log.</summary>
    internal string DevPane(string act, string arg, string? quest)
    {
        if (_snapshot?.Data is not { } data)
            return "pane: no game data yet";
        switch (act)
        {
            case "width":
                SetPaneWidth(Rules.PaneWidth.In(double.Parse(arg, NumberStyles.Float, CultureInfo.InvariantCulture), MapPanel.ActualWidth), final: true);
                break;
            case "step":
                var item = quest is null
                    ? data.ItemNames.FirstOrDefault(n => n.Key == arg || n.Value.Equals(arg, StringComparison.OrdinalIgnoreCase)).Key
                      ?? data.ItemNames.FirstOrDefault(n => n.Value.Contains(arg, StringComparison.OrdinalIgnoreCase)).Key
                    : null;
                if (quest is null && item is null)
                    return $"pane step {arg}: no such quest or item";
                Step(quest is not null ? new Controls.CardKey.Quest(quest) : new Controls.CardKey.Item(item!), "dev");
                break;
            case "back":
                StepBack("dev");
                break;
            case "crumb":
                StepBack("dev", int.Parse(arg, CultureInfo.InvariantCulture));
                break;
            case "show":
                if (quest is null)
                    return $"pane show {arg}: no such quest";
                ShowInPane(quest, "dev");
                break;
            case "close":
                ClosePane("dev");
                break;
            case "open":
                OpenPane("dev");
                break;
            case "strip":
                (_questsChosen ? QuestPaneStrip : PlanPaneStrip).Over(arg == "over");
                break;
            case "done":
                _questDetails?.ToggleDone();
                break;
            case "start":
                _questDetails?.ToggleStart();
                break;
            case "items":
                var lists = (_questDetails?.ItemChoices() ?? []).ToList();
                var nth = arg.Length == 0 ? 1 : int.Parse(arg, CultureInfo.InvariantCulture);
                if (nth > lists.Count)
                    return $"pane items {arg}: the details have {lists.Count} Show the items links";
                lists[nth - 1].Toggle();
                break;
        }
        var line = $"pane {act} {arg}".TrimEnd() + ": " + DevPaneNow();
        AppLog.Info("Developer view: " + line);
        return line;
    }

    // The quest pane as it stands: a "pane" step's line and a request's state.
    private string DevPaneNow()
    {
        var plan = PlanPaneShown ? PlanQuestPane.ActualWidth.ToString("0", CultureInfo.InvariantCulture) : "hidden";
        return $"{State}, {(PaneOpen ? "" : "closed, ")}shown {PaneQuest ?? "none"}, steps [{string.Join(' ', _paneSteps.Select(p => p.Key))}], "
            + $"width {Rules.PaneWidth.Format(_paneWidth)} kept, Plan's {plan}, Quests' middle {_questMiddle}";
    }

    // The answer shown: its question and quest, its groups as id:rows, its count, and whether it has a graph.
    private string DevAnswer()
    {
        if (_questAnswer is not { } answer)
            return "no answer";
        var groups = string.Join(' ', answer.Groups.Select(g => $"{g.Id.Replace("answer:", "", StringComparison.Ordinal)}:{g.Rows.Count}"));
        return $"answer {answer.Ask.Question} {answer.Ask.QuestId} [{groups}] \"{answer.Count}\" later {answer.Later}{(answer.LaterShown ? " shown" : "")} "
            + (answer.Graph.Straight ? "straight" : $"graph {answer.Graph.Tiles.Count} tiles, chain {answer.Graph.Chain}, done {answer.Graph.DoneHidden} hidden of {answer.Graph.DoneCount}");
    }

    // The web's columns as laid out: "-1:2 0:1 1:2+3" (depth: tiles shown, + those a summary stands for), its size and
    // where it is scrolled; or the goal graph's tiles a row, its size and where it is scrolled.
    private string DevWeb()
    {
        if (EndingsPane is { Visibility: Visibility.Visible, Layout: { } ways })
        {
            var at = EndingsPane.Scroll;
            return string.Create(CultureInfo.InvariantCulture,
                $"endings [{string.Join(' ', ways.Boxes.Select(b => b.Box.Key + (b.Box.Now ? "!" : "")))}]{(ways.Narrow ? " narrow" : "")} {ways.Width:0}x{ways.Height:0} in {at.ViewportWidth:0}x{at.ViewportHeight:0} at {at.VerticalOffset:0}");
        }
        if (QuestWebPane.GoalLayout is { } goal)
        {
            var at = QuestWebPane.Scroll;
            return string.Create(CultureInfo.InvariantCulture,
                $"goal graph {goal.Tiles.Count} tiles in {goal.Heads.Count} steps, {goal.PerRow} a row, tiles {goal.TileWidth:0}x{goal.TileHeight:0}, {goal.Width:0}x{goal.Height:0} in {at.ViewportWidth:0}x{at.ViewportHeight:0} at {at.HorizontalOffset:0},{at.VerticalOffset:0}");
        }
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
        var scroll = EndingsPane.Visibility == Visibility.Visible ? EndingsPane.Scroll : QuestWebPane.Scroll;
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
