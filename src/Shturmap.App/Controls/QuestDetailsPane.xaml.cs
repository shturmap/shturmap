using System.Collections;
using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Data.Wiki;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>A quest named in the details, as its chip shows it: on an answer's longest remaining chain, its frame Amber.</summary>
/// <param name="State">A story part's state from the player's screenshot (§19), which its name says in place of the
/// mark's word; empty for any other chip.</param>
public sealed record QuestChipItem(QuestLink Link, bool OnChain, string State = "");

/// <summary>A story chapter's part in its details: the step's chip over its objectives' rows, or the line that the game
/// keeps its conditions to itself.</summary>
public sealed record QuestPartItem(QuestChipItem Chip, IReadOnlyList<PaneObjective> Objectives, string Unseen, string State = "", string MapNote = "",
    string FromWiki = "");

/// <summary>
/// The shown quest's details (docs/QUESTVIEW.md §7, §15): its head with the state, where it came from and Mark for raid,
/// what to bring, its raid brief (§9), its objectives with the wiki's pictures of their places (§10), those done folded
/// under them, what it needs and unlocks, each with its question (§6), the player's notes and its links. A picture
/// thumbnail opens the quest's pictures over the middle (§16). In a raid (§8) what the open objectives still need stands
/// small under the brief, the open objectives nearest first with their distances, those done under them, and the rest in
/// one fold.
/// </summary>
public sealed partial class QuestDetailsPane : UserControl
{
    public QuestDetailsPane(QuestDetails details, bool inAnswer = false, IReadOnlySet<string>? chain = null, RaidBrief? brief = null,
        PictureShelf? shelf = null, IReadOnlyList<SourcesDifference>? differences = null, PaneRaid? raid = null)
    {
        InRaid = raid is not null;
        _raid = raid;
        Take(details, inAnswer, chain);
        InitializeComponent();
        StartPictures.Tag = QuestWiki.Start;
        Scroller.SizeChanged += (_, _) => FitBody();
        if (InRaid)
            LayRaid();
        // No longer than the session keeps: it would cut the rest (QuestNotes).
        NoteField.MaxLength = QuestNotes.MaxLength;
        ShowNotes();
        _differences = differences ?? [];
        TakeWiki(brief, shelf ?? PictureShelf.None);
        ShowWays();
    }

    // A story chapter's endings (docs/QUESTVIEW.md §21): over the objectives what the chapter or the part says of them, under
    // them what the part is on the way to, the credit at the end. Made again only when they say something else.
    private readonly List<UIElement> _ways = [];
    private string _waysOf = "";

    /// <summary>An ending or a decision clicked, by the key the endings graph gives it.</summary>
    public event Action<string>? WayPressed;

    private void ShowWays()
    {
        var ways = Details.Endings;
        var of = ways is null ? "" : string.Join("\n", ways.Endings.Select(e => e.Lead.Said + e.How + e.Reward).Concat((ways.OnTheWay ?? []).Select(e => e.Said)).Append(ways.Decision?.Said).Append(ways.Note).Append(ways.Credit));
        if (of == _waysOf)
            return;
        _waysOf = of;
        foreach (var way in _ways)
            Body.Children.Remove(way);
        _ways.Clear();
        if (ways is null)
            return;
        var make = new EndingsSections(key => WayPressed?.Invoke(key), []);
        void Put(UIElement way, int at)
        {
            _ways.Add(way);
            Body.Children.Insert(at, way);
        }
        if (ways.Endings.Count > 0)
            Put(make.Chapter(ways.Endings), Body.Children.IndexOf(ObjectivesSection));
        foreach (var before in make.BeforeObjectives(ways))
            Put(before, Body.Children.IndexOf(ObjectivesSection));
        if (ways.OnTheWay is { } on)
            Put(make.OnTheWay(on), Body.Children.IndexOf(ObjectivesSection) + 1);
        Put(EndingsSections.Note(ways.Credit), Body.Children.IndexOf(LinksRow) + 1);
    }

    /// <summary>Whether it shows a raid's quest: its order and readouts (§8).</summary>
    public bool InRaid { get; }

