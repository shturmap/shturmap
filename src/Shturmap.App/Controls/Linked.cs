using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Shturmap.App.Rules;

namespace Shturmap.App.Controls;

/// <summary>What the pointer is on: quests (and everything about them), an item, or a map marker such as an extract.</summary>
/// <param name="Objective">One objective of the quest pointed at (its line in a list, one of its places on the map):
/// the whole quest stays lit, and this objective is marked within it.</param>
public sealed record Focus(IReadOnlySet<string> Quests, string? Item = null, string? Marker = null, string? Objective = null)
{
    public static Focus Quest(string id) => new(new HashSet<string> { id });

    /// <summary>
    /// Every item the thing pointed at stands for when it stands for several (an "A or B" key row, gear worn together,
    /// a weapon class); empty for one item. <see cref="Item"/> is the one it pictures, whose card opens.
    /// </summary>
    public IReadOnlyList<string> Alternatives { get; init; } = [];

    /// <summary>The items in focus: <see cref="Item"/> and its <see cref="Alternatives"/>, each once.</summary>
    public IEnumerable<string> Items => Item is null ? Alternatives : Alternatives.Prepend(Item).Distinct();

    /// <summary>
    /// A linked set (a trader's quests, a boss's zones, an item), whose places breathe together, rather than one thing,
    /// whose places ring (<see cref="LinkFocus.IsSet"/>; owner, 2026-10-17, "B"). An item is a set unless said otherwise.
    /// </summary>
    public bool IsSet { get; init; } = Item is not null && Objective is null;
}

