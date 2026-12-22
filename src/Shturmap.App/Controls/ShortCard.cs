using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Shturmap.Core.Quests;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>An objective on a quest's short card.</summary>
/// <param name="Text">In a few words.</param>
/// <param name="Instead">What stands in the distance's place without one, as the pane says it.</param>
public sealed record ShortCardLine(string ObjectiveId, ObjectiveKind Kind, string Text, string Distance, string Direction, string Instead, bool Done, bool Tickable);

/// <summary>What a quest's short card shows (docs/QUESTVIEW.md §15).</summary>
/// <param name="Giver">The trader, or Story.</param>
/// <param name="State">The state line of a quest that isn't active, else empty.</param>
/// <param name="FromWiki">"From the wiki · CC BY-NC-SA 4.0" where the game's data doesn't have the quest or its current part, else
/// empty; the first line to go where the card would be too tall.</param>
/// <param name="Lines">Every objective in the card's order, the open ones first; the card picks from them.</param>
/// <param name="Bring">What to bring; in a raid what is still needed.</param>
public sealed record ShortCardView(string QuestId, string Name, ObjectiveKind Kind, string? TraderId, string Giver, bool Marked, int Pictures, string State, string FromWiki,
    IReadOnlyList<ShortCardLine> Lines, IReadOnlyList<CardNeed> Bring);

/// <summary>
/// The small card a quest opens where the pointer rests on it (docs/QUESTVIEW.md §15, <i>Pointing: the short card</i>; owner,
/// 2026-12-22): name, trader, the open objectives in a few words with the pane's tick boxes, what to bring. The pointer can
/// move onto it; a click elsewhere than on a box does nothing, and nothing holds it. It takes no keyboard focus.
/// </summary>
public sealed partial class ShortCard : UserControl, ICard
{
    /// <summary>The most it is tall, whatever the text's size: larger text shows fewer objectives.</summary>
    private const double Tallest = 260;

    private const double Cell = 28;

    private sealed class Row
    {
        public required Grid Root;
        public required KindGlyph Glyph;
        public required TextBlock Text;
        public required TextBlock Far;
        public required TickBox Box;
        public ShortCardLine? Of;
    }

    private readonly StackPanel _lines = new() { Margin = new Thickness(0, 6, 0, 0) };
    private readonly Dictionary<string, Row> _rows = new(StringComparer.Ordinal);
    private readonly TextBlock _more = Muted();
    private readonly TextBlock _state = Muted();
    private readonly TextBlock _facts = Muted();
    private readonly TextBlock _wiki = Muted();
    private readonly TextBlock _name;
    private readonly KindGlyph _kind = new() { Margin = new Thickness(0, 3, 0, 0) };
    private readonly Picture _portrait = new() { Size = 34, VerticalAlignment = VerticalAlignment.Top };
    private readonly WrapRow _bring = new() { HorizontalSpacing = 12, VerticalSpacing = 4 };
    private readonly Border _bringPart;
    private readonly string? _pointed;
    private IReadOnlyList<string> _shown = [];
    private bool _cells, _tight;

