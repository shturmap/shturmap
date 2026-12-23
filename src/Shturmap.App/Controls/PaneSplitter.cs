using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.App.Rules;

namespace Shturmap.App.Controls;

/// <summary>
/// The splitter between the middle and the quest pane (docs/QUESTVIEW.md §15, *The splitter*): 6 DIP wide on
/// <c>Rail</c>, a 1 DIP <c>Line</c> rule at its left and a 2 × 44 DIP <c>LineStrong</c> grip at its middle, <c>Amber</c>
/// under the pointer and while dragged, Windows' left-right size pointer. Dragging sets the pane's width; a Tab stop named
/// <c>Quest details width</c>, Left and Right by 16 DIP, Home and End to the least and the most, a double-click back to
/// 440 (<see cref="PaneWidth"/>).
/// </summary>
public sealed class PaneSplitter : ContentControl
{
    private readonly Rectangle _grip;
    private bool _over;
    private (double X, double Width)? _drag;

    public PaneSplitter()
    {
        Width = 6;
        IsTabStop = true;
        UseSystemFocusVisuals = true;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        _grip = new Rectangle { Width = 2, Height = 44, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Content = new Border
        {
            Background = Res("RailBrush"),
            BorderBrush = Res("LineBrush"),
            BorderThickness = new Thickness(1, 0, 0, 0),
            Child = _grip,
        };
        Paint();
        Say();
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
        PointerEntered += (_, _) => { _over = true; Paint(); };
        PointerExited += (_, _) => { _over = false; Paint(); };
        PointerPressed += OnPressed;
        PointerMoved += OnMoved;
        PointerReleased += OnReleased;
        PointerCaptureLost += (_, _) => End();
        DoubleTapped += (_, e) =>
        {
            e.Handled = true;
            Resized?.Invoke(PaneWidth.First, true);
        };
        KeyDown += OnKeyDown;
    }

    /// <summary>The pane's width as shown now and the room right of the rail it is clamped to.</summary>
    public Func<(double Width, double Room)>? Measure { get; set; }

    /// <summary>The width the player asked for, already clamped to the room; final at the drag's end, a key or a
    /// double-click (the width to keep), not while dragging.</summary>
    public event Action<double, bool>? Resized;

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>Its name, in the language in use.</summary>
    public void Say() => AutomationProperties.SetName(this, ViewTexts.PaneWidthName);

    private void Paint() => _grip.Fill = Res(_over || _drag is not null ? "AmberBrush" : "LineStrongBrush");

    private double RootX(PointerRoutedEventArgs e) => e.GetCurrentPoint(XamlRoot?.Content as UIElement).Position.X;

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        if (Measure is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        _drag = (RootX(e), Measure().Width);
        CapturePointer(e.Pointer);
        Paint();
        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_drag is not { } drag || Measure is null)
            return;
        Resized?.Invoke(PaneWidth.Dragged(drag.Width, RootX(e) - drag.X, Measure().Room), false);
        e.Handled = true;
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_drag is not { } drag || Measure is null)
            return;
        var width = PaneWidth.Dragged(drag.Width, RootX(e) - drag.X, Measure().Room);
        ReleasePointerCapture(e.Pointer);
        End();
        Resized?.Invoke(width, true);
        e.Handled = true;
    }

    private void End()
    {
        _drag = null;
        Paint();
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (Measure is null)
            return;
        var (width, room) = Measure();
        if (PaneWidth.ByKey(width, room, (int)e.Key) is not { } to)
            return;
        e.Handled = true;
        Resized?.Invoke(to, true);
    }
}
