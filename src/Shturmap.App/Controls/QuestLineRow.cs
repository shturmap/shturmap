using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Shturmap.App.Rules;
using Windows.System;

namespace Shturmap.App.Controls;

/// <summary>
/// A quest's row in Plan's and a raid's lists, for the keyboard and a screen reader (docs/QUESTVIEW.md §15, *Keyboard and
/// focus*, *For Narrator*): its list is one Tab stop, Up and Down go through the rows, Right goes to the row's marker and Left
/// back, Enter or Space presses what has the focus. A row made again (a new distance) or moved (marked) keeps the focus.
/// </summary>
public sealed partial class QuestLineRow : Grid
{
    // What had the focus as its row went; the row that comes for the same quest takes it.
    private static (string Quest, bool Marker, DateTime At)? _lost;
    private static readonly TimeSpan Comes = TimeSpan.FromSeconds(1);

    // The rows standing now, the newest last.
    private static readonly List<QuestLineRow> Rows = [];

    public QuestLineRow()
    {
        IsTabStop = true;
        UseSystemFocusVisuals = true;
        KeyDown += OnKey;
        LostFocus += (_, e) =>
        {
            _lost = null;
            // Still in its list: the focus went elsewhere by itself.
            if (Linked.GetQuest(this) is not { } quest || IsLoaded && Neighbours() is not null)
                return;
            var marker = e.OriginalSource is KeepToggle;
            // Its new row may stand already: XAML says the focus went only after the lists are laid out.
            if (Rows.LastOrDefault(r => r != this && Linked.GetQuest(r) == quest) is not { } now || !now.FocusOn(marker))
                _lost = (quest, marker, DateTime.Now);
        };
        Loaded += (_, _) =>
        {
            Rows.Add(this);
            Linked.ShownChanged += SayStatus;
            Linked.PicksChanged += SayStatus;
            SayStatus();
            if (_lost is not { } lost || lost.Quest != Linked.GetQuest(this))
                return;
            _lost = null;
            if (DateTime.Now - lost.At < Comes)
                FocusOn(lost.Marker);
        };
        Unloaded += (_, _) =>
        {
            Rows.Remove(this);
            Linked.ShownChanged -= SayStatus;
            Linked.PicksChanged -= SayStatus;
        };
    }

    /// <summary>The marker at its right end.</summary>
    private KeepToggle? Marker => Children.OfType<KeepToggle>().FirstOrDefault();

    /// <summary>The focus onto the row, or its marker.</summary>
    public bool FocusOn(bool marker) => marker ? Marker?.TakeFocus() == true : Focus(FocusState.Keyboard);

    private void OnKey(object sender, KeyRoutedEventArgs e)
    {
        // Held down, Enter and Space press once.
        if (RowKeys.Of((int)e.Key, OnMarker) != RowKey.Press || !e.KeyStatus.WasKeyDown)
            e.Handled = Press(e.Key);
        else
            e.Handled = true;
    }

    private bool OnMarker => XamlRoot is { } root && ReferenceEquals(FocusManager.GetFocusedElement(root), Marker);

    /// <summary>A key on the row or its marker; false where it isn't theirs.</summary>
    internal bool Press(VirtualKey key)
    {
        var onMarker = OnMarker;
        switch (RowKeys.Of((int)key, onMarker))
        {
            case RowKey.Up:
                Go(-1);
                return true;
            case RowKey.Down:
                Go(1);
                return true;
            case RowKey.Marker:
                return FocusOn(marker: true);
            case RowKey.Row:
                return FocusOn(marker: false);
            case RowKey.Press when onMarker:
                Marker!.Press();
                return true;
            case RowKey.Press:
                Linked.Press(this);
                return true;
            default:
                return false;
        }
    }

    private void Go(int by)
    {
        if (Neighbours() is not { } rows)
            return;
        var to = rows.IndexOf(this) + by;
        if (to >= 0 && to < rows.Count)
            rows[to].FocusOn(marker: false);
    }

    // The rows of its list, itself among them; null once it is out of it.
    private List<QuestLineRow>? Neighbours()
    {
        if (VisualTreeHelper.GetParent(this) is not { } item || VisualTreeHelper.GetParent(item) is not Panel panel)
            return null;
        return panel.Children.Where(c => VisualTreeHelper.GetChildrenCount(c) > 0).Select(c => VisualTreeHelper.GetChild(c, 0)).OfType<QuestLineRow>().ToList();
    }

    private void SayStatus()
    {
        var quest = Linked.GetQuest(this);
        AutomationProperties.SetItemStatus(this, RowKeys.Spoken(quest is not null && quest == Linked.ShownQuest ? ViewTexts.QuestsShown : "",
            quest is not null && Linked.Picks.Contains(quest) ? ViewTexts.MarkedForRaid : ""));
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed partial class Peer(QuestLineRow owner) : FrameworkElementAutomationPeer(owner), IInvokeProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

        protected override string GetClassNameCore() => nameof(QuestLineRow);

        protected override object GetPatternCore(PatternInterface pattern) => pattern == PatternInterface.Invoke ? this : base.GetPatternCore(pattern);

        public void Invoke() => Linked.Press(owner);
    }
}
