using System.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Data.Wiki;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>A quest named in the details, as its chip shows it: on an answer's longest remaining chain, its frame Amber.</summary>
public sealed record QuestChipItem(QuestLink Link, bool OnChain);

/// <summary>A story chapter's part in its details: the step's chip over its objectives' rows, or the line that the game
/// keeps its conditions to itself.</summary>
public sealed record QuestPartItem(QuestChipItem Chip, IReadOnlyList<CardObjective> Objectives, string Unseen);

/// <summary>
/// The chosen quest's details out of a raid (docs/QUESTVIEW.md §7): its head with the state and where it came from, its
/// questions, its raid brief (§9), what it needs, its objectives with the wiki's pictures of their places (§10), what to
/// bring, what it unlocks and its wiki page. Without the sources line (§11), which comes later. The name opens the quest
/// card, which stays the place for ticks and notes. A picture shown larger takes the details' place until it is closed.
/// </summary>
public sealed partial class QuestDetailsPane : UserControl
{
    public QuestDetailsPane(QuestDetails details, bool inAnswer = false, IReadOnlySet<string>? chain = null, RaidBrief? brief = null,
        PictureShelf? shelf = null, IReadOnlyList<SourcesDifference>? differences = null, bool sourcesLine = false)
    {
        Take(details, inAnswer, chain);
        InitializeComponent();
        // No longer than the session keeps: it would cut the rest (QuestNotes).
        NoteField.MaxLength = QuestNotes.MaxLength;
        ShowNotes();
        _differences = differences ?? [];
        SourcesSection.Visibility = sourcesLine ? Visibility.Visible : Visibility.Collapsed;
        TakeWiki(brief, shelf ?? PictureShelf.None);
    }

    private IReadOnlyList<SourcesDifference> _differences = [];

    /// <summary>The facts the sources disagree on, and whether the corrections file names the sources (§7): made again
    /// with the details.</summary>
    public void ShowSources(IReadOnlyList<SourcesDifference> differences, bool sourcesLine)
    {
        SourcesSection.Visibility = sourcesLine ? Visibility.Visible : Visibility.Collapsed;
        if (differences.SequenceEqual(_differences))
            return;
        _differences = differences;
        TakeWiki(_brief, _shelf);
    }

    /// <summary>Whether the loading sweep moves (§12): off with Windows' animation effects off and in a still.</summary>
    public bool Motion { get; set; } = true;

    private RaidBrief? _brief;
    private PictureShelf _shelf = PictureShelf.None;

    // The objectives' picture slots as their rows are made; filled again when the shelf changes.
    private readonly List<StackPanel> _slots = [];

    /// <summary>The larger picture on screen, or null.</summary>
    private LargerPictureView? _larger;
    private PictureFrame? _largerFrame;

    /// <summary>The picture shown larger in the details' place, or null.</summary>
    public FrameworkElement? Larger => _larger;

