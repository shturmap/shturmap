using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>
/// The suggestions under a search field (docs/QUESTVIEW.md §18): as wide as the field and at least 360 DIP, on
/// <c>Panel</c> with a 1 DIP <c>LineStrong</c> frame, at most 60 % of the window's height, scrolling down; ITEMS, MAPS,
/// QUESTS and TRADERS under their heads, then "Search all text for …". Rows 28 DIP high, the linked fill under the
/// pointer or the keyboard's highlight. It stands in the window's own tree over what is under it, so a snapshot draws it;
/// the focus stays in the field, which moves the highlight (<see cref="Move"/>) and chooses.
/// </summary>
public sealed partial class SearchSuggestions : Grid
{
    private const double MinWidthDip = 360, RowHeight = 28;

    private readonly StackPanel _rows = new();
    private readonly ScrollViewer _scroll;
    private readonly List<(QuestSuggestion Suggestion, Grid Row)> _choices = [];
    private int _highlight = -1;

    /// <summary>A row clicked.</summary>
    public event Action<QuestSuggestion>? Chosen;

    /// <summary>The field the list stands under while it is open.</summary>
    public TextBox? Field { get; private set; }

    public bool IsOpen => Visibility == Visibility.Visible;

    /// <summary>The highlighted row's suggestion, or null.</summary>
    public QuestSuggestion? Highlighted => _highlight >= 0 && _highlight < _choices.Count ? _choices[_highlight].Suggestion : null;

    /// <summary>The rows, in their order (developer scripts choose by number).</summary>
    public IReadOnlyList<QuestSuggestion> Choices => _choices.Select(c => c.Suggestion).ToList();