    public ShortCard(ShortCardView view, string? pointed)
    {
        _pointed = pointed;
        Key = new CardKey.Quest(view.QuestId, pointed);
        FontFamily = (FontFamily)Application.Current.Resources["UiFont"];
        Foreground = Res("InkBrush");
        IsTabStop = false;
        _name = new TextBlock { Style = (Style)Application.Current.Resources["TitleText"], TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
        _kind.Brush = Res("AmberBrush");
        _state.Margin = new Thickness(0, 6, 0, 0);
        _more.Margin = new Thickness(26, 3, 0, 0);

        var title = new Grid { ColumnSpacing = 7 };
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        title.Children.Add(_kind);
        Grid.SetColumn(_name, 1);
        title.Children.Add(_name);
        var words = new StackPanel();
        words.Children.Add(title);
        words.Children.Add(_facts);
        words.Children.Add(_wiki);
        var head = new Grid { ColumnSpacing = 10 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.Children.Add(_portrait);
        Grid.SetColumn(words, 1);
        head.Children.Add(words);

        _bringPart = new Border { BorderBrush = Res("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 7, 0, 0), Padding = new Thickness(0, 7, 0, 0), Child = _bring };
        // The whole card is its quest for the linked highlight, as the pane is: the quest stays lit while the pointer is on it.
        var body = new StackPanel { Padding = new Thickness(12, 10, 12, 10) };
        Linked.SetAlso(body, view.QuestId);
        body.Children.Add(head);
        body.Children.Add(_state);
        body.Children.Add(_lines);
        body.Children.Add(_more);
        body.Children.Add(_bringPart);
        Content = new Border { Width = 330, Background = Res("CardBrush"), BorderBrush = Res("LineStrongBrush"), BorderThickness = new Thickness(1), Child = body };
        Show(view);
    }

    public CardKey Key { get; }

    public string Title => View.Name;

    public CardMode Mode => CardMode.Hover;

    /// <summary>Nothing holds it.</summary>
    public bool CanHold => false;

    public void SetMode(CardMode mode)
    {
    }

    public ShortCardView View { get; private set; } = null!;

    /// <summary>The card as the session is now, its lines in their places.</summary>
    public void Show(ShortCardView view)
    {
        var before = View;
        View = view;
        _portrait.TraderId = view.TraderId;
        _portrait.Glyph = view.TraderId is null ? "\uE736" : null;
        _kind.Kind = view.Kind;
        _name.Text = view.Name;
        if (before is null || (before.Giver, before.Marked, before.Pictures) != (view.Giver, view.Marked, view.Pictures))
            Facts(view);
        _wiki.Text = _tight ? "" : view.FromWiki;
        _wiki.Visibility = _wiki.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _state.Text = view.State;
        _state.Visibility = view.State.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Lay(ShortCards.Most);
        if (before is null || !Rules.RowLists.Same(before.Bring, view.Bring, CardNeed.Same))
            Bring(view.Bring);
    }

    /// <summary>Until the card is no taller than it may be: without the wiki line, what to bring as cells alone, then fewer objectives; once, as it
    /// opens.</summary>
    public void Fit()
    {
        for (var most = ShortCards.Most; ; most--)
        {
            TextScale.Probe(this);
            Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            if (DesiredSize.Height <= Tallest)
                return;
            if (!_tight && View.FromWiki.Length > 0)
            {
                _tight = true;
                _wiki.Visibility = Visibility.Collapsed;
                most++;
                continue;
            }
            if (!_cells)
            {
                _cells = true;
                Bring(View.Bring);
                most++;
                continue;
            }
            if (most <= 2)
                return;
            _shown = [];
            Lay(most - 1);
        }
    }

    private void Lay(int most)
    {
        (_shown, var more) = ShortCards.Lines(View.Lines.Where(l => !l.Done).Select(l => l.ObjectiveId).ToList(), _shown, _pointed, most);
        var lines = _shown.Select(id => View.Lines.FirstOrDefault(l => l.ObjectiveId == id)).OfType<ShortCardLine>().ToList();
        var rows = lines.Select(RowOf).ToList();
        if (!_lines.Children.SequenceEqual(rows.Select(r => r.Root)))
        {
            _lines.Children.Clear();
            foreach (var row in rows)
                _lines.Children.Add(row.Root);
        }
        _lines.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _more.Text = more > 0 ? ViewTexts.ShortCardMore(count: more) : "";
        _more.Visibility = more > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private Row RowOf(ShortCardLine line)
    {
        if (!_rows.TryGetValue(line.ObjectiveId, out var row))
        {
            var root = new Grid { ColumnSpacing = 8, Margin = new Thickness(-4, 0, -4, 0), Padding = new Thickness(4, 0, 0, 0), MinHeight = 24 };
            foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            row = new Row
            {
                Root = root,
                Glyph = new KindGlyph { Margin = new Thickness(0, 4, 0, 0) },
                Text = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 3) },
                Far = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, MaxWidth = 140, TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 3, 0, 3) },
                Box = new TickBox { ObjectiveId = line.ObjectiveId },
            };
            foreach (var (part, column) in new (FrameworkElement, int)[] { (row.Glyph, 0), (row.Text, 1), (row.Far, 2), (row.Box, 3) })
            {
                Grid.SetColumn(part, column);
                root.Children.Add(part);
            }
            // Pointing at the row marks its objective within the quest, on the map too, as a row of the pane does.
            Linked.SetAlso(root, View.QuestId);
            Linked.SetObjective(root, line.ObjectiveId);
            Linked.SetLitBrush(row.Glyph, Res("AmberBrush"));
            Linked.SetLitBrush(row.Text, Res("InkBrush"));
            _rows[line.ObjectiveId] = row;
        }
        if (row.Of == line)
            return row;
        row.Of = line;
        row.Glyph.Kind = line.Kind;
        row.Glyph.Brush = CardLook.GlyphBrush(line.Done);
        row.Text.Text = line.Text;
        row.Text.Foreground = CardLook.TextBrush(line.Done);
        row.Text.TextDecorations = line.Done ? Windows.UI.Text.TextDecorations.Strikethrough : Windows.UI.Text.TextDecorations.None;
        row.Far.Inlines.Clear();
        if (!line.Done && line.Distance.Length > 0)
        {
            row.Far.Inlines.Add(new Run { Text = line.Distance, FontWeight = FontWeights.SemiBold, Foreground = Res("AmberBrush") });
            if (line.Direction.Length > 0)
                row.Far.Inlines.Add(new Run { Text = " " + line.Direction, FontSize = 11, FontWeight = FontWeights.SemiBold });
        }
        else if (!line.Done && line.Instead.Length > 0)
            row.Far.Inlines.Add(new Run { Text = line.Instead, Foreground = Res("MutedBrush") });
        row.Box.Ticked = line.Done;
        row.Box.Visibility = line.Tickable ? Visibility.Visible : Visibility.Collapsed;
        return row;
    }

#if DEVTOOLS
    /// <summary>Developer scripts: a click on the box of the n-th objective it shows; false without one.</summary>
    internal bool DevTick(int n)
    {
        if (n < 1 || n > _shown.Count || !_rows.TryGetValue(_shown[n - 1], out var row) || row.Box.Visibility != Visibility.Visible)
            return false;
        row.Box.Press();
        return true;
    }

    /// <summary>What it names, for the app log: "[ ] Get the watch 350 m AHEAD; [x] …; and 2 more".</summary>
    internal string DevLines() => string.Join("; ", _shown.Select(id => _rows[id].Of!).Select(l => $"[{(l.Done ? "x" : " ")}] {l.Text} {l.Distance}{l.Instead}".TrimEnd())
        .Append(_more.Text).Where(t => t.Length > 0));
#endif

    // "Prapor · Marked · 5 pictures", Marked in the quest's own colour.
    private void Facts(ShortCardView view)
    {
        _facts.Inlines.Clear();
        void Add(string text, Brush? brush = null)
        {
            if (_facts.Inlines.Count > 0)
                _facts.Inlines.Add(new Run { Text = " · " });
            var run = new Run { Text = text };
            if (brush is not null)
                run.Foreground = brush;
            _facts.Inlines.Add(run);
        }
        Add(view.Giver);
        if (view.Marked)
            Add(ViewTexts.MarkedForRaid, Linked.PickBrush(view.QuestId));
        if (view.Pictures > 0)
            Add(ViewTexts.ShortCardPictures(count: view.Pictures));
    }

    // One or two things by name, more as cells alone: the card stays small, the pane names them all.
    private void Bring(IReadOnlyList<CardNeed> needs)
    {
        const int most = 8;
        _bring.Children.Clear();
        _bringPart.Visibility = needs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var named = !_cells && needs.Count <= 2;
        _bring.HorizontalSpacing = named ? 12 : 6;
        foreach (var need in needs.Take(most))
        {
            var part = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            part.Children.Add(new Picture { ItemId = need.ItemId, PictureId = need.PictureId, Glyph = CardLook.NeedGlyph(need.Kind), Size = Cell, Title = named ? null : need.Text });
            if (named)
                part.Children.Add(new TextBlock { Text = need.Text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 262, VerticalAlignment = VerticalAlignment.Center });
            else if (need.Count > 1)
                part.Children.Add(new TextBlock { Text = "×" + need.Count.ToString(Shturmap.Core.UiLanguage.Culture), FontSize = 12.5, Foreground = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Center });
            _bring.Children.Add(part);
        }
        if (needs.Count > most)
            _bring.Children.Add(new TextBlock { Text = ViewTexts.ShortCardMore(count: needs.Count - most), FontSize = 12.5, Foreground = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Center });
    }

    private static TextBlock Muted() => new() { FontSize = 12.5, Foreground = Res("MutedBrush"), TextWrapping = TextWrapping.Wrap };

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];
}