    /// <summary>The brief and the pictures again: a picture loaded, failed, or the connection went.</summary>
    public void ShowWiki(RaidBrief? brief, PictureShelf shelf)
    {
        if (Equals(brief, _brief) && SameShelf(shelf, _shelf))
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
        _shelf = shelf;
        BriefHost.Child = brief is null ? null : new BriefView(brief, inRaid: false, compact: false);
        BriefHost.Visibility = brief is null ? Visibility.Collapsed : Visibility.Visible;
        PicturesOffline.Text = shelf.OfflineLine ?? "";
        PicturesOffline.Visibility = shelf.OfflineLine is null ? Visibility.Collapsed : Visibility.Visible;
        _slots.RemoveAll(slot => !slot.IsLoaded);
        foreach (var slot in _slots)
            Fill(slot);
        // The quest's own differences close Needs; one whose objective isn't shown stands after the objectives.
        var shown = Details.Card.Objectives.Select(o => o.ObjectiveId).ToHashSet(StringComparer.Ordinal);
        NeedsSources.Children.Clear();
        foreach (var d in _differences.Where(d => d.Objective is null))
            NeedsSources.Children.Add(new SourcesDifferView(d));
        OtherSources.Children.Clear();
        foreach (var d in _differences.Where(d => d.Objective is { } o && !shown.Contains(o)))
            OtherSources.Children.Add(new SourcesDifferView(d));
        // A larger picture whose frame is gone, or no longer shown, closes (§7).
        if (_largerFrame is { } open && !shelf.Sets.SelectMany(set => set.Frames).Any(f => f.Picture == open.Picture && f.State == PictureFrameState.Picture))
            CloseLarger();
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

    // The objective's sets, two frames to a row; nothing where it has none (no empty frame, §10).
    private void Fill(StackPanel slot)
    {
        slot.Children.Clear();
        if (slot.Tag is not string objective)
            return;
        // Its facts' Sources differ close its block, before its pictures (§7.4).
        foreach (var d in _differences.Where(d => d.Objective == objective))
            slot.Children.Add(new SourcesDifferView(d));
        foreach (var set in _shelf.Sets.Where(set => set.Set.Objective == objective))
        {
            var frames = set.Frames.Select(f =>
            {
                var view = new PictureFrameView(f, inRaid: false, Motion);
                view.Opened += OpenLarger;
                return view;
            });
            slot.Children.Add(new PictureRows(frames, _widened ? 3 : 2));
        }
        slot.Margin = slot.Children.Count > 0 ? new Thickness(0, 6, 0, 2) : new Thickness(0);
    }

    // A picture larger in the details' place: it fades in over 180 ms (§12), its Close taking the focus (§10).
    private void OpenLarger(PictureFrameView frame)
    {
        var objective = Details.Card.Objectives.FirstOrDefault(o => o.ObjectiveId == frame.Frame.Picture.Objective);
        var context = QuestPictureShelf.Context(objective?.Text ?? "", objective?.Where ?? "", null);
        var larger = new LargerPictureView(Details.Name, frame.Frame, context, new Thickness(16, 12, 16, 24));
        larger.Closed += () => CloseLarger();
        _larger = larger;
        _largerFrame = frame.Frame;
        LargerHost.Child = larger;
        LargerHost.Visibility = Visibility.Visible;
        Scroller.Visibility = Visibility.Collapsed;
        if (Motion)
        {
            larger.Opacity = 0;
            QuestMotion.Run(larger, null, null, 1, 180, QuestMotion.Out);
        }
        larger.CloseButton.Loaded += (_, _) => larger.CloseButton.Focus(FocusState.Programmatic);
        Study.Ui("picture.larger", ("quest", Details.Card.QuestId), ("file", frame.Frame.Picture.File), ("from", "questview"));
    }

    /// <summary>Closes the larger picture at once, the focus back on its picture where it still stands, else on the
    /// details' scroller (§7, §10); false when none was open.</summary>
    public bool CloseLarger(bool focus = true)
    {
        if (_larger is null)
            return false;
        var frame = _largerFrame;
        _larger = null;
        _largerFrame = null;
        LargerHost.Child = null;
        LargerHost.Visibility = Visibility.Collapsed;
        Scroller.Visibility = Visibility.Visible;
        var thumb = _slots.SelectMany(slot => Descendants<PictureFrameView>(slot)).FirstOrDefault(v => v.Frame.Picture == frame?.Picture)?.Thumb;
        if (!focus)
            return true;
        if (thumb is not null)
        {
            thumb.Focus(FocusState.Programmatic);
            // The scroller was collapsed, so the focus alone leaves a thumbnail below the fold out of sight.
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => thumb.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false }));
        }
        else
            Scroller.Focus(FocusState.Programmatic);
        return true;
    }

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

    /// <summary>The developer script's "quests picture n": the n-th picture shown in the details opened larger.</summary>
    internal bool OpenPicture(int n)
    {
        var frame = _slots.SelectMany(slot => Descendants<PictureFrameView>(slot)).Where(v => v.Thumb is not null).ElementAtOrDefault(n - 1);
        if (frame is null)
            return false;
        OpenLarger(frame);
        return true;
    }

    public QuestDetails Details { get; private set; } = null!;

    /// <summary>The quest stands as a row of the shown answer: its needs and gates are said there (§7).</summary>
    public bool InAnswer { get; private set; }

    public IReadOnlyList<QuestChipItem> Needs { get; private set; } = [];

    public IReadOnlyList<QuestChipItem> Opens { get; private set; } = [];

    /// <summary>A story chapter's parts, in order (§7); empty for any other quest.</summary>
    public IReadOnlyList<QuestPartItem> Parts { get; private set; } = [];

    /// <summary>What do I still need? or What does it open? at the details' head: the question and its quest.</summary>
    public event Action<QuestQuestion, string>? Asked;

    private void Take(QuestDetails details, bool inAnswer, IReadOnlySet<string>? chain)
    {
        Details = details;
        InAnswer = inAnswer;
        Needs = details.Needs.Select(n => new QuestChipItem(n, chain?.Contains(n.QuestId) == true)).ToList();
        Opens = details.Opens.Select(n => new QuestChipItem(n, chain?.Contains(n.QuestId) == true)).ToList();
        Parts = details.Parts.Select(p => new QuestPartItem(new QuestChipItem(p.Link, chain?.Contains(p.Link.QuestId) == true), p.Objectives, p.Unseen)).ToList();
    }

    /// <summary>The details' scroller: a new quest starts at its top, the same one keeps where it stood.</summary>
    public ScrollViewer Scroll => Scroller;

    /// <summary>A quest named in the details was chosen (a need or an unlock): its id.</summary>
    public event Action<string>? Chosen;

    /// <summary>The name was clicked: its quest card, held beside it.</summary>
    public event Action<FrameworkElement, string>? CardAsked;

    /// <summary>The same quest with what changed (its state, a tick, a mark, the answer): in place, where it stands.</summary>
    public void Show(QuestDetails details, bool inAnswer = false, IReadOnlySet<string>? chain = null)
    {
        Take(details, inAnswer, chain);
        Bindings.Update();
        ShowNotes();
    }

    private bool _widened;

    /// <summary>
    /// Widened into Quests' middle for a quest with no quest links (docs/QUESTVIEW.md §15, *The middle in Quests*): one
    /// column at most 900 DIP wide, centred, picture thumbnails in rows of up to three; else at most 720 from the left,
    /// two to a row.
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

    private void OnWebClick(object sender, RoutedEventArgs e)
    {
        Study.Ui("card.questview", ("quest", Details.Card.QuestId), ("from", "pane"));
        WebAsked?.Invoke(Details.Card.QuestId);
    }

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

    private void OnNameClick(object sender, RoutedEventArgs e) => CardAsked?.Invoke(NameButton, Details.Card.QuestId);

    private void OnWikiClick(object sender, RoutedEventArgs e) =>
        Study.Ui("wiki.open", ("quest", Details.Card.QuestId), ("name", Details.Card.Name), ("from", "questview"));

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

    /// <summary>A chip's name for a screen reader: the quest and its state.</summary>
    public static string ChipName(string text, QuestMark mark) => $"{text}, {QuestList.StateWord(mark)}";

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
        details.Card.Objectives.Count > 0 || details.Parts.Count > 0 || details.Unseen.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ShownIf(string? text) => string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    public Visibility ShownIfAny(IEnumerable? items) => items?.GetEnumerator().MoveNext() == true ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ShownIfNone(IEnumerable? items) => items?.GetEnumerator().MoveNext() == true ? Visibility.Collapsed : Visibility.Visible;

    // The wiki link comes out of tarkov.dev's data: only an https address on the wiki is one (Rules.OutsideLink).
    public Uri? WikiUri(string? link) => Rules.OutsideLink.Wiki(link);

    public Visibility ShownIfWiki(string? link) => Rules.OutsideLink.Wiki(link) is null ? Visibility.Collapsed : Visibility.Visible;
}