    public SearchSuggestions()
    {
        Background = Res("CardBrush");
        BorderBrush = Res("LineStrongBrush");
        BorderThickness = new Thickness(1);
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        Visibility = Visibility.Collapsed;
        _rows.Padding = new Thickness(0, 4, 0, 4);
        _scroll = new ScrollViewer
        {
            Content = _rows,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Children.Add(_scroll);
        AutomationProperties.SetAutomationControlType(this, AutomationControlType.List);
    }

    /// <summary>Fills and opens the list under <paramref name="field"/>, in <paramref name="host"/>'s coordinates (the
    /// element it stands in, at its top left), no row highlighted.</summary>
    public void Show(TextBox field, FrameworkElement host, IReadOnlyList<QuestSuggestion> list, double windowHeight)
    {
        Field = field;
        _rows.Children.Clear();
        _choices.Clear();
        _highlight = -1;
        QuestSuggestionKind? group = null;
        foreach (var suggestion in list)
        {
            if (suggestion.Kind != group && suggestion.Kind != QuestSuggestionKind.Text)
                _rows.Children.Add(new TextBlock
                {
                    Text = Head(suggestion.Kind),
                    Style = (Style)Application.Current.Resources["EyebrowText"],
                    Margin = new Thickness(10, group is null ? 4 : 10, 10, 2),
                    TextWrapping = TextWrapping.Wrap,
                });
            else if (suggestion.Kind == QuestSuggestionKind.Text && group is not null)
                _rows.Children.Add(new Border { Height = 1, Background = Res("LineBrush"), Margin = new Thickness(0, 6, 0, 2) });
            group = suggestion.Kind;
            var row = Row(suggestion);
            _choices.Add((suggestion, row));
            _rows.Children.Add(row);
        }
        Place(field, host, windowHeight);
        Visibility = Visibility.Visible;
        _scroll.ChangeView(null, 0, null, disableAnimation: true);
    }

    /// <summary>Stands under the field again (the window or the field moved).</summary>
    public void Place(TextBox field, FrameworkElement host, double windowHeight)
    {
        var at = field.TransformToVisual(host).TransformPoint(new Windows.Foundation.Point(0, 0));
        var width = Math.Min(Math.Max(field.ActualWidth, MinWidthDip), Math.Max(0, host.ActualWidth - 8));
        var left = Math.Max(0, Math.Min(at.X, host.ActualWidth - width - 4));
        Width = width;
        MaxHeight = Math.Max(RowHeight * 3, Math.Min(windowHeight * 0.6, host.ActualHeight - at.Y - field.ActualHeight - 8));
        Margin = new Thickness(left, at.Y + field.ActualHeight + 2, 0, 0);
    }

    public void Hide()
    {
        Visibility = Visibility.Collapsed;
        _highlight = -1;
        Field = null;
    }

    /// <summary>Down (+1) or Up (−1): the highlight to the next or previous row, none above the first; the row brought
    /// into view and announced as the list's selection.</summary>
    public void Move(int step)
    {
        if (_choices.Count == 0)
            return;
        Highlight(Math.Clamp(_highlight + step, -1, _choices.Count - 1), announce: true);
    }

    private void Highlight(int index, bool announce)
    {
        if (index == _highlight)
            return;
        if (_highlight >= 0 && _highlight < _choices.Count)
            _choices[_highlight].Row.Background = null;
        _highlight = index;
        if (index < 0)
            return;
        var row = _choices[index].Row;
        row.Background = Res("LinkBrush");
        if (!announce)
            return;
        row.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        if (Field is { } field)
        {
            var peer = FrameworkElementAutomationPeer.FromElement(field) ?? FrameworkElementAutomationPeer.CreatePeerForElement(field);
            peer?.RaiseNotificationEvent(AutomationNotificationKind.ItemAdded, AutomationNotificationProcessing.MostRecent,
                AutomationProperties.GetName(row), "search-suggestion");
        }
    }

    private Grid Row(QuestSuggestion suggestion)
    {
        var row = new Grid { MinHeight = RowHeight, Padding = new Thickness(10, 4, 10, 4), ColumnSpacing = 8, Background = null };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(Icon(suggestion));
        var name = new TextBlock
        {
            Text = suggestion.Name,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Res(suggestion.Kind == QuestSuggestionKind.Text ? "AmberBrush" : "InkBrush"),
        };
        Grid.SetColumn(name, 1);
        row.Children.Add(name);
        if (suggestion.Info.Length > 0)
        {
            var info = new TextBlock
            {
                Text = suggestion.Info,
                Style = (Style)Application.Current.Resources["NoteText"],
                Foreground = Res("MutedBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Right,
                MaxWidth = 160,
            };
            Grid.SetColumn(info, 2);
            row.Children.Add(info);
        }
        AutomationProperties.SetAutomationControlType(row, AutomationControlType.ListItem);
        AutomationProperties.SetName(row, suggestion.Kind == QuestSuggestionKind.Text ? suggestion.Name
            : ViewTexts.SearchSuggestionName(group: Word(suggestion.Kind), name: suggestion.Name, info: suggestion.Info));
        row.PointerEntered += (_, _) => Highlight(_choices.FindIndex(c => ReferenceEquals(c.Row, row)), announce: false);
        row.PointerPressed += (_, e) => e.Handled = true;
        row.Tapped += (_, e) =>
        {
            e.Handled = true;
            Chosen?.Invoke(suggestion);
        };
        return row;
    }

    private static FrameworkElement Icon(QuestSuggestion suggestion) => suggestion.Kind switch
    {
        QuestSuggestionKind.Item => new Picture { ItemId = suggestion.Key, PictureId = suggestion.PictureId, Size = 28, VerticalAlignment = VerticalAlignment.Center },
        QuestSuggestionKind.Quest or QuestSuggestionKind.Trader when suggestion.TraderId is { } trader =>
            new Picture { TraderId = trader, Size = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        QuestSuggestionKind.Quest => new Picture { Glyph = "", Size = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        QuestSuggestionKind.Map => Glyph(""),
        _ => Glyph(""),
    };

    private static FontIcon Glyph(string glyph) =>
        new() { Glyph = glyph, FontSize = 14, Foreground = Res("MutedBrush"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    private static string Head(QuestSuggestionKind kind) => kind switch
    {
        QuestSuggestionKind.Item => ViewTexts.SearchSuggestItems,
        QuestSuggestionKind.Map => ViewTexts.SearchSuggestMaps,
        QuestSuggestionKind.Quest => ViewTexts.SearchSuggestQuests,
        _ => ViewTexts.SearchSuggestTraders,
    };

    private static string Word(QuestSuggestionKind kind) => kind switch
    {
        QuestSuggestionKind.Item => ViewTexts.SearchSuggestItem,
        QuestSuggestionKind.Map => ViewTexts.SearchSuggestMap,
        QuestSuggestionKind.Quest => ViewTexts.SearchSuggestQuest,
        _ => ViewTexts.SearchSuggestTrader,
    };

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];
}
