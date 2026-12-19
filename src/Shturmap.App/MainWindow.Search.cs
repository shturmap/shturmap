using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Shturmap.Data.TarkovDev;
using Shturmap.Session;

namespace Shturmap.App;

// The search's suggestions (owner, 2026-12-19; docs/QUESTVIEW.md §18): under Quests' field and under Plan's field at the
// top of its rail, the items, maps, quests and traders whose names hold the words typed, then "Search all text". Down
// and Up move the highlight with the focus left in the field, Enter chooses (all text where nothing is highlighted), Esc
// clears the field, Tab or the focus leaving closes the list and keeps the text. Choosing an item makes it the field's
// token, a map sets the map menu, a quest pins it, a trader sets the trader filter; from Plan the choice opens Quests with
// it made there. The typed text always searches all text (§4 and §18's briefs, Bring and places; build ruling).
public sealed partial class MainWindow
{
    private void InstallSearch()
    {
        SearchSuggest.Chosen += suggestion => ChooseSuggestion(suggestion, SearchSuggest.Field == PlanSearch, "click");
        foreach (var field in new[] { QuestSearch, PlanSearch })
        {
            // A combo box with the list as its popup, for a screen reader (§18, *Accessibility*).
            AutomationProperties.SetAutomationControlType(field, AutomationControlType.ComboBox);
            field.LostFocus += (_, _) =>
            {
                if (SearchSuggest.Field == field)
                    SearchSuggest.Hide();
            };
        }
        // Plan's field wears Quests' field's look (§4).
        foreach (var key in new[] { "TextControlBorderBrushFocused", "TextControlBorderThemeThicknessFocused", "TextControlBackgroundFocused",
                     "TextControlBackgroundPointerOver", "TextControlBorderBrushPointerOver" })
            PlanSearch.Resources[key] = QuestSearch.Resources[key];
        PlanSearch.TextChanged += (_, _) =>
        {
            if (!_planComposing)
                Suggest(PlanSearch);
        };
        PlanSearch.TextCompositionStarted += (_, _) => _planComposing = true;
        PlanSearch.TextCompositionEnded += (_, _) =>
        {
            _planComposing = false;
            Suggest(PlanSearch);
        };
        PlanSearch.PreviewKeyDown += OnPlanSearchKeyDown;
        // The list follows its field when the window, the header or the field change size.
        foreach (var moved in new FrameworkElement[] { MainBody, QuestHeader, QuestSearch, PlanSearch })
            moved.SizeChanged += (_, _) => PlaceSuggestions();
        QuestToken.SizeChanged += (_, _) => PlaceQuestToken();
    }

    private bool _planComposing;

    /// <summary>The list under a field for its text; closed for an empty one or in a raid (a raid has no search).</summary>
    private void Suggest(TextBox field)
    {
        if (ViewModel.InRaid || _snapshot is not { Data: { } data } s || field.Text.Trim().Length == 0)
        {
            if (SearchSuggest.Field == field)
                SearchSuggest.Hide();
            return;
        }
        SearchSuggest.Show(field, MainBody, QuestSearchSuggestions.For(data, s.Sources, s.Quests, field.Text), ((FrameworkElement)Content).ActualHeight);
    }

    private void PlaceSuggestions()
    {
        if (SearchSuggest.IsOpen && SearchSuggest.Field is { } field)
            SearchSuggest.Place(field, MainBody, ((FrameworkElement)Content).ActualHeight);
    }

    // Down and Up move the highlight, Enter chooses, Tab closes the list (the focus moving on); true where the key was the
    // list's.
    private bool SuggestionKey(TextBox field, KeyRoutedEventArgs e)
    {
        var open = SearchSuggest.IsOpen && SearchSuggest.Field == field;
        switch (e.Key)
        {
            case Windows.System.VirtualKey.Down or Windows.System.VirtualKey.Up when open:
                SearchSuggest.Move(e.Key == Windows.System.VirtualKey.Down ? 1 : -1);
                return true;
            case Windows.System.VirtualKey.Enter:
                return SuggestionEnter(field, "key");
            case Windows.System.VirtualKey.Tab when open:
                SearchSuggest.Hide();
                return false;
        }
        return false;
    }

    /// <summary>Enter in a field: the highlighted row, or all text where none is.</summary>
    private bool SuggestionEnter(TextBox field, string how)
    {
        var chosen = SearchSuggest.IsOpen && SearchSuggest.Field == field ? SearchSuggest.Highlighted : null;
        if (chosen is null && field.Text.Trim().Length == 0)
            return false;
        ChooseSuggestion(chosen ?? new QuestSuggestion(QuestSuggestionKind.Text, field.Text.Trim(), "", ""), field == PlanSearch, how);
        return true;
    }