/// <summary>
/// Linked highlighting (brushing and linking): rows say what they show with attached properties, and pointing at
/// one highlights every other row, card and map marker that shows the same quest, item or marker. Nothing to
/// click; the highlight goes a moment after the pointer leaves (<see cref="LinkGrace"/>). Linked elements may lie
/// inside one another (an objective's line in its quest's block, a need cell in its quest's row): the innermost one
/// around the pointer is the one pointed at, and leaving it returns to the one around it (<see cref="PointerNest{T}"/>).
/// </summary>
public static class Linked
{
    public static readonly DependencyProperty QuestProperty = DependencyProperty.RegisterAttached(
        "Quest", typeof(string), typeof(Linked), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty QuestsProperty = DependencyProperty.RegisterAttached(
        "Quests", typeof(object), typeof(Linked), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty ItemProperty = DependencyProperty.RegisterAttached(
        "Item", typeof(string), typeof(Linked), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty MarkerProperty = DependencyProperty.RegisterAttached(
        "Marker", typeof(string), typeof(Linked), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty AlsoProperty = DependencyProperty.RegisterAttached(
        "Also", typeof(object), typeof(Linked), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty ObjectiveProperty = DependencyProperty.RegisterAttached(
        "Objective", typeof(string), typeof(Linked), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty ItemsProperty = DependencyProperty.RegisterAttached(
        "Items", typeof(object), typeof(Linked), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty AlsoItemProperty = DependencyProperty.RegisterAttached(
        "AlsoItem", typeof(string), typeof(Linked), new PropertyMetadata(null, OnChanged));

    /// <summary>
    /// Every item (an IEnumerable&lt;string&gt;) this element stands for when it stands for several: an "A or B" key
    /// row, gear worn together, a weapon class. It lights up when any of them is pointed at, and pointing at it
    /// lights them all; its card is still that of <see cref="ItemProperty"/>, the one it pictures (the review of
    /// 2026-10-04, E4: such a row was linked to its first item alone).
    /// </summary>
    public static object? GetItems(DependencyObject d) => d.GetValue(ItemsProperty);

    public static void SetItems(DependencyObject d, object? value) => d.SetValue(ItemsProperty, value);

    /// <summary>
    /// An item this element keeps in focus while the pointer is on it, without lighting up itself for it and without
    /// opening its card: the body of the item's own card. Moving from a row onto the card it opened used to let go
    /// of the item, and with it of its locks and loose spots on the map (the review of 2026-10-04, E3).
    /// </summary>
    public static string? GetAlsoItem(DependencyObject d) => (string?)d.GetValue(AlsoItemProperty);

    public static void SetAlsoItem(DependencyObject d, string? value) => d.SetValue(AlsoItemProperty, value);

    // No change handler: it says how a linked element sits, and links nothing by itself.
    public static readonly DependencyProperty InlineProperty = DependencyProperty.RegisterAttached(
        "Inline", typeof(bool), typeof(Linked), new PropertyMetadata(false));

    /// <summary>
    /// The objective (its id) this element shows: its line under its quest in the raid card, its row on the quest's
    /// card, the glance's NEXT. The element lights up when that objective is pointed at, here or at one of its places
    /// on the map, and pointing at it marks the objective within its quest (named beside it with Quest or Also): on
    /// the map only the objective's own places pulse.
    /// </summary>
    public static string? GetObjective(DependencyObject d) => (string?)d.GetValue(ObjectiveProperty);

    public static void SetObjective(DependencyObject d, string? value) => d.SetValue(ObjectiveProperty, value);

    /// <summary>
    /// A small linked thing among others in a row (a need cell, a quest's glyph on a folded Plan card): its card
    /// opens beside the row it lies in (<see cref="RowAround"/>), and it isn't taken for the quest's row.
    /// </summary>
    public static bool GetInline(DependencyObject d) => (bool)d.GetValue(InlineProperty);

    public static void SetInline(DependencyObject d, bool value) => d.SetValue(InlineProperty, value);

    /// <summary>
    /// Quest ids (an IEnumerable&lt;string&gt;, or one id) this element lights up when pointed at, without lighting up
    /// itself for them: rows on a quest's own card, which would otherwise all glow whenever that quest is in focus,
    /// and an objective's line inside its quest's block, which is lit for the quest already.
    /// </summary>
    public static object? GetAlso(DependencyObject d) => d.GetValue(AlsoProperty);

    public static void SetAlso(DependencyObject d, object? value) => d.SetValue(AlsoProperty, value);

    public static string? GetQuest(DependencyObject d) => (string?)d.GetValue(QuestProperty);

    public static void SetQuest(DependencyObject d, string? value) => d.SetValue(QuestProperty, value);

    /// <summary>Quest ids (an IEnumerable&lt;string&gt;), e.g. the quests an item to bring is for.</summary>
    public static object? GetQuests(DependencyObject d) => d.GetValue(QuestsProperty);

    public static void SetQuests(DependencyObject d, object? value) => d.SetValue(QuestsProperty, value);

    public static string? GetItem(DependencyObject d) => (string?)d.GetValue(ItemProperty);

    public static void SetItem(DependencyObject d, string? value) => d.SetValue(ItemProperty, value);

    public static string? GetMarker(DependencyObject d) => (string?)d.GetValue(MarkerProperty);

    public static void SetMarker(DependencyObject d, string? value) => d.SetValue(MarkerProperty, value);

    // Rows are rebuilt with every snapshot: only loaded ones are kept, and the hook marker doesn't keep them alive.
    private static readonly HashSet<FrameworkElement> Live = [];
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, object> Hooked = [];

    // The linked elements the pointer is in; the innermost is the one pointed at (_source).
    private static readonly PointerNest<FrameworkElement> Nest = new(IsWithin);
    private static FrameworkElement? _source;

    // The element whose focus is lit (Current): the one pointed at or, while a lost focus waits (Rules.LinkGrace), the one the
    // pointer left; null for a focus set from outside the rows (the map's places).
    private static FrameworkElement? _shown;

    // The wait of a lost focus before the highlight follows the pointer (Rules.LinkGrace); made at the first.
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _grace;

    // The element the cards were last told about (Hovered), until they are told it was left.
    private static FrameworkElement? _cardSource;

    public static Focus? Current { get; private set; }

    /// <summary>The quests picked for the coming raid: their rows, and the rows serving them, keep a quieter tint than the pointer's.</summary>
    public static IReadOnlySet<string> Picks
    {
        get => _picks;
        set
        {
            if (value.SetEquals(_picks))
                return;
            _picks = value;
            foreach (var element in Live)
                Paint(element);
            PicksChanged?.Invoke();
        }
    }

    private static IReadOnlySet<string> _picks = new HashSet<string>();

    /// <summary>
    /// Which of the picks' colours each pick has (QuestPicks.Slots): its row's tint and its marker take it, as its
    /// markers on the map do, so a row and its places are found by their colour (owner, 2026-10-04).
    /// </summary>
    public static IReadOnlyDictionary<string, int> PickSlots
    {
        get => _pickSlots;
        set
        {
            if (value.Count == _pickSlots.Count && value.All(p => _pickSlots.TryGetValue(p.Key, out var slot) && slot == p.Value))
                return;
            _pickSlots = value;
            foreach (var element in Live)
                Paint(element);
            PicksChanged?.Invoke();
        }
    }

    private static IReadOnlyDictionary<string, int> _pickSlots = new Dictionary<string, int>();

    // The map's own colours for the picks, as brushes: full for markers, glyphs and frames, at 11 % behind rows.
    private static readonly Brush[] PickBrushes = [.. Shturmap.Map.MapRenderer.PickColors.Select(c => (Brush)new SolidColorBrush(Windows.UI.Color.FromArgb(255, c.Red, c.Green, c.Blue)))];
    private static readonly Brush[] PickTints = [.. Shturmap.Map.MapRenderer.PickColors.Select(c => (Brush)new SolidColorBrush(Windows.UI.Color.FromArgb(MarkGround.Share, c.Red, c.Green, c.Blue)))];

    private static int Wrap(int slot) => ((slot % PickBrushes.Length) + PickBrushes.Length) % PickBrushes.Length;

    private static int SlotOf(string? quest) => quest is not null && _pickSlots.TryGetValue(quest, out var slot) ? Wrap(slot) : 0;

    /// <summary>A picked quest's colour.</summary>
    public static Brush PickBrush(string? questId) => PickBrushes[SlotOf(questId)];

    /// <summary>The colour of the n-th of the picks' colours.</summary>
    public static Brush PickBrush(int slot) => PickBrushes[Wrap(slot)];

    public static readonly DependencyProperty ShowsShownProperty = DependencyProperty.RegisterAttached(
        "ShowsShown", typeof(bool), typeof(Linked), new PropertyMetadata(false));

    /// <summary>A quest's row that stands on Raised while its quest is the one shown at the right (<see cref="ShownQuest"/>),
    /// its mark's tint left out meanwhile (docs/QUESTVIEW.md §15; <see cref="ShownMark"/>).</summary>
    public static bool GetShowsShown(DependencyObject d) => (bool)d.GetValue(ShowsShownProperty);

    public static void SetShowsShown(DependencyObject d, bool value) => d.SetValue(ShowsShownProperty, value);

    public static readonly DependencyProperty UntintedProperty = DependencyProperty.RegisterAttached(
        "Untinted", typeof(bool), typeof(Linked), new PropertyMetadata(false));

    /// <summary>A part that says its quest's mark itself (NEXT's row has the colour's square): without the mark's tint.</summary>
    public static bool GetUntinted(DependencyObject d) => (bool)d.GetValue(UntintedProperty);

    public static void SetUntinted(DependencyObject d, bool value) => d.SetValue(UntintedProperty, value);

    /// <summary>The quest the pane at the right shows, for its rows in Plan; null with the pane closed.</summary>
    public static string? ShownQuest
    {
        get => _shownQuest;
        set
        {
            if (value == _shownQuest)
                return;
            _shownQuest = value;
            foreach (var element in Live)
                Paint(element);
            ShownChanged?.Invoke();
        }
    }

    private static string? _shownQuest;

    public static event Action? ShownChanged;

    /// <summary>Raised when the picks change (the markers follow them).</summary>
    public static event Action? PicksChanged;

    /// <summary>A marker was clicked: pick this quest for the coming raid, or unpick it.</summary>
    public static event Action<string, string>? KeepRequested;

    public static void RequestKeep(string questId, string how) => KeepRequested?.Invoke(questId, how);

    /// <summary>Raised when the focus changes, from rows or from <see cref="Set"/> (map markers).</summary>
    public static event Action? FocusChanged;

    /// <summary>
    /// The pointer is on a linked element, as far as cards go. The key is the card it opens: its item if it has one,
    /// else its quest; null for rows that only highlight (several quests, a marker). An element that opens no card
    /// and lies inside one that does (an objective's line in its quest's block) isn't announced: for the cards the
    /// pointer is still on the one around it.
    /// </summary>
    public static event Action<FrameworkElement, CardKey?>? Hovered;

    /// <summary>The pointer left a linked element.</summary>
    public static event Action<FrameworkElement>? Left;

    /// <summary>A linked element was clicked (tapped), with the card it opens.</summary>
    public static event Action<FrameworkElement, CardKey?>? Clicked;

    /// <summary>Whether something (e.g. the target of a click) is a linked element or inside one.</summary>
    public static bool IsInside(object? target)
    {
        for (var node = target as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is FrameworkElement element && Hooked.TryGetValue(element, out _))
                return true;
        }
        return false;
    }

    /// <summary>The quests whose rows are at least half visible in a scrolling area (for the study log).</summary>
    public static IEnumerable<string> QuestsVisibleIn(FrameworkElement viewport)
    {
        var seen = new HashSet<string>();
        foreach (var element in Live.ToList())
        {
            if (element.XamlRoot != viewport.XamlRoot || GetQuest(element) is not { } quest || element.ActualHeight <= 0 || GetInline(element))
                continue;
            if (HalfVisible(element, viewport) && seen.Add(quest))
                yield return quest;
        }
    }

    private static bool HalfVisible(FrameworkElement element, FrameworkElement viewport)
    {
        try
        {
            var box = element.TransformToVisual(viewport).TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
            return Math.Min(viewport.ActualHeight, box.Bottom) - Math.Max(0, box.Top) >= box.Height / 2;
        }
        catch (ArgumentException)
        {
            return false; // not in the viewport's tree (a card's row)
        }
    }

    /// <summary>
    /// Points at a row the way the mouse does, leaving the one pointed at before (the website demo's drawn pointer;
    /// it calls the same code as the pointer events, nothing is sent to the system).
    /// </summary>
    public static void PointAt(FrameworkElement? element)
    {
        if (ReferenceEquals(element, _source))
            return;
        Nest.Clear();
        if (element is not null)
            Nest.Enter(element);
        Refocus(entered: element is not null);
    }

    /// <summary>The quest's block in a window's lists (the tallest loaded element showing just that quest), or null.</summary>
    public static FrameworkElement? RowOf(string questId, XamlRoot root) =>
        Live.Where(e => e.XamlRoot == root && GetQuest(e) == questId && !GetInline(e) && CardStack.For(root)?.Contains(e) != true && e.ActualHeight > 0)
            .OrderByDescending(e => e.ActualHeight)
            .FirstOrDefault();

    /// <summary>
    /// Sets the focus from outside the rows, e.g. a map marker under the pointer. With <paramref name="bringIntoView"/> (the
    /// pointer on the map) a list a lit row stands in out of view, the rail or a card that scrolls inside, scrolls just far
    /// enough to show it, and so does a card that opens while this focus holds (<see cref="ShowLitOn"/>). Null (the pointer
    /// off the map's places) lets go after the wait a row's leave takes (<see cref="LinkGrace"/>), so moving from one place
    /// to the next lights the next straight across.
    /// </summary>
    public static void Set(Focus? focus, bool bringIntoView = false)
    {
        Nest.Clear();
        _source = null;
        if (LinkGrace.Waits(entered: focus is not null, lit: Current is not null))
        {
            _fromMap = false;
            WaitThenFollow();
            return;
        }
        _shown = null;
        Apply(focus);
        _fromMap = bringIntoView && focus is not null;
        if (_fromMap)
            BringLitIntoView(null, animate: Ui.AnimationsEnabled);
    }

    /// <summary>
    /// For a small linked thing among others (<see cref="InlineProperty"/>): the row it lies in, which is the
    /// outermost linked element around it or, failing that, the button around it (a folded Plan card). Null for
    /// anything else.
    /// </summary>
    public static FrameworkElement? RowAround(FrameworkElement element)
    {
        if (!GetInline(element))
            return null;
        FrameworkElement? row = null;
        FrameworkElement? button = null;
        for (var node = VisualTreeHelper.GetParent(element); node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is FrameworkElement linked && Hooked.TryGetValue(linked, out _))
                row = linked;
            else if (button is null && node is ButtonBase around)
                button = around;
        }
        return row ?? button;
    }

    /// <summary>
    /// Lets go of what the pointer is on, as if it had left: when nobody is looking any more (Shturmap's windows are
    /// no longer the active ones), the highlight and the map's pulse stop instead of running on behind the game.
    /// </summary>
    public static void LetGo()
    {
        Nest.Clear();
        Refocus(entered: false);
        _fromMap = false;
        // At once: nobody is looking, there is no next row to switch to (Rules.LinkGrace).
        _shown = null;
        Apply(null);
    }

    private static void Apply(Focus? focus)
    {
        // Whatever lights now ends the wait of a lost focus.
        _grace?.Stop();
        if (focus == Current)
            return;
        Current = focus;
        // The map's side first: it lights the breath (Breath) the rows take their look from.
        FocusChanged?.Invoke();
        foreach (var element in Live)
            Paint(element);
        Look();
    }

    // ---- the breath (owner, 2026-10-17, from a panel of four: "B"; docs/DESIGN.md §4, *Motion*) ----

    /// <summary>
    /// The linked highlight's breath, the map view's (<see cref="Shturmap.Map.LinkedBreath"/>): while a linked set is lit
    /// by the pointer, the type glyphs of the rows it lights breathe with its places' halos on the map, from this one
    /// clock, so the two are in phase; once it stops (held, the pointer still, Windows' animation effects off) the glyphs
    /// settle and each row wears a bar at its left. Null: always the static look.
    /// </summary>
    public static Shturmap.Map.LinkedBreath? Breath { get; set; }

    /// <summary>
    /// The quests of a trader's held focus, between raids (empty otherwise; MainWindow.Traders): their own rows wear the
    /// static look's bar, as their places on the map wear the ring on their collar. A hold never breathes.
    /// </summary>
    public static IReadOnlySet<string> Held
    {
        get => _held;
        set
        {
            if (value.SetEquals(_held))
                return;
            _held = value;
            foreach (var element in Live)
                Paint(element);
        }
    }

    private static IReadOnlySet<string> _held = new HashSet<string>();

    /// <summary>The breath started again or was held (<see cref="Shturmap.Map.LinkedBreath.Moved"/>,
    /// <see cref="Shturmap.Map.LinkedBreath.Hold"/>): the rows take its look.</summary>
    public static void BreathChanged() => Look();

    // The rows a linked set lights, each with its type glyphs, which breathe while the breath runs.
    private static readonly Dictionary<FrameworkElement, KindGlyph[]> LitRows = [];

    // Whether the lit rows stand in the static look (their bar shown), not breathing.
    private static bool _still = true;

    // Whether the rows are drawn on every frame (CompositionTarget.Rendering), while the breath runs.
    private static bool _ticking;

    // The rows' look from the breath: their glyphs at its scale and opacity, eased to rest as it settles, and the bar once
    // it stops. After every paint, and on every frame while it runs.
    private static void Look()
    {
        var now = DateTime.Now;
        var settle = Breath is { Lit: true } lit ? lit.Settle(now) : 1f;
        var still = settle > 0;
        if (still != _still)
        {
            _still = still;
            foreach (var row in LitRows.Keys.ToList())
                Paint(row);
        }
        var (scale, opacity) = Breath?.Frame(now) ?? (1f, 1f);
        var (s, o) = (1 + (scale - 1) * (1 - settle), 1 + (opacity - 1) * (1 - settle));
        foreach (var glyphs in LitRows.Values)
        {
            foreach (var glyph in glyphs)
                glyph.Breathe(s, o);
        }
        var run = LitRows.Count > 0 && Breath is { } breath && breath.Running(now);
        if (run == _ticking)
            return;
        _ticking = run;
        if (run)
            CompositionTarget.Rendering += OnFrame;
        else
            CompositionTarget.Rendering -= OnFrame;
    }

    private static void OnFrame(object? sender, object e) => Look();

    private static void Rest(KindGlyph[] glyphs)
    {
        foreach (var glyph in glyphs)
            glyph.Breathe(1, 1);
    }

    // A row's own type glyphs: the row itself when it is one (a quest's glyph on a folded Plan card), else those inside
    // it but not inside a linked element of its own (a need cell, an objective's line), which paints itself.
    private static KindGlyph[] GlyphsOf(FrameworkElement row)
    {
        if (row is KindGlyph self)
            return [self];
        var found = new List<KindGlyph>();
        void Walk(DependencyObject node)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is KindGlyph glyph)
                    found.Add(glyph);
                else if (child is not FrameworkElement inner || !Hooked.TryGetValue(inner, out _))
                    Walk(child);
            }
        }
        Walk(row);
        return [.. found];
    }

    // The static look's bar: 3 DIP of the tint's gold at a row's left, over the row's own fill (the tint, a pick's, none).
    private const double BarWidth = 3;
    private static readonly Dictionary<Windows.UI.Color, Brush> Bars = [];

    private static Brush Bar(Brush fill)
    {
        var rest = fill is SolidColorBrush solid ? solid.Color : Microsoft.UI.Colors.Transparent;
        if (Bars.TryGetValue(rest, out var bar))
            return bar;
        var gold = (Windows.UI.Color)Application.Current.Resources["AmberColor"];
        bar = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(BarWidth, 0),
            GradientStops =
            {
                new GradientStop { Color = gold, Offset = 0 },
                new GradientStop { Color = gold, Offset = 1 },
                new GradientStop { Color = rest, Offset = 1 },
            },
        };
        Bars[rest] = bar;
        return bar;
    }

    // ---- the lit row in view (owner, 2026-11-01; docs/DESIGN.md §4, "Quest cards") ----

    private static readonly Windows.UI.ViewManagement.UISettings Ui = new();

    // Whether the focus is the pointer's on the map (Set with bringIntoView): only then do lists scroll to its rows.
    private static bool _fromMap;

    /// <summary>
    /// A card has opened (CardStack): while the pointer on the map lights a row on it, the card shows that row at once, as
    /// the hover card of a quest with more objectives than it has room for opens beside the place pointed at.
    /// </summary>
    public static void ShowLitOn(FrameworkElement card)
    {
        if (!_fromMap || Current is null)
            return;
        card.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (!_fromMap || !card.IsLoaded)
                return;
            card.UpdateLayout();
            BringLitIntoView(card, animate: false);
        });
    }

    // Each list (a ScrollViewer: the rail, a card's body) with a row the focus lights in full scrolls just far enough to show
    // one (Rules.LitRowScroll); with `within`, only the rows inside it count. A small thing among others (a need cell, a
    // glyph on a folded Plan card) isn't a row: its row is.
    private static void BringLitIntoView(FrameworkElement? within, bool animate)
    {
        if (Current is not { } focus)
            return;
        var lists = new Dictionary<ScrollViewer, List<FrameworkElement>>();
        foreach (var element in Live)
        {
            if (GetInline(element) || element.ActualHeight <= 0 || LevelOf(element, focus) != Rules.LinkLevel.Same
                || (within is not null && !IsWithin(element, within)) || ListOf(element) is not { } list)
                continue;
            if (!lists.TryGetValue(list, out var lit))
                lists[list] = lit = [];
            lit.Add(element);
        }
        foreach (var (list, lit) in lists)
        {
            if (list.Content is not UIElement content)
                continue;
            var spans = new Dictionary<FrameworkElement, Rules.LitRowScroll.Span>();
            foreach (var element in lit)
            {
                if (SpanIn(element, content) is { } span)
                    spans[element] = span;
            }
            // A line inside another lit row of the list (an objective's line in its quest's block) is the row; the
            // outermost lit row around it is its block, and no row of its own.
            var rows = spans.Keys
                .Where(row => !spans.Keys.Any(inner => IsWithin(inner, row)))
                .Select(row => new Rules.LitRowScroll.Row(spans[row],
                    spans.Keys.Where(outer => IsWithin(row, outer)).Select(outer => (Rules.LitRowScroll.Span?)spans[outer])
                        .OrderBy(block => block!.Value.Top).FirstOrDefault()))
                .ToList();
            if (Rules.LitRowScroll.Offset(list.VerticalOffset, list.ViewportHeight, list.ScrollableHeight, rows) is { } to)
                list.ChangeView(null, to, null, disableAnimation: !animate);
        }
    }

    // The list a row stands in: the nearest scroll view around it that scrolls, with nothing between collapsed (the rows of
    // Plan in a raid are loaded but not shown).
    private static ScrollViewer? ListOf(FrameworkElement element)
    {
        for (DependencyObject? node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is UIElement { Visibility: Visibility.Collapsed })
                return null;
            if (node is ScrollViewer list && !ReferenceEquals(list, element))
                return list.ScrollableHeight > 0 ? list : null;
        }
        return null;
    }

    private static Rules.LitRowScroll.Span? SpanIn(FrameworkElement element, UIElement content)
    {
        try
        {
            var box = element.TransformToVisual(content).TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
            return new Rules.LitRowScroll.Span(box.Top, box.Bottom);
        }
        catch (ArgumentException)
        {
            return null; // not in the list's tree any more
        }
    }

    // ---- the lit row at full strength (owner, 2026-11-01: "when you already have crossed off items those can be a bit
    // tough to distinguish from the currently mouse-overed one. Solve this."; docs/DESIGN.md §4, *Visual language*) ----

    public static readonly DependencyProperty LitBrushProperty = DependencyProperty.RegisterAttached(
        "LitBrush", typeof(Brush), typeof(Linked), new PropertyMetadata(null));

    /// <summary>
    /// The brush a part of a linked row takes while the row is lit in full (its words: a TextBlock's Foreground; its type
    /// glyph: a KindGlyph's Brush), where its own may be muted, as a ticked objective's are: the row the pointer lights reads
    /// at full strength among the done ones, and goes back to its own brush as the light leaves.
    /// </summary>
    public static Brush? GetLitBrush(DependencyObject d) => (Brush?)d.GetValue(LitBrushProperty);

    public static void SetLitBrush(DependencyObject d, Brush? value) => d.SetValue(LitBrushProperty, value);

    // The rows lit in full now, with what they stood in before: their own opacity (a trader's focus steps rows back) and
    // their parts' own brushes, as set on them (UnsetValue: none of their own).
    private sealed record Before(double Opacity, (DependencyObject Part, DependencyProperty Property, object Own)[] Parts);

    private static readonly Dictionary<FrameworkElement, Before> Strong = [];

    // A row lit in full stands at full strength: whole where it is stepped back, its muted words and glyph in their full
    // brush (LitBrush). The rest of the time, as it is.
    private static void Strengthen(FrameworkElement element, bool lit)
    {
        if (lit == Strong.ContainsKey(element))
            return;
        if (!lit)
        {
            Weaken(element);
            return;
        }
        // Not before it is loaded: by then its own brushes and opacity are set (x:Bind), and its Loaded paints it again.
        if (!element.IsLoaded)
            return;
        var parts = PartsOf(element);
        Strong[element] = new Before(element.Opacity, [.. parts.Select(p => (p.Part, p.Property, p.Part.ReadLocalValue(p.Property)))]);
        element.Opacity = 1;
        foreach (var (part, property) in parts)
            part.SetValue(property, GetLitBrush(part));
    }

    private static void Weaken(FrameworkElement element)
    {
        if (!Strong.Remove(element, out var rest))
            return;
        element.Opacity = rest.Opacity;
        foreach (var (part, property, own) in rest.Parts)
        {
            if (own == DependencyProperty.UnsetValue)
                part.ClearValue(property);
            else
                part.SetValue(property, own);
        }
    }

    // A row's parts with a LitBrush, and the property it goes to; not inside a linked element of its own, which paints itself.
    private static List<(DependencyObject Part, DependencyProperty Property)> PartsOf(FrameworkElement row)
    {
        var found = new List<(DependencyObject, DependencyProperty)>();
        void Walk(DependencyObject node)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is FrameworkElement inner && Hooked.TryGetValue(inner, out _))
                    continue;
                if (GetLitBrush(child) is not null)
                {
                    if (child is KindGlyph)
                        found.Add((child, KindGlyph.BrushProperty));
                    else if (child is TextBlock)
                        found.Add((child, TextBlock.ForegroundProperty));
                }
                Walk(child);
            }
        }
        Walk(row);
        return found;
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
            return;
        if (Hooked.TryAdd(element, true))
        {
            element.PointerEntered += (_, _) => Enter(element);
            element.PointerExited += (_, _) => Exit(element);
            // A tap passes from an inner linked element up through the ones around it: only one of them answers, the
            // one the cards take the pointer to be on.
            element.Tapped += (_, e) =>
            {
                if (ReferenceEquals(CardSourceAt(e.OriginalSource), element))
                    Clicked?.Invoke(element, KeyOf(element));
            };
            element.Loaded += (_, _) =>
            {
                Live.Add(element);
                Paint(element);
            };
            element.Unloaded += (_, _) =>
            {
                // Taken out and put back in one go (Quests' rows as their list is laid out again), its Unloaded comes after its
                // Loaded: it is in the window all the same.
                if (element.IsLoaded)
                    return;
                Live.Remove(element);
                if (LitRows.Remove(element, out var glyphs))
                    Rest(glyphs);
                Weaken(element);
                Lightened.Remove(element);
                // Rows are rebuilt with every snapshot, and a row that goes while the pointer is on it gets no
                // PointerExited: its focus would stay (the quest lit, the map pulsing, its hover card open) until
                // the pointer entered something else. So it lets go as it leaves, and of everything: what lies
                // around it or inside it is usually leaving with it, and can't be asked where it is any more.
                if (Nest.Leave(element) || ReferenceEquals(_cardSource, element))
                {
                    Nest.Clear();
                    Refocus(entered: false);
                }
            };
            // Rows need a fill to be hit anywhere, not just on their text.
            if (Background(element) is null)
                SetBackground(element, new SolidColorBrush(Microsoft.UI.Colors.Transparent));
            if (element.IsLoaded)
                Live.Add(element);
        }
        Paint(element);
    }

    private static IEnumerable<string> QuestsOf(FrameworkElement element)
    {
        if (GetQuest(element) is { } quest)
            yield return quest;
        if (GetQuests(element) is IEnumerable<string> quests)
            foreach (var q in quests)
                yield return q;
    }

    private static IEnumerable<string> AlsoOf(FrameworkElement element) => GetAlso(element) switch
    {
        string one => [one],
        IEnumerable<string> several => several,
        _ => [],
    };

    private static bool IsWithin(FrameworkElement inner, FrameworkElement outer)
    {
        for (var node = VisualTreeHelper.GetParent(inner); node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, outer))
                return true;
        }
        return false;
    }

    private static DateTime _enteredAt;

    private static void Enter(FrameworkElement element)
    {
        Nest.Enter(element);
        Refocus(entered: true);
    }

    private static void Exit(FrameworkElement element)
    {
        Nest.Leave(element);
        Refocus(entered: false);
    }

    /// <summary>A linked element pressed with the keyboard or by a screen reader: as a click on it.</summary>
    public static void Press(FrameworkElement element) => Clicked?.Invoke(element, KeyOf(element));

