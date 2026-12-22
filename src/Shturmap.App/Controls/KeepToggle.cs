using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Shturmap.App.Controls;

/// <summary>
/// The marker on a quest: marks it for the coming raid (in a colour of its own on the map, first in the rail) until it is
/// clicked again, the quest is done or the marks are taken off (docs/DESIGN.md, "Picks"; owner, 2026-12-22). It stands at
/// the right end of a quest's row, always, as high as the row: muted, ink on Raised under the pointer, in the mark's
/// colour once marked. A click on it is never also a click on the row. On a card it is framed like a button. In a row it takes
/// the keyboard's focus from the row (<see cref="QuestLineRow"/>); a screen reader has a toggle button.
/// </summary>
public sealed partial class KeepToggle : Grid
{
    public static readonly DependencyProperty QuestIdProperty = DependencyProperty.Register(
        nameof(QuestId), typeof(string), typeof(KeepToggle), new PropertyMetadata(null, (d, _) => ((KeepToggle)d).Update()));

    public static readonly DependencyProperty FramedProperty = DependencyProperty.Register(
        nameof(Framed), typeof(bool), typeof(KeepToggle), new PropertyMetadata(false, (d, _) => ((KeepToggle)d).Update()));

    public static readonly DependencyProperty QuestNameProperty = DependencyProperty.Register(
        nameof(QuestName), typeof(string), typeof(KeepToggle), new PropertyMetadata("", (d, _) => ((KeepToggle)d).Update()));

    private readonly MarkerGlyph _icon = new();
    // One tooltip for the marker's whole life, its words changed in place; giving ToolTipService a new tooltip at each
    // update ended the app in a raid
    // (2026-11-15: COMException E_FAIL from ToolTipService.SetToolTip, under Linked.Refocus).
    private readonly ToolTip _tip = new();
    private bool _over;

    public KeepToggle()
    {
        Width = 34;
        MinHeight = 28;
        UseSystemFocusVisuals = true;
        Children.Add(_icon);
        ToolTipService.SetToolTip(this, _tip);
        Loaded += (_, _) =>
        {
            Linked.PicksChanged += Update;
            Update();
        };
        Unloaded += (_, _) =>
        {
            Linked.PicksChanged -= Update;
        };
        PointerEntered += (_, _) =>
        {
            _over = true;
            Update();
        };
        PointerExited += (_, _) =>
        {
            _over = false;
            Update();
        };
        // Handled here, so the row under it doesn't also take the click as "keep the card".
        Tapped += (_, e) =>
        {
            e.Handled = true;
            Press();
        };
        DoubleTapped += (_, e) => e.Handled = true;
        LostFocus += (_, _) => IsTabStop = false;
        // Its tooltip in the language in use.
        SaidAgain.OnLanguage(this, Update);
    }

    public string? QuestId
    {
        get => (string?)GetValue(QuestIdProperty);
        set => SetValue(QuestIdProperty, value);
    }

    /// <summary>The quest's name, for a screen reader.</summary>
    public string QuestName
    {
        get => (string)GetValue(QuestNameProperty);
        set => SetValue(QuestNameProperty, value);
    }

    /// <summary>The keyboard's focus, from its row. A stop only meanwhile, so Tab goes from a row on to the next list.</summary>
    internal bool TakeFocus()
    {
        IsTabStop = true;
        return Focus(FocusState.Keyboard) || (IsTabStop = false);
    }

    /// <summary>Marks the quest or takes its mark off.</summary>
    internal void Press()
    {
        if (QuestId is { } quest)
            Linked.RequestKeep(quest, Framed ? "card" : "row");
    }

    /// <summary>In a frame like a button (on cards).</summary>
    public bool Framed
    {
        get => (bool)GetValue(FramedProperty);
        set => SetValue(FramedProperty, value);
    }

    private static readonly Brush Clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    private static Brush Resource(string key) => (Brush)Application.Current.Resources[key];

    private void Update()
    {
        var kept = Kept;
        AutomationProperties.SetName(this, kept ? ViewTexts.MarkedForRaidName(quest: QuestName) : ViewTexts.MarkForRaidName(quest: QuestName));
        _icon.Show(kept ? Linked.PickBrush(QuestId) : Resource(_over ? "InkBrush" : "MutedBrush"), kept);
        // Transparent, not without one: a panel without a ground isn't under the pointer.
        Background = _over && !Framed ? Resource("RaisedBrush") : Clear;
        if (Framed)
        {
            Width = 30;
            Height = 28;
            VerticalAlignment = VerticalAlignment.Top;
            BorderThickness = new Thickness(1);
            BorderBrush = kept ? Linked.PickBrush(QuestId) : Resource("LineBrush");
        }
        _tip.Content = kept ? ViewTexts.MarkOffRowTip : ViewTexts.MarkRowTip;
    }

    private bool Kept => QuestId is not null && Linked.Picks.Contains(QuestId);

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed partial class Peer(KeepToggle owner) : FrameworkElementAutomationPeer(owner), IToggleProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;

        protected override string GetClassNameCore() => nameof(KeepToggle);

        protected override object GetPatternCore(PatternInterface pattern) => pattern == PatternInterface.Toggle ? this : base.GetPatternCore(pattern);

        public ToggleState ToggleState => owner.Kept ? ToggleState.On : ToggleState.Off;

        public void Toggle() => owner.Press();
    }
}