    private void OnPlanSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_planComposing)
            return;
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            // Esc clears Plan's field and is the field's, even when empty (§18).
            e.Handled = true;
            ClearPlanSearch("esc");
            return;
        }
        e.Handled = SuggestionKey(PlanSearch, e);
    }

    private void ClearPlanSearch(string how)
    {
        if (PlanSearch.Text.Length > 0)
            Study.Ui("plan.search.clear", ("how", how));
        PlanSearch.Text = "";
        SearchSuggest.Hide();
    }

    /// <summary>
    /// A suggestion chosen (§18, *Choosing*): an item as the field's token, a map as the map menu's, a quest pinned with the
    /// filters that would hide it lifted, a trader as the trader filter, each clearing the text; all text keeps it. From
    /// Plan, Quests opens with the choice made there and the focus in its field; Plan's field empties.
    /// </summary>
    private void ChooseSuggestion(QuestSuggestion suggestion, bool fromPlan, string how)
    {
        if (ViewModel.InRaid || _snapshot is not { Data: { } data } s)
            return;
        SearchSuggest.Hide();
        Study.Ui("search.choose", ("kind", suggestion.Kind.ToString().ToLowerInvariant()), ("how", how), ("from", fromPlan ? "plan" : "quests"));
        AppLog.Info($"Search: {suggestion.Kind} chosen ({how}{(fromPlan ? ", from Plan" : "")})");
        if (fromPlan)
        {
            PlanSearch.Text = "";
            SetQuests(true, "search");
        }
        var filter = _questFilter;
        switch (suggestion.Kind)
        {
            case QuestSuggestionKind.Item:
                filter = filter with { Item = suggestion.Key, Search = "" };
                break;
            case QuestSuggestionKind.Map:
                filter = filter with { Map = suggestion.Key, Search = "" };
                break;
            case QuestSuggestionKind.Trader:
                filter = filter with { Trader = suggestion.Key, Search = "" };
                break;
            case QuestSuggestionKind.Quest:
                if (_questChosen != suggestion.Key)
                    _paneSteps.Clear();
                _questChosen = suggestion.Key;
                filter = filter with { Search = "" };
                // A shown answer stays, the filters under it as they are (§2's build ruling); else as a card's link does.
                if (_questAsk is null)
                    filter = Session.QuestList.Reveal(filter, suggestion.Key, data, s.Sources, s.Quests);
                break;
            default:
                filter = filter with { Search = suggestion.Key };
                break;
        }
        SetQuestFilter(filter);
        if (suggestion.Kind == QuestSuggestionKind.Quest)
        {
            var group = Session.QuestList.GroupOf(data.Tasks[suggestion.Key]);
            QuestListRows.RowOf(suggestion.Key, _questAsk is null ? group : null)?.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        }
        FocusQuestSearch();
    }

    // The focus in Quests' field, the caret at its end, once the view stands.
    private void FocusQuestSearch()
    {
        void Put()
        {
            QuestSearch.Focus(FocusState.Programmatic);
            QuestSearch.SelectionStart = QuestSearch.Text.Length;
        }
        if (!QuestSearch.Focus(FocusState.Programmatic))
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, Put);
        else
            QuestSearch.SelectionStart = QuestSearch.Text.Length;
    }

    // ---- the token ----

    /// <summary>The chosen item as the field's token (§18): its cell, its name and ×, before the typed words; the
    /// placeholder gives way to it.</summary>
    private void ShowQuestToken()
    {
        var item = _questFilter.Item;
        QuestToken.Visibility = item is null ? Visibility.Collapsed : Visibility.Visible;
        if (item is not null && _snapshot?.Data is { } data)
        {
            var name = data.ItemName(item);
            QuestTokenCell.ItemId = item;
            QuestTokenCell.PictureId = ItemSources.PictureOf(_snapshot.Sources, item);
            QuestTokenName.Text = name;
            ToolTipService.SetToolTip(QuestTokenName, name);
            AutomationProperties.SetName(QuestTokenRemove, ViewTexts.SearchTokenRemove(item: name));
            ToolTipService.SetToolTip(QuestTokenRemove, ViewTexts.SearchTokenRemove(item: name));
        }
        QuestSearch.PlaceholderText = item is null ? ViewTexts.QuestsSearchPlaceholder : "";
        QuestClearSearch.Visibility = QuestSearch.Text.Length > 0 || item is not null ? Visibility.Visible : Visibility.Collapsed;
        PlaceQuestToken();
    }

    // The typed words start after the token.
    private void PlaceQuestToken()
    {
        var left = QuestToken.Visibility == Visibility.Visible ? QuestToken.Margin.Left + QuestToken.ActualWidth + 6 : 34;
        if (Math.Abs(QuestSearch.Padding.Left - left) > 0.5)
            QuestSearch.Padding = new Thickness(left, 6, 8, 5);
    }

    private void OnQuestTokenRemove(object sender, RoutedEventArgs e) => RemoveQuestToken("button");

    /// <summary>The token's ×, Backspace at the field's start: the item filter lifted, the text kept, the focus in the
    /// field.</summary>
    private void RemoveQuestToken(string how)
    {
        if (_questFilter.Item is null)
            return;
        Study.Ui("quests.token.clear", ("how", how));
        SetQuestFilter(_questFilter with { Item = null });
        QuestSearch.Focus(FocusState.Programmatic);
    }
}