#if DEVTOOLS
    /// <summary>
    /// Developer scripts: the pointer enters or leaves a linked element, through the code the pointer's own events
    /// call. A script can't move the mouse, and nothing is sent to the system.
    /// </summary>
    internal static void DevPointer(FrameworkElement element, bool enters)
    {
        if (enters)
            Enter(element);
        else
            Exit(element);
    }

    /// <summary>
    /// Developer scripts: a tap on a linked element that opens a card, as its Tapped event raises it ("show &lt;quest&gt; at
    /// row"; owner, 2026-10-15, D10).
    /// </summary>
    internal static void DevClick(FrameworkElement element) => Clicked?.Invoke(element, KeyOf(element));

    /// <summary>The linked element pointed at now, for a script to leave it.</summary>
    internal static FrameworkElement? DevSource => _source;

    /// <summary>
    /// The loaded linked elements in a window, or of those the ones inside another, for a script to find a line or a
    /// cell.
    /// </summary>
    internal static IEnumerable<FrameworkElement> DevLive(XamlRoot root, FrameworkElement? within = null) =>
        Live.Where(e => e.XamlRoot == root && (within is null || IsWithin(e, within))).ToList();
#endif

    // The pointer entered or left a linked element: what it points at now is the innermost one it is in.
    private static void Refocus(bool entered)
    {
        var top = Nest.Top;
        if (!ReferenceEquals(top, _source))
        {
            // Resting on something is the closest the study log gets to "looked at it"; passing over it is not. Written once,
            // as the pointer leaves it: a lost focus's wait writes nothing, and a counted rest outlasts it (LinkGrace.Rested),
            // so what is lit then is what was rested on.
            var dwell = DateTime.Now - _enteredAt;
            if (_source is { } left && dwell >= LinkGrace.Rested && Current is { } focus)
            {
                Study.Ui("hover", ("quests", focus.Quests.ToList()), ("item", focus.Item), ("marker", focus.Marker), ("objective", focus.Objective), ("s", dwell),
                    ("where", CardStack.For(left.XamlRoot)?.Contains(left) == true ? "card" : "list"));
            }
            _source = top;
            _enteredAt = DateTime.Now;
            // The pointer in a list or on a card: no list moves for it (a list never moves under the pointer, and one
            // beside it moved while skimming would lose the reader's place).
            _fromMap = false;
            // A leave, out of a row into the one around it (a card's body, a quest's block) or into nothing, keeps what was lit
            // a moment, and a row entered in it lights at once: moving from one objective's row to the next across the few
            // DIP between them used to put out the row and the map's places and light them again a few milliseconds later
            // (owner, 2026-11-01: "the highlight gets briefly interrupted, making the view seem so "flicker""; LinkGrace).
            if (LinkGrace.Waits(entered, lit: Current is not null))
                WaitThenFollow();
            else
                Follow();
        }
        // For the cards the pointer is on the innermost element that opens one: an objective's line opens none, and
        // on it the cards stay with its quest's block. With no such element around, the one pointed at counts (a
        // row that only highlights lets hover cards go, as before). The cards keep their own times and wait for nothing
        // here: a gap crossed only stops a card about to open and starts their settling again (CardStack), which the next
        // row does anyway.
        var holder = Nest.Outward().FirstOrDefault(e => KeyOf(e) is not null) ?? top;
        if (ReferenceEquals(holder, _cardSource))
            return;
        if (_cardSource is { } before)
            Left?.Invoke(before);
        _cardSource = holder;
        if (holder is not null)
            Hovered?.Invoke(holder, KeyOf(holder));
    }

    // What the pointer is in now lights: its innermost linked element's focus, or nothing.
    private static void Follow()
    {
        _shown = _source;
        Apply(_source is null ? null : FocusOf(_source));
    }

    // A lost focus stays lit for LinkGrace.Wait, then the highlight follows the pointer to wherever it is then; anything lit
    // in the meantime (a row entered, a place on the map, a let-go) ends the wait (Apply). The wait runs from the focus lost:
    // a further leave in it (off the card's body too) doesn't lengthen it.
    private static void WaitThenFollow()
    {
        if (_stopped)
            return;
        if (_grace is null && Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread() is { } queue)
        {
            _grace = queue.CreateTimer();
            _grace.Interval = LinkGrace.Wait;
            _grace.IsRepeating = false;
            _grace.Tick += (_, _) =>
            {
                if (!_stopped)
                    Follow();
            };
        }
        if (_grace is null)
            Follow();
        else if (!_grace.IsRunning)
            _grace.Start();
    }

    // The app is ending (Stop).
    private static bool _stopped;

    /// <summary>The app is ending (MainWindow.StopForExit): the wait of a lost focus stops and none starts, so nothing is lit
    /// or put out after the window's XAML has been taken down.</summary>
    public static void Stop()
    {
        _stopped = true;
        _grace?.Stop();
    }