    private PaneRaid? _raid;

    // A raid's order (§8): done in a section of its own under the open ones; needs, unlocks, notes and links in the fold,
    // without the questions, which lead to another view; first in it where a chapter that has begun starts.
    private void LayRaid()
    {
        ObjectivesSection.Children.Remove(DonePanel);
        Body.Children.Insert(Body.Children.IndexOf(ObjectivesSection) + 1, DonePanel);
        foreach (var part in (UIElement[])[.. Details.Begun ? [StartSection] : (UIElement[])[], NeedsSection, UnlocksSection, NotesSection, LinksRow])
        {
            Body.Children.Remove(part);
            MorePanel.Children.Add(part);
        }
        MoreSection.Visibility = Visibility.Visible;
        NeedsAsk.Visibility = OpensAsk.Visibility = Visibility.Collapsed;
        ShowAge(_raid?.Age ?? "");
    }

    /// <summary>A new position, or its age: the distances, their order and the age, in place.</summary>
    public void ShowRaid(PaneRaid raid)
    {
        _raid = raid;
        FillObjectives();
        ShowAge(raid.Age);
    }

    /// <summary>How old the position is, at the right of OPEN OBJECTIVES; ticks with the status bar's.</summary>
    public void ShowAge(string age) => PositionAge.Text = age;

    private IReadOnlyList<SourcesDifference> _differences = [];

    /// <summary>The facts the sources disagree on (§7): made again with the details.</summary>
    public void ShowSources(IReadOnlyList<SourcesDifference> differences)
    {
        if (differences.SequenceEqual(_differences))
            return;
        _differences = differences;
        TakeWiki(_brief, _given);
    }

    /// <summary>Whether the loading sweep moves (§12): off with Windows' animation effects off and in a still.</summary>
    public bool Motion { get; set; } = true;

    private RaidBrief? _brief;
    private PictureShelf _given = PictureShelf.None;
    private PictureShelf _shelf = PictureShelf.None;

    // Each picture once, under the first objective whose row shows it: those open first, in the quest's order whatever the
    // distances in a raid (§10).
    private PictureShelf Once(PictureShelf shelf)
    {
        var done = DoneObjectives.Select(o => o.Card.ObjectiveId).ToHashSet(StringComparer.Ordinal);
        return QuestPictureShelf.Once(shelf, Details.Card.Objectives.Select(o => o.ObjectiveId).OrderBy(done.Contains).ToList());
    }

    private bool _startOpen;

    // Where the chapter starts (§10): its pictures under their heading; once it has begun, behind a row.
    private void ShowStart()
    {
        var open = !Details.Begun || _startOpen;
        StartSection.Visibility = _shelf.Sets.Any(s => s.Set.Objective == QuestWiki.Start) ? Visibility.Visible : Visibility.Collapsed;
        StartHead.Visibility = Details.Begun ? Visibility.Collapsed : Visibility.Visible;
        StartRow.Visibility = Details.Begun ? Visibility.Visible : Visibility.Collapsed;
        StartPictures.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetItemStatus(StartRow, open ? "Expanded" : "Collapsed");
        StartChevron.Glyph = open ? "\uE70D" : "\uE76C";
    }

    private void OnStartClick(object sender, RoutedEventArgs e) => ToggleStart();

    /// <summary>The start's pictures of a chapter that has begun unfolded or folded again.</summary>
    internal void ToggleStart()
    {
        _startOpen = !_startOpen;
        ShowStart();
        ShowCredits();
    }

    // The folds of other maps the player opened (§23), kept as the brief and the slots are made again: the brief's by "",
    // an objective's by its id.
    private readonly HashSet<string> _otherMaps = new(StringComparer.Ordinal);

    private void OtherMapsChanged(string of, bool open)
    {
        if (open)
            _otherMaps.Add(of);
        else
            _otherMaps.Remove(of);
        ShowCredits();
    }

    /// <summary>The developer script's "raid maps": every fold of other maps opened or closed.</summary>
    internal void ToggleOtherMaps()
    {
        foreach (var fold in Descendants<OtherMapsFold>(this).ToList())
            fold.Toggle();
    }

