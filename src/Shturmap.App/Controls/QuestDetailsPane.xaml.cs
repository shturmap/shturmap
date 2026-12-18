using System.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>A quest named in the details, as its chip shows it: on an answer's longest remaining chain, its frame Amber.</summary>
public sealed record QuestChipItem(QuestLink Link, bool OnChain);

/// <summary>
/// The chosen quest's details out of a raid (docs/QUESTVIEW.md §7): its head with the state and where it came from, its
/// questions, what it needs, its objectives, what to bring, what it unlocks and its wiki page. Without the raid brief (§9),
/// pictures (§10) and the sources line (§11), which come later. The name opens the quest card, which stays the place for
/// ticks and notes.
/// </summary>
public sealed partial class QuestDetailsPane : UserControl
{
    public QuestDetailsPane(QuestDetails details, bool inAnswer = false, IReadOnlySet<string>? chain = null)
    {
        Take(details, inAnswer, chain);
        InitializeComponent();
    }

    public QuestDetails Details { get; private set; } = null!;

    /// <summary>The quest stands as a row of the shown answer: its needs and gates are said there (§7).</summary>
    public bool InAnswer { get; private set; }

    public IReadOnlyList<QuestChipItem> Needs { get; private set; } = [];

    public IReadOnlyList<QuestChipItem> Opens { get; private set; } = [];

    /// <summary>What do I still need? or What does it open? at the details' head: the question and its quest.</summary>
    public event Action<QuestQuestion, string>? Asked;

    private void Take(QuestDetails details, bool inAnswer, IReadOnlySet<string>? chain)
    {
        Details = details;
        InAnswer = inAnswer;
        Needs = details.Needs.Select(n => new QuestChipItem(n, chain?.Contains(n.QuestId) == true)).ToList();
        Opens = details.Opens.Select(n => new QuestChipItem(n, chain?.Contains(n.QuestId) == true)).ToList();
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

    public Visibility ShownIf(string? text) => string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    public Visibility ShownIfAny(IEnumerable? items) => items?.GetEnumerator().MoveNext() == true ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ShownIfNone(IEnumerable? items) => items?.GetEnumerator().MoveNext() == true ? Visibility.Collapsed : Visibility.Visible;

    // The wiki link comes out of tarkov.dev's data: only an https address on the wiki is one (Rules.OutsideLink).
    public Uri? WikiUri(string? link) => Rules.OutsideLink.Wiki(link);

    public Visibility ShownIfWiki(string? link) => Rules.OutsideLink.Wiki(link) is null ? Visibility.Collapsed : Visibility.Visible;
}