#if DEVTOOLS
    /// <summary>What is lit, and whether a lost focus is waiting (Rules.LinkGrace), for a script's "lit" step: a snapshot takes
    /// longer than the wait.</summary>
    internal static string DevLit() =>
        (Current is not { } focus ? "nothing"
            : string.Join(", ", new[]
            {
                focus.Quests.Count > 0 ? "quests " + string.Join(' ', focus.Quests) : null,
                focus.Objective is { } objective ? "objective " + objective : null,
                focus.Item is { } item ? "item " + item : null,
                focus.Marker is { } marker ? "marker " + marker : null,
            }.Where(part => part is not null)))
        + (_grace?.IsRunning == true ? "; a lost focus waiting" : "");
#endif

    private static Focus FocusOf(FrameworkElement element)
    {
        var parts = LinkFocus.Of(GetQuest(element), GetQuests(element) as IEnumerable<string>, AlsoOf(element), GetItem(element),
            GetAlsoItem(element), GetItems(element) as IEnumerable<string>, GetMarker(element), GetObjective(element));
        return new Focus(parts.Quests, parts.Item, parts.Marker, parts.Objective)
        {
            Alternatives = parts.Alternatives,
            IsSet = LinkFocus.IsSet(GetQuests(element) is not null, GetItem(element), GetAlsoItem(element), GetItems(element) as IEnumerable<string>,
                GetObjective(element)),
        };
    }

    // The card an element opens: its item if it has one, else its quest; none for rows that only highlight.
    private static CardKey? KeyOf(FrameworkElement element) =>
        GetItem(element) is { } item ? new CardKey.Item(item) : GetQuest(element) is { } quest ? new CardKey.Quest(quest) : null;

    // Which linked element a click at a target is for: going outward from it, the first that opens a card; if none
    // does, the innermost.
    private static FrameworkElement? CardSourceAt(object? target)
    {
        FrameworkElement? innermost = null;
        for (var node = target as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is not FrameworkElement element || !Hooked.TryGetValue(element, out _))
                continue;
            if (KeyOf(element) is not null)
                return element;
            innermost ??= element;
        }
        return innermost;
    }

    // How strongly an element is lit by the focus: fully when it shows the very thing pointed at, weakly when it only
    // belongs to it, not at all otherwise (Rules.LinkStrength; owner, 2026-10-04).
    private static Rules.LinkLevel LevelOf(FrameworkElement element, Focus focus) =>
        Rules.LinkStrength.Of(GetQuest(element), GetQuests(element) as IEnumerable<string> ?? [], GetItem(element), GetMarker(element),
            GetObjective(element), focus.Quests, focus.Item, focus.Marker, focus.Objective,
            GetItems(element) as IEnumerable<string>, focus.Alternatives);

    private static readonly Brush Clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    private static void Paint(FrameworkElement element)
    {
        var level = Current is { } focus ? LevelOf(element, focus) : Rules.LinkLevel.None;
        // A row a linked set lights, not the thing pointed at itself (a portrait, a name, a cell): its glyph breathes with
        // the map's halos, and once the breath stops a bar stands at its left (Look). Small things among others take no
        // bar.
        var lit = level == Rules.LinkLevel.Same && Current is { IsSet: true } && !ReferenceEquals(element, _shown);
        if (lit)
            LitRows[element] = GlyphsOf(element);
        else if (LitRows.Remove(element, out var glyphs))
            Rest(glyphs);
        var row = !GetInline(element);
        var shown = _shownQuest is not null && GetShowsShown(element) && GetQuest(element) == _shownQuest;
        // A marked quest's row has a ground of its own, so no grain stands behind its words; shown as well, its colour lies on
        // the shown row's ground.
        var tint = PickTint(element);
        var marked = row && element is not Picture && !ReferenceEquals(tint, Clear);
        Brush Fill(Brush brush) => marked ? Solid(brush, shown ? (Windows.UI.Color)Application.Current.Resources["RaisedColor"] : GroundOf(element)) : brush;
        SetBackground(element, level switch
        {
            Rules.LinkLevel.Same when lit && row && _still => Bar(Fill((Brush)Application.Current.Resources["LinkBrush"])),
            Rules.LinkLevel.Same => Fill((Brush)Application.Current.Resources["LinkBrush"]),
            Rules.LinkLevel.Related => Fill((Brush)Application.Current.Resources["LinkSoftBrush"]),
            _ when shown && !marked => (Brush)Application.Current.Resources["RaisedBrush"],
            // A held trader's quest, its own row: the bar of the static look over its fill.
            _ when row && GetQuest(element) is { } quest && _held.Contains(quest) => Bar(Fill(tint)),
            _ => Fill(tint),
        });
        Strengthen(element, level == Rules.LinkLevel.Same);
        if (level != Rules.LinkLevel.Same)
            Lighten(element, marked);
    }

    // A pick's row, and a row that serves picks, in the pick's colour (the first's, where it serves several); else none.
    private static Brush PickTint(FrameworkElement element) =>
        _picks.Count > 0 && !GetUntinted(element) && QuestsOf(element).Where(_picks.Contains).Select(SlotOf).DefaultIfEmpty(-1).Min() is >= 0 and var slot
            ? PickTints[slot]
            : Clear;

    private static readonly Dictionary<(Windows.UI.Color Brush, Windows.UI.Color Ground), Brush> Solids = [];

    // A see-through brush as it looks on a ground.
    private static Brush Solid(Brush brush, Windows.UI.Color ground)
    {
        if (brush is not SolidColorBrush { Color: var over } see)
            return brush;
        var alpha = (byte)Math.Round(over.A * see.Opacity);
        var key = (Windows.UI.Color.FromArgb(alpha, over.R, over.G, over.B), ground);
        if (!Solids.TryGetValue(key, out var solid))
            Solids[key] = solid = new SolidColorBrush(Windows.UI.Color.FromArgb(255, MarkGround.On(ground.R, over.R, alpha), MarkGround.On(ground.G, over.G, alpha), MarkGround.On(ground.B, over.B, alpha)));
        return solid;
    }

    // The ground a row lies on: the nearest solid one around it, else the rail's.
    private static Windows.UI.Color GroundOf(FrameworkElement element)
    {
        for (var at = VisualTreeHelper.GetParent(element); at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is FrameworkElement around && Background(around) is SolidColorBrush { Color.A: 255 } ground)
                return ground.Color;
        }
        return (Windows.UI.Color)Application.Current.Resources["RailColor"];
    }

    // The marked rows' muted words, with what they stood in before.
    private static readonly Dictionary<FrameworkElement, List<(TextBlock Words, object Own)>> Lightened = [];

    // On a mark's colour the muted words are a step lighter, or they would be hard to read there.
    private static void Lighten(FrameworkElement element, bool marked)
    {
        if (marked ? !element.IsLoaded : !Lightened.ContainsKey(element))
            return;
        var light = (Brush)Application.Current.Resources["MutedOnMarkBrush"];
        if (!marked)
        {
            Lightened.Remove(element, out var words);
            foreach (var (text, own) in words!.Where(w => ReferenceEquals(w.Words.Foreground, light)))
            {
                if (own == DependencyProperty.UnsetValue)
                    text.ClearValue(TextBlock.ForegroundProperty);
                else
                    text.Foreground = (Brush)own;
            }
            return;
        }
        var muted = (Brush)Application.Current.Resources["MutedBrush"];
        if (!Lightened.TryGetValue(element, out var found))
            Lightened[element] = found = [];
        // Words set again since are muted again: found again.
        void Walk(DependencyObject node)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is TextBlock text && ReferenceEquals(text.Foreground, muted))
                {
                    found.Add((text, text.ReadLocalValue(TextBlock.ForegroundProperty)));
                    text.Foreground = light;
                }
                Walk(child);
            }
        }
        Walk(element);
    }

    // A need cell is filled by its own dark cell and its picture: its tint lies over both (Picture.Tint).
    private static Brush? Background(FrameworkElement element) => element switch
    {
        Picture cell => cell.Tint,
        Panel p => p.Background,
        Border b => b.Background,
        Control c => c.Background,
        _ => null,
    };

    private static void SetBackground(FrameworkElement element, Brush brush)
    {
        switch (element)
        {
            case Picture cell:
                cell.Tint = brush;
                break;
            case Panel p:
                p.Background = brush;
                break;
            case Border b:
                b.Background = brush;
                break;
            case Control c:
                c.Background = brush;
                break;
        }
    }
}
