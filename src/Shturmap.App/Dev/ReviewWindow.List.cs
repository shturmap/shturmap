#if DEVTOOLS
using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Shturmap.App.Dev.Review;
using Windows.System;
using FontStretch = Windows.UI.Text.FontStretch;

namespace Shturmap.App.Dev;

/// <summary>
/// The list of checked quests (owner, 2026-11-20, option A of a panel of three: a table tab; docs/DESIGN.md §8, *The review
/// window*): one row per quest of the runs, every one of them, with its status, trader, level, counts, the kinds of its
/// open facts, when it was last answered and the wiki page's date; sorted by one column, filtered by status, trader and
/// kind, searched by typing. Enter opens the quest's card (its answers can be given again; the newest stands), Esc goes
/// back to the card. Only as many rows are drawn as fit; the selection scrolls them. Reads the answers, writes nothing.
/// </summary>
internal sealed partial class ReviewWindow
{
    private bool _listShown;
    private Grid? _list;
    private readonly ComboBox _listStatus = new() { MinWidth = 150 };
    private readonly ComboBox _listTraders = new() { MinWidth = 130 };
    private readonly ComboBox _listKinds = new() { MinWidth = 150 };
    private readonly ComboBox _listReasons = new() { MinWidth = 180, MaxWidth = 240 };
    private readonly TextBlock _listSearch = new() { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _listSummary = new() { FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _listRange = new() { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly Grid _listHead = new() { Padding = new Thickness(8, 0, 8, 0) };
    private readonly StackPanel _listRows = new();
    private readonly Border _listRowsHost = new() { VerticalAlignment = VerticalAlignment.Stretch };
    private IReadOnlyList<ReviewListRow> _allRows = [];
    private IReadOnlyList<ReviewListRow> _rows = [];
    private ListColumn _sortBy = ListColumn.Trader;
    private bool _sortDown;
    private string _search = "";
    private string? _listQuest;
    private int _listTop;
    private bool _listSyncing;

    private const double ListRowHeight = 26;

    // The columns as wide as they stand, and the order they leave in when the window is narrow: the wiki page's date
    // first, then last answered, the agreeing count, the answered count and the kinds. The quest's name takes the rest.
    private static readonly (ListColumn Column, string Head, double Width)[] Columns =
    [
        (ListColumn.Status, "STATUS", 168), (ListColumn.Trader, "TRADER", 96), (ListColumn.Quest, "QUEST", 0), (ListColumn.Level, "LVL", 38),
        (ListColumn.Open, "OPEN", 46), (ListColumn.Answered, "ANSWERED", 72), (ListColumn.Agree, "AGREE", 52), (ListColumn.Kinds, "KINDS PRESENT", 250),
        (ListColumn.LastAnswered, "LAST ANSWERED", 104), (ListColumn.Page, "WIKI PAGE", 88),
        (ListColumn.Rule, "RULE", 120), (ListColumn.Result, "RESULT", 230), (ListColumn.ChangedInRun, "CHANGED IN RUN", 116),
    ];

    private static readonly ListColumn[] DropOrder = [ListColumn.Page, ListColumn.LastAnswered, ListColumn.Agree, ListColumn.Answered, ListColumn.Kinds,
        ListColumn.Result, ListColumn.Rule, ListColumn.ChangedInRun];

    private const double QuestMinWidth = 190;

    /// <summary>The columns that fit the window's width, in their order.</summary>
    private List<(ListColumn Column, string Head, double Width)> Shown()
    {
        var room = _root.ActualWidth - 28 - 16 - 2;
        var shown = Columns.ToList();
        foreach (var drop in DropOrder)
        {
            if (shown.Sum(c => c.Width) + QuestMinWidth <= room)
                break;
            shown.RemoveAll(c => c.Column == drop);
        }
        return shown;
    }

    /// <summary>The list or the card (L, the tabs, a script's <c>review list</c>).</summary>
    public void ShowList(bool on)
    {
        if (_session is not { } s)
            return;
        _listShown = on;
        _fixing = false;
        if (on)
        {
            ClearSelection();
            _listQuest ??= s.Current?.Id;
            ReadRows();
            Say(ReviewList.Summary(_allRows) + ".");
        }
        Render();
    }

    /// <summary>A script's <c>review list</c>: the list from the card, as L; the card from the list, as the CARD tab.</summary>
    public string ToggleList()
    {
        ShowList(!_listShown);
        return _listShown ? _said.Text : "Back to the card.";
    }

    private void ReadRows()
    {
        if (_session is not { } s)
            return;
        _allRows = ReviewList.Rows(s, id => _questFacts(id)?.Level is > 0 and var l ? l : null);
        if (_listSyncing)
            return;
        _listSyncing = true;
        var statuses = Enum.GetValues<QuestStatus>().Where(st => _allRows.Any(r => r.Status == st)).ToList();
        Fill(_listStatus, "Status: any", statuses.Select(ReviewList.Words));
        Fill(_listTraders, "Trader: all", _allRows.Select(r => r.Trader).Where(t => t.Length > 0).Distinct()
            .OrderBy(ReviewSession.TraderOrder).ThenBy(t => t, StringComparer.Ordinal));
        Fill(_listKinds, "Kind: any", Enum.GetValues<FactProblem>().Where(k => _allRows.Any(r => r.Kinds.Contains(k))).Select(ReviewFocus.Words));
        Fill(_listReasons, "Open by reason: any", Enum.GetValues<ReviewOpenReason>().Select(ReviewList.Words));
        _listSyncing = false;
        Refilter();
    }

    // A filter's list with its "any" first, keeping what was chosen where it is still there.
    private static void Fill(ComboBox box, string any, IEnumerable<string> values)
    {
        var chosen = box.SelectedIndex > 0 ? box.SelectedItem as string : null;
        var items = new[] { any }.Concat(values).ToList();
        box.ItemsSource = items;
        box.SelectedIndex = chosen is not null && items.IndexOf(chosen) is var i and > 0 ? i : 0;
    }

    private void Refilter()
    {
        QuestStatus? status = _listStatus.SelectedIndex > 0 && _listStatus.SelectedItem is string st
            ? Enum.GetValues<QuestStatus>().First(v => ReviewList.Words(v) == st) : null;
        var trader = _listTraders.SelectedIndex > 0 ? _listTraders.SelectedItem as string : null;
        FactProblem? kind = _listKinds.SelectedIndex > 0 && _listKinds.SelectedItem is string k
            ? Enum.GetValues<FactProblem>().First(v => ReviewFocus.Words(v) == k) : null;
        ReviewOpenReason? reason = _listReasons.SelectedIndex > 0 && _listReasons.SelectedItem is string why
            ? Enum.GetValues<ReviewOpenReason>().First(v => ReviewList.Words(v) == why) : null;
        _rows = ReviewList.Sort(ReviewList.Filter(_allRows, status, trader, kind, _search, reason), _sortBy, _sortDown);
        if (_rows.All(r => r.QuestId != _listQuest))
            _listQuest = _rows.FirstOrDefault()?.QuestId;
    }

    private int ListAt => _rows.ToList().FindIndex(r => r.QuestId == _listQuest);

    // ---- keys ----

    // The list's keys: ↑ ↓ (Page Up/Down, Home, End) move, Enter opens the card, ← → the sort column, Shift reverses it,
    // Backspace takes a typed letter back, Esc clears the search, else goes back to the card. Letters go to the search
    // (ListChar). Tab reaches the filters, as on the card.
    private bool ListKey(VirtualKey key, bool shift)
    {
        switch (key)
        {
            case VirtualKey.Down or VirtualKey.Up or VirtualKey.PageDown or VirtualKey.PageUp or VirtualKey.Home or VirtualKey.End:
                ListMove(key switch
                {
                    VirtualKey.Down => 1, VirtualKey.Up => -1, VirtualKey.PageDown => Fits(), VirtualKey.PageUp => -Fits(),
                    VirtualKey.Home => -_rows.Count, _ => _rows.Count,
                });
                return true;
            case VirtualKey.Left or VirtualKey.Right:
                ListToken(shift ? "shift-" + (key == VirtualKey.Left ? "left" : "right") : key == VirtualKey.Left ? "left" : "right");
                return true;
            case VirtualKey.Enter:
                ListToken("enter");
                return true;
            case VirtualKey.Escape:
                ListToken("esc");
                return true;
            case VirtualKey.Back:
                ListToken("backspace");
                return true;
        }
        return false;
    }

    /// <summary>A key of the list, from the keyboard or a script's <c>review list key &lt;key&gt;</c>: down, up, pagedown,
    /// pageup, enter, esc, left, right, shift-left, shift-right, backspace. What it did, said at the foot.</summary>
    public string ListToken(string token)
    {
        if (!_listShown)
            return "The list isn't shown.";
        var shown = Shown().Select(c => c.Column).ToList();
        var said = "";
        switch (token)
        {
            case "down" or "up" or "pagedown" or "pageup":
                ListMove(token switch { "down" => 1, "up" => -1, "pagedown" => Fits(), _ => -Fits() });
                return _listQuest is { } id ? _rows.First(r => r.QuestId == id).Name : "";
            case "left" or "right":
                var at = Math.Max(0, shown.IndexOf(_sortBy));
                said = SortBy(shown[(at + (token == "right" ? 1 : shown.Count - 1)) % shown.Count], false);
                break;
            case "shift-left" or "shift-right":
                said = SortBy(_sortBy, !_sortDown);
                break;
            case "backspace":
                if (_search.Length > 0)
                    _search = _search[..^1];
                Refilter();
                said = _search.Length > 0 ? $"Search: {_search}" : "Search cleared.";
                break;
            case "esc" when _search.Length > 0:
                _search = "";
                Refilter();
                said = "Search cleared.";
                break;
            case "esc":
                ShowList(false);
                return "Back to the card.";
            case "enter":
                return OpenRow();
            default:
                return $"No key {token}.";
        }
        Say(said);
        RenderList();
        return said;
    }

    // A letter or digit typed: the search grows and the first row it keeps is selected.
    private bool ListChar(char c)
    {
        if (char.IsControl(c))
            return false;
        Type(c.ToString());
        return true;
    }

    /// <summary>Words typed into the search (the keyboard's letters, or a script's <c>review list type &lt;text&gt;</c>).</summary>
    public string Type(string text)
    {
        if (!_listShown)
            return "The list isn't shown.";
        _search += text;
        _listQuest = null;
        Refilter();
        _listTop = 0;
        var said = $"Search: {_search} · {Quests(_rows.Count)}";
        Say(said);
        RenderList();
        return said;
    }

    /// <summary>A filter chosen as its list chooses it (a script's <c>review list filter status|trader|kind &lt;words&gt;</c>;
    /// "any" for all): the words of an entry, case ignored.</summary>
    public string ListFilter(string which, string words)
    {
        if (!_listShown)
            return "The list isn't shown.";
        var box = which switch { "status" => _listStatus, "trader" => _listTraders, "reason" => _listReasons, _ => _listKinds };
        var items = (box.ItemsSource as IList<string>) ?? [];
        var at = words.Equals("any", StringComparison.OrdinalIgnoreCase) ? 0
            : items.ToList().FindIndex(i => i.Equals(words, StringComparison.OrdinalIgnoreCase));
        if (at < 0)
            return $"No {which} {words}: {string.Join(", ", items.Skip(1))}.";
        box.SelectedIndex = at;
        return $"{items[at]} · {Quests(_rows.Count)}";
    }

    /// <summary>The list sorted by a column (a script's <c>review list sort &lt;column&gt;</c>; the same column again
    /// reverses it).</summary>
    public string ListSort(string column)
    {
        if (!_listShown || !Enum.TryParse<ListColumn>(column, true, out var c))
            return "No such column.";
        var said = SortBy(c, c == _sortBy && !_sortDown);
        Say(said);
        RenderList();
        return said;
    }

    private string SortBy(ListColumn column, bool down)
    {
        (_sortBy, _sortDown) = (column, down);
        Refilter();
        return $"Sorted by {(column == ListColumn.Level ? "level" : Columns.First(c => c.Column == column).Head.ToLowerInvariant())}{(down ? ", descending" : "")}.";
    }

    private static string Quests(int n) => n == 1 ? "1 quest" : $"{n} quests";

    private void ListMove(int by)
    {
        if (_rows.Count == 0)
            return;
        var at = Math.Clamp(Math.Max(0, ListAt) + by, 0, _rows.Count - 1);
        _listQuest = _rows[at].QuestId;
        RenderList();
    }

    private string OpenRow()
    {
        if (_session is not { } s || ListAt is var at && at < 0)
            return "No quest to open.";
        var row = _rows[at];
        if (!row.HasCard)
        {
            var said = row.Status == QuestStatus.StoryChapter
                ? $"{row.Name}: a story chapter tarkov.dev holds back; nothing to answer."
                : $"{row.Name}: every fact agrees or was settled by rule; no card to open.";
            Say(said);
            return said;
        }
        var filtered = s.TraderFilter is not null || s.KindFilter is not null;
        if (!s.OpenQuest(row.QuestId))
        {
            Say(s.Said);
            return s.Said;
        }
        if (filtered && s.TraderFilter is null && s.KindFilter is null)
        {
            _syncing = true;
            _traders.SelectedIndex = 0;
            _kinds.SelectedIndex = 0;
            _syncing = false;
        }
        _showDone = false;
        _listShown = false;
        Render();
        return s.Said;
    }

    // ---- drawing ----

    private int Fits() => Math.Max(1, (int)Math.Floor(Math.Max(0, _listRowsHost.ActualHeight) / ListRowHeight));

    private Grid ListPanel()
    {
        if (_list is not null)
            return _list;
        _list = new Grid { Background = B("RaisedBrush"), BorderBrush = B("LineStrongBrush"), BorderThickness = new Thickness(1), Padding = new Thickness(8, 10, 8, 8), RowSpacing = 6 };
        foreach (var h in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
            _list.RowDefinitions.Add(new RowDefinition { Height = h });

        var filters = new StackPanel { Spacing = 6 };
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Padding = new Thickness(8, 0, 8, 0) };
        controls.Children.Add(Eyebrow("CHECKED QUESTS", B("InkBrush")));
        controls.Children.Add(new Border
        {
            BorderBrush = B("LineStrongBrush"), BorderThickness = new Thickness(1), Background = B("CardBrush"), Padding = new Thickness(8, 3, 8, 4), MinWidth = 200,
            Child = _listSearch,
        });
        foreach (var box in new[] { _listStatus, _listTraders, _listKinds })
        {
            box.SelectionChanged += (_, _) =>
            {
                if (_listSyncing)
                    return;
                Refilter();
                _listTop = 0;
                RenderList();
            };
            controls.Children.Add(box);
        }
        ToolTipService.SetToolTip(_listStatus, "Only quests of this status (Tab reaches it; Esc goes back to the list)");
        filters.Children.Add(controls);
        var reasons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Padding = new Thickness(8, 0, 8, 0) };
        reasons.Children.Add(Eyebrow("OPEN BY REASON", B("MutedBrush")));
        _listReasons.SelectionChanged += (_, _) =>
        {
            if (_listSyncing)
                return;
            Refilter();
            _listTop = 0;
            RenderList();
        };
        reasons.Children.Add(_listReasons);
        filters.Children.Add(reasons);
        _list.Children.Add(filters);

        _listSummary.Foreground = B("AmberBrush");
        _listSummary.FontWeight = FontWeights.SemiBold;
        _listSummary.FontStretch = FontStretch.SemiCondensed;
        _listSummary.FontSize = 14;
        _listSummary.Margin = new Thickness(8, 0, 8, 0);
        Grid.SetRow(_listSummary, 1);
        _list.Children.Add(_listSummary);

        _listHead.BorderBrush = B("LineStrongBrush");
        _listHead.BorderThickness = new Thickness(0, 0, 0, 1);
        Grid.SetRow(_listHead, 2);
        _list.Children.Add(_listHead);

        _listRowsHost.Child = _listRows;
        _listRowsHost.SizeChanged += (_, e) =>
        {
            if (Math.Abs(e.NewSize.Height - e.PreviousSize.Height) < 1 || !_listShown)
                return;
            _listTop = 0; // as many rows from the top as fit, the selected one among them
            RenderList();
        };
        _listRowsHost.PointerWheelChanged += (_, e) =>
        {
            var delta = e.GetCurrentPoint(_listRowsHost).Properties.MouseWheelDelta;
            _listTop = Math.Clamp(_listTop + (delta > 0 ? -3 : 3), 0, Math.Max(0, _rows.Count - Fits()));
            RenderList(keepTop: true);
            e.Handled = true;
        };
        Grid.SetRow(_listRowsHost, 3);
        _list.Children.Add(_listRowsHost);

        _listRange.Foreground = B("MutedBrush");
        _listRange.Margin = new Thickness(8, 0, 8, 0);
        Grid.SetRow(_listRange, 4);
        _list.Children.Add(_listRange);
        return _list;
    }

    private void RenderList(bool keepTop = false)
    {
        if (_session is null)
            return;
        Show(ListPanel());
        FootKeys();
        _counter.Text = $"{_rows.Count} of {_allRows.Count} quests";
        _listSearch.Text = _search.Length > 0 ? _search + "▏" : "Type to search";
        _listSearch.Foreground = B(_search.Length > 0 ? "InkBrush" : "MutedBrush");
        _listSummary.Text = ReviewList.Summary(_rows);

        var columns = Shown();
        Columned(_listHead, columns);
        _listHead.Children.Clear();
        for (var i = 0; i < columns.Count; i++)
        {
            var (column, head, _) = columns[i];
            var sorted = column == _sortBy;
            var button = new Button
            {
                Content = Eyebrow(head + (sorted ? (_sortDown ? " ▼" : " ▲") : ""), B(sorted ? "AmberBrush" : "MutedBrush")),
                Background = Transparent(), BorderThickness = new Thickness(0), Padding = new Thickness(0, 4, 0, 5), IsTabStop = false,
                HorizontalAlignment = Right(column) ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            };
            button.Click += (_, _) =>
            {
                ListSort(column.ToString());
                _host.Focus(FocusState.Programmatic);
            };
            Grid.SetColumn(button, i);
            _listHead.Children.Add(button);
        }

        // Only the rows that fit, the selected one among them.
        var fits = Fits();
        var at = ListAt;
        if (!keepTop && at >= 0)
        {
            if (at < _listTop)
                _listTop = at;
            else if (at >= _listTop + fits)
                _listTop = at - fits + 1;
        }
        _listTop = Math.Clamp(_listTop, 0, Math.Max(0, _rows.Count - fits));
        _listRows.Children.Clear();
        if (_rows.Count == 0)
            _listRows.Children.Add(Note(_allRows.Count == 0 ? "No quest in the runs." : "No quest for these filters and this search.", margin: new Thickness(8, 8, 8, 0)));
        for (var i = _listTop; i < Math.Min(_rows.Count, _listTop + fits); i++)
            _listRows.Children.Add(ListRow(_rows[i], columns, i == at));
        _listRange.Text = _rows.Count == 0 ? "" : $"rows {_listTop + 1}–{Math.Min(_rows.Count, _listTop + fits)} of {_rows.Count}";
    }

    private static bool Right(ListColumn c) => c is ListColumn.Level or ListColumn.Open or ListColumn.Answered or ListColumn.Agree or ListColumn.ChangedInRun;

    private static void Columned(Grid grid, List<(ListColumn Column, string Head, double Width)> columns)
    {
        grid.ColumnDefinitions.Clear();
        grid.ColumnSpacing = 8;
        foreach (var (_, _, width) in columns)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });
    }