    // The objectives' picture slots as their rows are made; filled again when the shelf changes.
    private readonly List<StackPanel> _slots = [];

    /// <summary>A picture thumbnail clicked or Enter on it (docs/QUESTVIEW.md §16): the quest's pictures over the middle,
    /// starting at this one; the thumbnail, for the focus to come back to.</summary>
    public event Action<string, QuestPicture, Button>? PicturesAsked;

    /// <summary>The brief and the pictures again: a picture loaded, failed, or the connection went.</summary>
    public void ShowWiki(RaidBrief? brief, PictureShelf shelf)
    {
        if (Equals(brief, _brief) && SameShelf(Once(shelf), _shelf))
            return;
        TakeWiki(brief, shelf);
    }

    private static bool SameShelf(PictureShelf a, PictureShelf b) =>
        a.OfflineLine == b.OfflineLine && a.Sets.Count == b.Sets.Count
        && a.Sets.Zip(b.Sets).All(p => p.First.Set == p.Second.Set && p.First.Frames.SequenceEqual(p.Second.Frames));

    private void TakeWiki(RaidBrief? brief, PictureShelf shelf)
    {
        // The focus on a picture or the brief, made again here: onto the stable scroller first, so it never falls to the
        // next control and scrolls the details to it; back on the same picture where it still is one (§7, §10).
        var focused = XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as DependencyObject : null;
        var focusedFrame = focused is null ? null : _slots.SelectMany(slot => Descendants<PictureFrameView>(slot)).FirstOrDefault(v => Within(focused, v));
        var focusState = (focused as Control)?.FocusState ?? FocusState.Programmatic;
        if (focused is not null && (focusedFrame is not null || _slots.Any(slot => Within(focused, slot)) || Within(focused, BriefHost)))
            Scroller.Focus(FocusState.Programmatic);
        _brief = brief;
        _given = shelf;
        _shelf = Once(shelf);
        BriefHost.Child = brief is null ? null : new BriefView(brief, _otherMaps.Contains(""), open => OtherMapsChanged("", open));
        BriefHost.Visibility = brief is null ? Visibility.Collapsed : Visibility.Visible;
        PicturesOffline.Text = shelf.OfflineLine ?? "";
        PicturesOffline.Visibility = shelf.OfflineLine is null ? Visibility.Collapsed : Visibility.Visible;
        _slots.RemoveAll(slot => !slot.IsLoaded);
        foreach (var slot in _slots)
            Fill(slot);
        ShowStart();
        ShowCredits();
        // The quest's own differences close Needs; one whose objective isn't shown stands after the objectives.
        var shown = Details.Card.Objectives.Select(o => o.ObjectiveId).ToHashSet(StringComparer.Ordinal);
        NeedsSources.Children.Clear();
        foreach (var d in _differences.Where(d => d.Objective is null))
            NeedsSources.Children.Add(new SourcesDifferView(d));
        OtherSources.Children.Clear();
        foreach (var d in _differences.Where(d => d.Objective is { } o && !shown.Contains(o)))
            OtherSources.Children.Add(new SourcesDifferView(d));
        if (focusedFrame is not null && _slots.SelectMany(slot => Descendants<PictureFrameView>(slot))
                .FirstOrDefault(v => v.Frame.Picture == focusedFrame.Frame.Picture)?.Thumb is { } thumb)
        {
            void Back(object sender, RoutedEventArgs e)
            {
                thumb.Loaded -= Back;
                thumb.Focus(focusState);
            }
            thumb.Loaded += Back;
        }
    }

    private static bool Within(DependencyObject element, DependencyObject part)
    {
        for (var at = element; at is not null; at = VisualTreeHelper.GetParent(at))
            if (at == part)
                return true;
        return false;
    }

