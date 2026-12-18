using System.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>
/// The chosen quest's details out of a raid (docs/QUESTVIEW.md §7): its head with the state and where it came from, what
/// it needs, its objectives, what to bring, what it unlocks and its wiki page. Without the raid brief (§9), pictures (§10)
/// and the sources line (§11), which come later. The name opens the quest card, which stays the place for ticks and notes.
/// </summary>
public sealed partial class QuestDetailsPane : UserControl
{
    public QuestDetailsPane(QuestDetails details)
    {
        Details = details;
        InitializeComponent();
    }

    public QuestDetails Details { get; private set; }

    /// <summary>The details' scroller: a new quest starts at its top, the same one keeps where it stood.</summary>
    public ScrollViewer Scroll => Scroller;

    /// <summary>A quest named in the details was chosen (a need or an unlock): its id.</summary>
    public event Action<string>? Chosen;

    /// <summary>The name was clicked: its quest card, held beside it.</summary>
    public event Action<FrameworkElement, string>? CardAsked;

    /// <summary>The same quest with what changed (its state, a tick, a mark): in place, where it stands.</summary>
    public void Show(QuestDetails details)
    {
        Details = details;
        Bindings.Update();
    }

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
