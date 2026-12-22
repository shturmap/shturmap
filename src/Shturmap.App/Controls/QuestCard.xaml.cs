using System.Collections;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Shturmap.Core.Planning;
using Shturmap.Map;
using Shturmap.Session;
using Windows.UI.Core;

namespace Shturmap.App.Controls;

/// <summary>A note as its card lists it: when it was written ("1 Jan 15:40"), its words, and its × on a held card.</summary>
public sealed record NoteRow(string Id, string Stamp, string Text, Visibility Delete);

/// <summary>What a quest card shows beyond its view, from the quest's details (docs/QUESTVIEW.md §15, *Its content*): the
/// details (NEEDS, the trader unlocks), the raid brief, the pictures, and whether the
/// questions are offered (out of a raid).</summary>
public sealed record QuestCardDetails(QuestDetails? Details, Shturmap.Data.Wiki.RaidBrief? Brief, PictureShelf Shelf, bool Questions);

/// <summary>The quest card (docs/DESIGN.md §4, "Quest cards"): the same card on hover, held and nested; the preview size of
/// the quest details element (docs/QUESTVIEW.md §15), with the details' content in their order.</summary>
public sealed partial class QuestCard : UserControl, ICard
{
    public QuestCard(QuestCardView view)
    {
        InitializeComponent();
        // No longer than the session keeps: it would cut the rest (QuestNotes).
        NoteField.MaxLength = QuestNotes.MaxLength;
        Key = new CardKey.Quest(view.QuestId);
        Show(view);
        SetMode(CardMode.Hover);
    }

    /// <summary>A note was written in the card's field: the quest and the words, for the session to add.</summary>
    public event Action<string, string>? NoteAdded;

    /// <summary>A note's × was clicked: its id, for the session to delete.</summary>
    public event Action<string>? NoteDeleted;

    public CardKey Key { get; }

    public string Title => View.OwnWords.Length > 0 ? $"Story ({View.Objectives.Count})" : View.Name;

    public QuestCardView View { get; private set; } = null!;

    public CardMode Mode { get; private set; } = CardMode.Hover;

    public void Show(QuestCardView view)
    {
        // The rows on screen stay where they say the same (RowLists), as the rail's do: a snapshot built every row anew.
        View = View is not { } shown ? view : view with
        {
            Objectives = Rules.RowLists.Keep(shown.Objectives, view.Objectives, CardObjective.Same),
            Needs = Rules.RowLists.Keep(shown.Needs, view.Needs, CardNeed.Same),
            Unlocks = Rules.RowLists.Keep(shown.Unlocks, view.Unlocks),
        };
        Bindings.Update();
        ShowNotes();
        ViewLink.Visibility = OffersView?.Invoke() == true ? Visibility.Visible : Visibility.Collapsed;
        ShowDetails(_details);
    }

    private QuestCardDetails? _details;

    // The objectives' picture slots as their rows are made; filled again when the pictures change.
    private readonly List<StackPanel> _slots = [];