    private void OnPicturesSlotLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not StackPanel slot || _slots.Contains(slot))
            return;
        _slots.Add(slot);
        Fill(slot);
    }

    // The pictures' credit (§10): once, under the last objective whose pictures show, one done while they are unfolded
    // too; in a raid under the open objectives (§8). Made again only when it says something else.
    private (StackPanel Host, StackPanel Lines, IReadOnlyList<PictureCredits> Said)? _creditShown;
    private IReadOnlyList<PictureCredits> _credits = [];
    private string? _creditUnder;

    private void ShowCredits()
    {
        if (OpenCredits is null)
            return;
        // Those behind a closed fold of other maps don't show either (§23).
        var shelf = _shelf with { Sets = _shelf.Sets.Where(s => !s.Set.Elsewhere || _otherMaps.Contains(s.Set.Objective)).ToList() };
        bool Pictured(string objective) => shelf.Sets.Any(s => s.Set.Objective == objective);
        var open = OpenObjectives.Concat(Parts.SelectMany(p => p.Objectives)).Select(o => o.Card.ObjectiveId).Where(Pictured).ToList();
        var done = DoneRows.Visibility == Visibility.Visible ? DoneObjectives.Select(o => o.Card.ObjectiveId).Where(Pictured).ToList() : [];
        IReadOnlyList<string> shown = [.. StartPictures.Visibility == Visibility.Visible && Pictured(QuestWiki.Start) ? [QuestWiki.Start] : (string[])[], .. open, .. done];
        _credits = QuestPictureShelf.Credits(shelf, shown);
        _creditUnder = InRaid && open.Count > 0 ? null : shown.LastOrDefault();
        PlaceCredits(_creditUnder is null ? OpenCredits : _slots.LastOrDefault(s => s.IsLoaded && s.Tag as string == _creditUnder));
    }

    // Into its objective's slot, which comes with its row: a slot loaded later takes it as it fills.
    private void PlaceCredits(StackPanel? host)
    {
        if (_creditShown is { } was)
        {
            if (was.Host == host && host.Children.Contains(was.Lines) && was.Said.SequenceEqual(_credits))
                return;
            was.Host.Children.Remove(was.Lines);
            _creditShown = null;
        }
        if (host is null)
            return;
        // Made anew where they move: a row the list took away keeps its parts, and an element has one parent.
        var lines = new StackPanel { Spacing = 2 };
        foreach (var credit in _credits)
        {
            var link = Wiki.Link(credit.Line, credit.Page, 11);
            ToolTipService.SetToolTip(link, SessionTexts.QuestViewPicturesCreditTip);
            link.Click += (_, _) => Study.Ui("pictures.credit", ("quest", Details.Card.QuestId));
            lines.Children.Add(link);
        }
        host.Children.Add(lines);
        _creditShown = (host, lines, _credits);
    }

    // The objective's sets, in rows as wide as they fit; nothing where it has none (no empty frame, §10).
    private void Fill(StackPanel slot)
    {
        slot.Children.Clear();
        if (slot.Tag is not string objective)
            return;
        // Its facts' Sources differ close its block, before its pictures (§7.4).
        foreach (var d in _differences.Where(d => d.Objective == objective))
            slot.Children.Add(new SourcesDifferView(d));
        var elsewhere = new List<UIElement>();
        foreach (var set in _shelf.Sets.Where(set => set.Set.Objective == objective))
        {
            var frames = set.Frames.Select(f =>
            {
                var view = new PictureFrameView(f, card: false, Motion);
                view.Opened += v => PicturesAsked?.Invoke(Details.Card.QuestId, v.Frame.Picture, v.Thumb!);
                return view;
            });
            // Of several places each stands under its name; in a raid other maps' behind one fold (§23).
            var rows = set.Set.Elsewhere ? elsewhere : null;
            void Put(UIElement part)
            {
                if (rows is null)
                    slot.Children.Add(part);
                else
                    rows.Add(part);
            }
            if (set.Set.Head is { } head)
                Put(PlaceHead(head, first: (rows?.Count ?? slot.Children.Count) == 0));
            Put(new PictureRows(frames, _widened ? 3 : int.MaxValue));
        }
        if (elsewhere.Count > 0)
            slot.Children.Add(new OtherMapsFold(elsewhere, 8, _otherMaps.Contains(objective), open => OtherMapsChanged(objective, open)));
        if (objective == _creditUnder)
            PlaceCredits(slot);
        slot.Margin = slot.Children.Count > 0 ? new Thickness(0, 6, 0, 2) : new Thickness(0);
    }

    private static TextBlock PlaceHead(string words, bool first)
    {
        var head = Wiki.Text(words, 12.5, style: "NoteText");
        head.Margin = new Thickness(0, first ? 0 : 8, 0, 4);
        return head;
    }

    /// <summary>The thumbnail of a picture where it still stands, for the focus to come back to as the pictures close.</summary>
    public Button? ThumbOf(QuestPicture picture) =>
        _slots.Where(slot => slot.IsLoaded).SelectMany(slot => Descendants<PictureFrameView>(slot)).FirstOrDefault(v => v.Frame.Picture == picture)?.Thumb;

    /// <summary>The objectives' Show the items links as they stand, top to bottom (a developer script's step).</summary>
    internal IEnumerable<ItemChoices> ItemChoices() => Descendants<ItemChoices>(this).Where(c => c.Visibility == Visibility.Visible);

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found)
                yield return found;
            foreach (var deeper in Descendants<T>(child))
                yield return deeper;
        }
    }

    /// <summary>The developer script's "quests picture n": the n-th picture thumbnail in the details clicked.</summary>
    internal bool OpenPicture(int n)
    {
        var frame = _slots.SelectMany(slot => Descendants<PictureFrameView>(slot)).Where(v => v.Thumb is not null).ElementAtOrDefault(n - 1);
        if (frame is null)
            return false;
        PicturesAsked?.Invoke(Details.Card.QuestId, frame.Frame.Picture, frame.Thumb!);
        return true;
    }

    public QuestDetails Details { get; private set; } = null!;

    /// <summary>The quest stands as a row of the shown answer: its needs and gates are said there (§7).</summary>
    public bool InAnswer { get; private set; }

    public IReadOnlyList<QuestChipItem> Needs { get; private set; } = [];

    public IReadOnlyList<QuestChipItem> Opens { get; private set; } = [];

    /// <summary>A story chapter's parts, in order (§7); empty for any other quest.</summary>
    public IReadOnlyList<QuestPartItem> Parts { get; private set; } = [];

    /// <summary>The objectives still open, then those done, which stand folded under them (§15).</summary>
    public ObservableCollection<PaneObjective> OpenObjectives { get; } = [];

    public ObservableCollection<PaneObjective> DoneObjectives { get; } = [];

    // A finished quest folds all its objectives in a raid (§8, *Finished while it is held*). Nearest first there.
    private void FillObjectives()
    {
        var over = InRaid && Details.Mark == QuestMark.Done;
        var cards = Details.Card.Objectives.Select(o => o with { Live = "" }).ToList();
        var open = cards.Where(o => !o.Done && !over);
        if (_raid is { } raid)
            open = open.OrderBy(o => raid.Order.ToList().IndexOf(o.ObjectiveId) is var at and >= 0 ? at : int.MaxValue);
        Fill(OpenObjectives, open.ToList());
        Fill(DoneObjectives, cards.Where(o => o.Done || over).ToList());
        foreach (var row in OpenObjectives)
            row.Readout = _raid?.Readouts.GetValueOrDefault(row.Card.ObjectiveId);
        ShowCredits();
    }

    // The rows that say the same stay, moved where the order changed.
    private void Fill(ObservableCollection<PaneObjective> rows, IReadOnlyList<CardObjective> cards)
    {
        var want = cards.Select(c => rows.FirstOrDefault(r => CardObjective.Same(r.Card, c)) ?? new PaneObjective(c, InRaid)).ToList();
        foreach (var gone in rows.Except(want).ToList())
            rows.Remove(gone);
        for (var i = 0; i < want.Count; i++)
        {
            var at = rows.IndexOf(want[i]);
            if (at < 0)
                rows.Insert(i, want[i]);
            else if (at != i)
                rows.Move(at, i);
        }
    }

    /// <summary>What do I still need? at Needs or What does it open? at Unlocks: the question and its quest.</summary>
    public event Action<QuestQuestion, string>? Asked;

    private void Take(QuestDetails details, bool inAnswer, IReadOnlySet<string>? chain)
    {
        Details = details;
        InAnswer = inAnswer;
        Needs = details.Needs.Select(n => new QuestChipItem(n, chain?.Contains(n.QuestId) == true)).ToList();
        Opens = details.Opens.Select(n => new QuestChipItem(n, chain?.Contains(n.QuestId) == true)).ToList();
        FillObjectives();
        Parts = details.Parts.Select(p => new QuestPartItem(new QuestChipItem(p.Link, chain?.Contains(p.Link.QuestId) == true, p.State), p.Objectives.Select(o => new PaneObjective(o, InRaid)).ToList(), p.Unseen, p.State, p.MapNote, p.FromWiki)).ToList();
    }

    /// <summary>The details' scroller: a new quest starts at its top, the same one keeps where it stood.</summary>
    public ScrollViewer Scroll => Scroller;

    /// <summary>A quest named in the details was chosen (a need or an unlock): its id.</summary>
    public event Action<string>? Chosen;

    /// <summary>The same quest with what changed (its state, a tick, a mark, the answer): in place, where it stands.</summary>
    public void Show(QuestDetails details, bool inAnswer = false, IReadOnlySet<string>? chain = null)
    {
        Take(details, inAnswer, chain);
        Bindings.Update();
        ShowStart();
        ShowCredits();
        // An objective done or open again: the pictures it shares stand under another.
        ShowWiki(_brief, _given);
        ShowNotes();
        ShowMark();
        ShowWays();
    }

    private bool _canMark;

    /// <summary>Whether the head has the marking button (§15, *Marking*): where the quest can be marked on the map planned,
    /// and never in the quest view.</summary>
    public bool CanMark
    {
        get => _canMark;
        set
        {
            _canMark = value;
            ShowMark();
        }
    }

    private void ShowMark()
    {
        MarkToggle.Visibility = _canMark ? Visibility.Visible : Visibility.Collapsed;
        if (_canMark)
            MarkToggle.Show(Details.Card.QuestId, Details.Name);
    }

    private void OnDoneClick(object sender, RoutedEventArgs e) => ToggleDone();

    /// <summary>Done objectives unfolded or folded again; another quest starts with them folded.</summary>
    internal void ToggleDone()
    {
        var open = DoneRows.Visibility != Visibility.Visible;
        DoneRows.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetItemStatus(DoneRow, open ? "Expanded" : "Collapsed");
        DoneChevron.Glyph = open ? "\uE70D" : "\uE76C";
        ShowCredits();
    }

    private void OnMoreClick(object sender, RoutedEventArgs e) => ToggleMore();

    /// <summary>A raid's fold of needs, unlocks, notes and links opened or closed.</summary>
    internal void ToggleMore()
    {
        var open = MorePanel.Visibility != Visibility.Visible;
        MorePanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetItemStatus(MoreRow, open ? "Expanded" : "Collapsed");
        MoreChevron.Glyph = open ? "\uE70D" : "\uE76C";
    }

    public string ObjectivesHead => Caps.Of(InRaid ? ViewTexts.RaidDetailsOpenObjectives : ViewTexts.QuestsDetailsObjectives);

    public string DoneWords(IReadOnlyCollection<PaneObjective> done) => ViewTexts.RaidDetailsDone(n: done.Count);

    private bool _widened;

    // As wide as the pane lets it, whatever the quest's words need: the ticks and the distances stand at one place for every
    // quest.
    private void FitBody() => Body.Width = Scroller.ActualWidth > 0 ? Math.Min(Body.MaxWidth, Scroller.ActualWidth) : double.NaN;

    /// <summary>
    /// Widened into Quests' middle for a quest with no quest links (docs/QUESTVIEW.md §15, *The middle in Quests*): one
    /// column at most 900 DIP wide, centred, picture thumbnails in rows of up to three; else at most 720 from the left.
    /// </summary>
    public bool Widened
    {
        get => _widened;
        set
        {
            if (_widened == value)
                return;
            _widened = value;
            Body.MaxWidth = value ? 900 : 720;
            Body.HorizontalAlignment = value ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            FitBody();
            _slots.RemoveAll(slot => !slot.IsLoaded);
            foreach (var slot in _slots)
                Fill(slot);
        }
    }

    /// <summary>Whether its foot offers In the quest web → (outside Quests, §15).</summary>
    public bool OffersWeb
    {
        get => WebLink.Visibility == Visibility.Visible;
        set => WebLink.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>In the quest web → clicked: its quest.</summary>
    public event Action<string>? WebAsked;

    /// <summary>A note written in the field: the quest and the words, for the session to add.</summary>
    public event Action<string, string>? NoteAdded;

    /// <summary>A note's × clicked: its id, for the session to delete.</summary>
    public event Action<string>? NoteDeleted;

    private void OnWebClick(object sender, RoutedEventArgs e) => WebAsked?.Invoke(Details.Card.QuestId);

    private IReadOnlyList<QuestNote>? _shownNotes;

    // NOTES as on a held quest card (DESIGN.md, "Quest cards", *Notes*): the rows made again only when the notes changed;
    // the field never made again, so what is typed in it and its focus stay while the details follow the session.
    private void ShowNotes()
    {
        var notes = Details.Card.Notes;
        if (_shownNotes is not null && (ReferenceEquals(notes, _shownNotes) || notes.Count + _shownNotes.Count == 0))
            return;
        var added = _shownNotes is not null && notes.Count > _shownNotes.Count;
        _shownNotes = notes;
        NoteRows.ItemsSource = notes.Select(n => new NoteRow(n.Id, QuestCards.NoteStamp(n.At), n.Text, Visibility.Visible)).ToList();
        if (added && NoteField.FocusState != FocusState.Unfocused)
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => NoteField.StartBringIntoView());
    }

    // Enter adds the note and empties the field, Shift+Enter breaks the line, Esc clears the field (as on the card).
    private void OnNoteKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            NoteField.Text = "";
            e.Handled = true;
        }
        else if (e.Key == Windows.System.VirtualKey.Enter
                 && !Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
        {
            e.Handled = true;
            if (string.IsNullOrWhiteSpace(NoteField.Text))
                return;
            NoteAdded?.Invoke(Details.Card.QuestId, NoteField.Text);
            NoteField.Text = "";
        }
    }

    private void OnNoteDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: NoteRow row })
            NoteDeleted?.Invoke(row.Id);
    }

    private void OnAskNeeds(object sender, RoutedEventArgs e) => Asked?.Invoke(QuestQuestion.Needs, Details.Card.QuestId);

    private void OnAskOpens(object sender, RoutedEventArgs e) => Asked?.Invoke(QuestQuestion.Opens, Details.Card.QuestId);

    private void OnChipClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string quest })
            Chosen?.Invoke(quest);
    }

    private void OnWikiClick(object sender, RoutedEventArgs e) =>
        Study.Ui("wiki.open", ("quest", Details.Card.QuestId), ("objectives", Details.Card.Objectives.Count), ("from", "questview"));

    // ---- x:Bind helpers ----

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>The state line: amber while the quest is active, muted otherwise, as on the quest card.</summary>
    public Brush StateBrush(QuestMark mark) => Res(mark == QuestMark.Active ? "AmberBrush" : "MutedBrush");

    /// <summary>The head's portrait: the trader's; none for a story chapter or step, whose book glyph stands there (§7).</summary>
    public string? PortraitTrader(QuestDetails details) => details.Story ? null : details.Card.TraderId;

    public string? PortraitGlyph(QuestDetails details) => details.Story ? "\uE736" : null;

    public static Brush GlyphBrush(QuestMark mark) => Res(mark == QuestMark.Done ? "MutedBrush" : "AmberBrush");

    /// <summary>A chip's frame: Amber on the longest remaining chain, LineStrong otherwise.</summary>
    public static Brush ChipFrame(bool onChain) => Res(onChain ? "AmberBrush" : "LineStrongBrush");

    public Visibility ShownIfTrue(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ShownIfFalse(bool shown) => shown ? Visibility.Collapsed : Visibility.Visible;

    public static Brush NameBrush(QuestMark mark) => Res(mark is QuestMark.Done or QuestMark.Failed ? "MutedBrush" : "InkBrush");

    /// <summary>A chip's name for a screen reader: the quest, a part's number, and the state its words say beside it (a story
    /// part's, §19), else its mark's.</summary>
    public static string ChipName(QuestLink link, string state) =>
        string.Join(", ", new[] { link.Text, link.Number, state.Length > 0 ? state : QuestList.StateWord(link.Mark) }.Where(t => t.Length > 0));

    public static Visibility NumberShown(QuestLink link) => link.Number.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>A chip's state mark, as the list's rows draw it: active a filled square, done a check, failed the word.</summary>
    public static object? StateMark(QuestMark mark) => mark switch
    {
        QuestMark.Active => new Rectangle { Width = 9, Height = 9, Fill = Res("AmberBrush") },
        QuestMark.Done => new FontIcon { Glyph = "", FontSize = 11, Foreground = Res("MutedBrush") },
        QuestMark.Failed => new TextBlock
        {
            Text = Caps.Of(QuestList.StateWord(mark)), Style = (Style)Application.Current.Resources["StatusText"], FontSize = 10.5, Foreground = Res("MutedBrush"),
        },
        _ => null,
    };

    /// <summary>OBJECTIVES shows where there are rows, a chapter's parts or the line in their place.</summary>
    public Visibility ShownIfObjectives(QuestDetails details) =>
        (InRaid ? OpenObjectives.Count : details.Card.Objectives.Count) > 0 || details.Parts.Count > 0 || details.Unseen.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>BRING shows its rows out of a raid; with none it is absent (<see cref="ShownIfNoGear"/>).</summary>
    public Visibility ShownIfBring(QuestDetails details) => !InRaid && details.Card.Needs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>KEEP FOR THIS QUEST, in a raid while an open objective needs something.</summary>
    public Visibility ShownIfKeep(QuestDetails details) => InRaid && details.Card.Needs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>That nothing special is needed, out of a raid, which only an active quest whose conditions are all known can
    /// say.</summary>
    public Visibility ShownIfNoGear(QuestDetails details) =>
        !InRaid && details is { Card.Needs.Count: 0, Mark: QuestMark.Active, Story: false, Unseen.Length: 0 } ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ShownIf(string? text) => string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    // A story quest's progress (docs/QUESTVIEW.md §19): the line under the part's word, and the block once possibly out of date.
    public string StoryUnder(StoryNote? progress) => progress?.Under ?? "";

    public Visibility StaleShown(StoryNote? progress) => progress is { Stale: true } ? Visibility.Visible : Visibility.Collapsed;

    public string StaleHead => SessionTexts.StoryStale;

    public string StaleLine(StoryNote? progress) => progress is { Stale: true } ? progress.Line : "";

    public string StaleDrift(StoryNote? progress) => progress?.DriftLine ?? "";

    public Visibility StoryUnderShown(StoryNote? progress) => ShownIf(progress?.Under);

    public Visibility StaleDriftShown(StoryNote? progress) => ShownIf(progress?.DriftLine);

    public Visibility ShownIfAny(IEnumerable? items) => items?.GetEnumerator().MoveNext() == true ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ShownIfNone(IEnumerable? items) => items?.GetEnumerator().MoveNext() == true ? Visibility.Collapsed : Visibility.Visible;

    // The wiki link comes out of tarkov.dev's data: only an https address on the wiki is one (Rules.OutsideLink).
    public Uri? WikiUri(string? link) => Rules.OutsideLink.Wiki(link);

    public Visibility ShownIfWiki(string? link) => Rules.OutsideLink.Wiki(link) is null ? Visibility.Collapsed : Visibility.Visible;
}