    private Grid ListRow(ReviewListRow row, List<(ListColumn Column, string Head, double Width)> columns, bool selected)
    {
        var grid = new Grid
        {
            Height = ListRowHeight, Padding = new Thickness(8, 0, 8, 0), BorderBrush = B("LineBrush"), BorderThickness = new Thickness(0, 0, 0, 1),
            Background = selected ? B("LinkBrush") : Transparent(),
        };
        Columned(grid, columns);
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i].Column;
            var cell = Cell(row, column);
            if (column is ListColumn.Rule or ListColumn.Result)
                ToolTipService.SetToolTip(cell, column == ListColumn.Rule ? row.Rule : row.Result);
            if (column == ListColumn.Open && row.Reasons.Count > 0)
                ToolTipService.SetToolTip(cell, string.Join(" · ", row.Reasons.Select(r => $"{ReviewList.Words(r.Key)}: {r.Value}")));
            Grid.SetColumn(cell, i);
            grid.Children.Add(cell);
        }
        grid.Tapped += (_, _) =>
        {
            _listQuest = row.QuestId;
            RenderList(keepTop: true);
            _host.Focus(FocusState.Programmatic);
        };
        grid.DoubleTapped += (_, _) =>
        {
            _listQuest = row.QuestId;
            OpenRow();
            _host.Focus(FocusState.Programmatic);
        };
        return grid;
    }

    private FrameworkElement Cell(ReviewListRow row, ListColumn column)
    {
        TextBlock Text(string text, string brush = "InkBrush", bool right = false) => new()
        {
            Text = text, FontSize = 12.5, Foreground = B(brush), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left, FontStretch = right ? FontStretch.SemiCondensed : FontStretch.Normal,
        };
        static string Date(DateTimeOffset? d) => d is { } v ? v.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "—";
        switch (column)
        {
            case ListColumn.Status:
                var status = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
                status.Children.Add(Dot(row.Status));
                status.Children.Add(Text(ReviewList.Words(row.Status), row.Status is QuestStatus.AllAgree or QuestStatus.StoryChapter ? "MutedBrush" : "InkBrush"));
                return status;
            case ListColumn.Trader:
                return Text(row.Trader.Length > 0 ? row.Trader : "—", "MutedBrush");
            case ListColumn.Quest:
                return Text(row.Name);
            case ListColumn.Level:
                return Text(row.Level?.ToString(CultureInfo.InvariantCulture) ?? "—", "InkBrush", true);
            case ListColumn.Open:
                return Text(row.Open.ToString(CultureInfo.InvariantCulture), row.Open > 0 ? "AmberBrush" : "MutedBrush", true);
            case ListColumn.Answered:
                return Text(row.Answered.ToString(CultureInfo.InvariantCulture), row.Answered > 0 ? "InkBrush" : "MutedBrush", true);
            case ListColumn.Agree:
                return Text(row.Agree.ToString(CultureInfo.InvariantCulture), "MutedBrush", true);
            case ListColumn.Kinds:
                var kinds = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
                if (row.Kinds.Count == 0)
                    kinds.Children.Add(Text("—", "MutedBrush"));
                foreach (var k in row.Kinds)
                    kinds.Children.Add(Badge(k, compact: true));
                return new Border { Child = kinds, VerticalAlignment = VerticalAlignment.Center };
            case ListColumn.LastAnswered:
                return Text(Date(row.LastAnswered), "MutedBrush");
            case ListColumn.Rule:
                return Text(row.Rule.Length > 0 ? row.Rule : "—");
            case ListColumn.Result:
                return Text(row.Result.Length > 0 ? row.Result : "—");
            case ListColumn.ChangedInRun:
                return Text(row.ChangedInRun?.ToString(CultureInfo.InvariantCulture) ?? "—", "MutedBrush", true);
            default:
                return Text(Date(row.Page), "MutedBrush");
        }
    }

    // A status's mark, by shape as well as colour: filled Amber open, a ring changed, filled Green answered, filled Ink a
    // new quest, filled grey all agree, an outline missing on the wiki or a story chapter.
    private static Border Dot(QuestStatus s)
    {
        var (fill, edge, thick) = s switch
        {
            QuestStatus.Open => ("AmberBrush", "AmberBrush", 1.0),
            QuestStatus.Changed => (null, "AmberBrush", 2.0),
            QuestStatus.Answered => ("GreenBrush", "GreenBrush", 1.0),
            QuestStatus.NewQuest => ("InkBrush", "InkBrush", 1.0),
            QuestStatus.AllAgree => ("LineStrongBrush", "LineStrongBrush", 1.0),
            _ => ((string?)null, "MutedBrush", 1.0),
        };
        return new Border
        {
            Width = 9, Height = 9, VerticalAlignment = VerticalAlignment.Center, BorderBrush = B(edge), BorderThickness = new Thickness(thick),
            Background = fill is null ? Transparent() : B(fill),
        };
    }
}
#endif