    /// <summary>The details' content beside the view's (§15): the questions, the brief, NEEDS, the pictures, the trader
    /// unlocks; made again only where it changed.</summary>
    public void ShowDetails(QuestCardDetails? details)
    {
        var before = _details;
        _details = details;
        var d = details?.Details;
        Questions.Visibility = details?.Questions == true ? Visibility.Visible : Visibility.Collapsed;
        ObjectivesHead.Visibility = details is not null && View.Objectives.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!Equals(before?.Brief, details?.Brief) || BriefHost.Child is null != details?.Brief is null)
        {
            BriefHost.Child = details?.Brief is { } brief ? new BriefView(brief, inRaid: false, compact: false) : null;
            BriefHost.Visibility = details?.Brief is null ? Visibility.Collapsed : Visibility.Visible;
        }
        NeedsSection.Visibility = d is null ? Visibility.Collapsed : Visibility.Visible;
        if (d is not null && !(before?.Details is { } was && was.Needs.SequenceEqual(d.Needs)))
        {
            NeedChips.Children.Clear();
            foreach (var link in d.Needs)
                NeedChips.Children.Add(NeedChip(link));
        }
        NeedChips.Visibility = d?.Needs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NeedsNone.Visibility = d?.Needs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NeedsLevel.Text = d?.NeedsLevel ?? "";
        NeedsLevel.Visibility = string.IsNullOrEmpty(d?.NeedsLevel) ? Visibility.Collapsed : Visibility.Visible;
        // UNLOCKS: with the details always, "No further quests." where none follows, then the trader unlocks; without them,
        // as today, only where it opens quests.
        UnlocksSection.Visibility = d is not null || View.Unlocks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NoFurther.Visibility = d is not null && View.Unlocks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!(before?.Details is { } had && d is not null && had.TraderUnlocks.SequenceEqual(d.TraderUnlocks)))
        {
            TraderUnlocks.Children.Clear();
            foreach (var unlock in d?.TraderUnlocks ?? [])
                TraderUnlocks.Children.Add(TraderUnlock(unlock));
        }
        if (!SameShelf(before?.Shelf, details?.Shelf))
        {
            _slots.RemoveAll(slot => !slot.IsLoaded);
            foreach (var slot in _slots)
                Fill(slot);
        }
    }

    private static bool SameShelf(PictureShelf? a, PictureShelf? b) =>
        ReferenceEquals(a, b) || (a is not null && b is not null && a.OfflineLine == b.OfflineLine && a.Sets.Count == b.Sets.Count
            && a.Sets.Zip(b.Sets).All(p => p.First.Set == p.Second.Set && p.First.Frames.SequenceEqual(p.Second.Frames)));

    private void OnPicturesSlotLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not StackPanel slot || _slots.Contains(slot))
            return;
        _slots.Add(slot);
        Fill(slot);
    }

    // The objective's pictures as small thumbnails, two to a row; nothing where it has none.
    private void Fill(StackPanel slot)
    {
        slot.Children.Clear();
        if (slot.Tag is string objective && _details?.Shelf is { } shelf)
            foreach (var set in shelf.Sets.Where(set => set.Set.Objective == objective))
            {
                var frames = set.Frames.Select(f =>
                {
                    var view = new PictureFrameView(f, inRaid: true, motion: false);
                    view.Opened += v => PicturesAsked?.Invoke(View.QuestId, v.Frame.Picture, v.Thumb!);
                    return view;
                });
                slot.Children.Add(new PictureRows(frames));
            }
        slot.Margin = slot.Children.Count > 0 ? new Thickness(0, 6, 0, 2) : new Thickness(0);
    }

    // A quest it needs, as the details' chip: its type glyph, name and state mark on Raised in a LineStrong frame; pointing
    // at it opens its card beside this one, as the card's other quests do.
    private static FrameworkElement NeedChip(QuestLink link)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(new KindGlyph { Kind = link.Kind, Brush = QuestDetailsPane.GlyphBrush(link.Mark), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = link.Text, FontSize = 13, Foreground = QuestDetailsPane.NameBrush(link.Mark), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
        if (QuestDetailsPane.StateMark(link.Mark) is UIElement mark)
            row.Children.Add(mark);
        var chip = new Border
        {
            MinHeight = 26, Padding = new Thickness(8, 2, 8, 2), Background = (Brush)Application.Current.Resources["RaisedBrush"],
            BorderBrush = (Brush)Application.Current.Resources["LineStrongBrush"], BorderThickness = new Thickness(1), Child = row,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(chip, QuestDetailsPane.ChipName(link.Text, link.Mark));
        if (link.Known)
            Linked.SetQuest(chip, link.QuestId);
        return chip;
    }

    // A trader sale or barter its completion opens: the item's picture, its name and the offer, as in the details.
    private static FrameworkElement TraderUnlock(QuestUnlock unlock)
    {
        var grid = new Grid { ColumnSpacing = 10, Margin = new Thickness(-4, 1, -4, 1), Padding = new Thickness(4, 3, 4, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new Picture { ItemId = unlock.ItemId, PictureId = unlock.PictureId, Size = 30 });
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = unlock.ItemName, TextWrapping = TextWrapping.Wrap });
        words.Children.Add(new TextBlock { Text = unlock.Offer, FontSize = 12, Foreground = (Brush)Application.Current.Resources["MutedBrush"], TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(words, 1);
        grid.Children.Add(words);
        Linked.SetItem(grid, unlock.ItemId);
        return grid;
    }

    /// <summary>What do I still need? or What does it open? on a card: the question and its quest.</summary>
    public static event Action<QuestQuestion, string>? Asked;

    /// <summary>A picture thumbnail on a card clicked or Enter on it (docs/QUESTVIEW.md §16): its quest, the picture to
    /// start at and the thumbnail, for the focus to come back to.</summary>
    public static event Action<string, Shturmap.Data.Wiki.QuestPicture, Button>? PicturesAsked;

    private void OnAskNeeds(object sender, RoutedEventArgs e) => Asked?.Invoke(QuestQuestion.Needs, View.QuestId);

    private void OnAskOpens(object sender, RoutedEventArgs e) => Asked?.Invoke(QuestQuestion.Opens, View.QuestId);

    /// <summary>Whether the cards offer "In the quest web →" now: out of a raid (docs/QUESTVIEW.md §2).</summary>
    public static Func<bool>? OffersView { get; set; }

    /// <summary>A card's "In the quest web →" was clicked: its quest, for the window to show in the quest view.</summary>
    public static event Action<string>? ViewAsked;

    private void OnViewClick(object sender, RoutedEventArgs e)
    {
        Study.Ui("card.questview", ("quest", View.QuestId));
        ViewAsked?.Invoke(View.QuestId);
    }

    public void SetMode(CardMode mode)
    {
        Mode = mode;
        // Solid either way (owner, 2026-11-01); held, framed in amber.
        Frame.BorderBrush = (Brush)Application.Current.Resources[mode == CardMode.Held ? "AmberBrush" : "LineStrongBrush"];
        ShowNotes();
    }

    private void OnWikiClick(object sender, RoutedEventArgs e) => Study.Ui("wiki.open", ("quest", View.QuestId), ("objectives", View.Objectives.Count));

    // ---- notes (owner, 2026-10-15; docs/DESIGN.md §4, "Quest cards", Notes) ----

    private IReadOnlyList<QuestNote>? _shownNotes;
    private bool _shownHeld;

    // NOTES: the list on any card with notes; the field and the × only on a held card, so a hover card without notes
    // has no section. The rows are made again only when the notes or the mode change (the session hands the same list
    // until a note is added or deleted), not at every snapshot under the pointer. The field is never made again: what
    // is typed in it, and its focus, stay while the card follows the session.
    private void ShowNotes()
    {
        var notes = View.Notes;
        var held = Mode == CardMode.Held;
        NotesSection.Visibility = held || notes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NoteField.Visibility = held ? Visibility.Visible : Visibility.Collapsed;
        if (_shownNotes is not null && held == _shownHeld && (ReferenceEquals(notes, _shownNotes) || notes.Count + _shownNotes.Count == 0))
            return;
        var added = _shownNotes is not null && notes.Count > _shownNotes.Count;
        _shownNotes = notes;
        _shownHeld = held;
        NoteRows.ItemsSource = notes
            .Select(n => new NoteRow(n.Id, QuestCards.NoteStamp(n.At), n.Text, held ? Visibility.Visible : Visibility.Collapsed))
            .ToList();
        // The new note pushes the field down: in a card that scrolls, it is brought back into view.
        if (added && NoteField.FocusState != FocusState.Unfocused)
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => NoteField.StartBringIntoView());
    }

    // Enter adds the note and empties the field, Shift+Enter breaks the line (the box takes it), Esc clears the field.
    // Before the box takes the key; the window's shortcuts leave every key to a box with the focus (MainWindow.TypingText).
    private void OnNoteKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            NoteField.Text = "";
            e.Handled = true;
        }
        else if (e.Key == Windows.System.VirtualKey.Enter
                 && !InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down))
        {
            e.Handled = true;
            // Only words make a note (the session would refuse the rest too).
            if (string.IsNullOrWhiteSpace(NoteField.Text))
                return;
            NoteAdded?.Invoke(View.QuestId, NoteField.Text);
            NoteField.Text = "";
        }
    }

    private void OnNoteDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: NoteRow row })
            NoteDeleted?.Invoke(row.Id);
    }

    // ---- x:Bind helpers ----

    public string? PortraitGlyph(bool story) => story ? "\uE736" : null;

    public static Visibility ShownIf(string? text) => string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>A hand-over mark's tooltip: "Hand over ×3 to Therapist after the raid"; empty without one.</summary>
    public static string HandoverTip(string handover) => handover.Length > 0 ? AppTexts.HandoverAfterRaid(handover: handover) : "";

    public static Visibility ShownIfTrue(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

    // A BRING row's mark just arrived: its gold overlay fades to ink, the row flashes (Controls.Glow).
    private void OnGlowLoaded(object sender, RoutedEventArgs e) => Glow.OnLoaded(sender, e);

    /// <summary>An objective's text: muted once it is ticked as done.</summary>
    public static Brush TextBrush(bool done) => (Brush)Application.Current.Resources[done ? "MutedBrush" : "InkBrush"];

    /// <summary>An objective's type glyph: muted once it is ticked as done (grey means done, on the map too).</summary>
    public static Brush GlyphBrush(bool done) => (Brush)Application.Current.Resources[done ? "MutedBrush" : "AmberBrush"];

    /// <summary>
    /// The state line's colour: the accent while the quest is active, muted for every other state. It was green,
    /// which on the map and in the rail is a PMC extract (one colour, one meaning; the review of 2026-10-04, B2).
    /// </summary>
    public Brush StatusBrush(Shturmap.Core.Quests.QuestState state) =>
        (Brush)Application.Current.Resources[state == Shturmap.Core.Quests.QuestState.Active ? "AmberBrush" : "MutedBrush"];

    public Visibility Shown(string? text) => ShownIf(text);

    public Visibility ShownIfAny(IEnumerable? items) => items?.GetEnumerator().MoveNext() == true ? Visibility.Visible : Visibility.Collapsed;

    public static string NeedGlyph(RequirementKind kind) => kind == RequirementKind.Key ? Glyphs.Key : Glyphs.Bring;

    // The wiki link comes out of tarkov.dev's data: only an https address on the wiki is one (Rules.OutsideLink).
    public Uri? WikiUri(string? link) => Rules.OutsideLink.Wiki(link);

    public Visibility ShownIfWiki(string? link) => Rules.OutsideLink.Wiki(link) is null ? Visibility.Collapsed : Visibility.Visible;
}
