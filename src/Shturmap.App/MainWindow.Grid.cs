using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Shturmap.App.Controls;
using Shturmap.Map;
using Shturmap.Session;

namespace Shturmap.App;

// The squad grid on the map (owner, 2026-10-26, from a panel of five: E; docs/DESIGN.md §4, "Map drawing", *The grid*):
// settings' one tick, on unless unticked, and the map's own controls stepping inside its strips while it shows (the
// buttons and the floor list, the notes, the wiki link and the credit, the replay's band), so no letter or number of the
// strips lies under a control. The renderer keeps what it draws itself inside them (the scale bar, the edge badge, the
// chevrons), frames every view inside them (Camera.Inset) and keeps its names and the squares' references off the
// controls (ControlsOverMap).
public sealed partial class MainWindow
{
    private bool _gridLoaded;

    // How far from the map's left edge the notes keep clear (DIP): 0 but for What's New's grid-pointer preview.
    private double _notesClearOf;

    // How far from the map's right edge, past its margin, the notes keep clear (DIP): 0 but while the column of buttons and
    // floors reaches up to them (NotesClearOfControls).
    private double _notesClearRight;

    // It comes back as the player left it: on at first.
    private void LoadGridOnce()
    {
        if (_gridLoaded)
            return;
        _gridLoaded = true;
        ShowGrid(MapGrid.Parse(_session.GetSetting(MapGrid.Setting)));
    }

    public string MapGridNote => AppTexts.SettingsMapGridNote;

    private void OnMapGridClick(object sender, RoutedEventArgs e)
    {
        var on = !ViewModel.MapGrid;
        _session.SetSetting(MapGrid.Setting, MapGrid.Format(on));
        Study.Ui("settings.mapGrid", ("on", on));
        ShowGrid(on);
    }

    private void ShowGrid(bool on)
    {
        ViewModel.MapGrid = on;
        Map.ShowGrid = on;
        // The sheet's credit line names the grid drawn.
        ViewModel.Attribution = AttributionFor(_previewMap ?? _snapshot?.Definition);
        PlaceInsideGrid();
    }

    /// <summary>The room the grid's strips take at the map's edges (DIP): the renderer's strips at the text size; none
    /// without the grid.</summary>
    private Thickness GridStrips => Map.ShowGrid
        ? new Thickness(MapRenderer.GridStripWide * TextScale.Effective, MapRenderer.GridStripHigh * TextScale.Effective,
            MapRenderer.GridStripWide * TextScale.Effective, MapRenderer.GridStripHigh * TextScale.Effective)
        : new Thickness(0);

    // The margins of MainWindow.xaml, each grown by the strip on its side while the grid shows: the notes at the top
    // centre, the buttons and the floor list at the lower right, the wiki link and the credit at the lower left, the replay's
    // band at the foot (clear of the buttons, over neither the link nor the credit). Looked at again when the setting or the
    // text size changes.
    private void PlaceInsideGrid()
    {
        var strips = GridStrips;
        // While What's New previews the grid under the pointer, the notes stand right of the readout at the top left, so
        // YOU and POINTER are drawn as the feature draws them (MainWindow.WhatsNewPreviews, NotesClearOfReadout).
        MapNotes.Margin = _questsChosen ? QuestNotesMargin() : _notesAtDeskFoot ? MapNotes.Margin
            : new Thickness(Math.Max(16 + strips.Left, _notesClearOf), 16 + strips.Top, 16 + strips.Right + _notesClearRight, 16);
        MapControls.Margin = new Thickness(16, 16, 16 + strips.Right, 16 + strips.Bottom);
        // Under the top strip and left of the right one; flush in the corner without the grid (docs/QUESTVIEW.md §8).
        QuestDetailsButton.Margin = new Thickness(0, strips.Top, strips.Right, 0);
        MapFoot.Margin = new Thickness(16 + strips.Left, 0, (MapControls.Orientation == Orientation.Horizontal ? MapControls.ActualWidth + 28 : 64) + strips.Right,
            10 + strips.Bottom);
        ReplayBand.Margin = new Thickness(strips.Left, 0, 68 + strips.Right, 46 + strips.Bottom);
        if (TourOpen)
            PlaceTour();
        // Where they now stand, after the layout pass, and the notes' plates with them.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, ControlsOverMap);
        PlateOverMapSoon();
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, PlaceHalloweenDeco);
    }

    // Watched for the map's drawing: as they change their size, show or go, and as the map changes its own.
    private void InstallControlsOverMap()
    {
        MapFoot.SizeChanged += (_, _) => ControlsOverMap();
        MapControls.SizeChanged += (_, _) => ControlsOverMap();
        Map.SizeChanged += (_, _) => ControlsOverMap();
        MapFoot.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => ControlsOverMap());
        MapControls.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => ControlsOverMap());
        MapNotes.SizeChanged += (_, _) => NotesClearOfControls();
        MapControls.SizeChanged += (_, _) => NotesClearOfControls();
        // The link and the credit keep clear of the floors beside the buttons (ArrangePlanPane).
        MapControls.SizeChanged += (_, _) =>
        {
            if (MapControls.Orientation == Orientation.Horizontal)
                PlaceInsideGrid();
        };
        Map.SizeChanged += (_, _) => NotesClearOfControls();
    }

    // A short map lifts the column of buttons and floors at its right up to the notices; they then stand left of it, not
    // over it (UI QA pass of 0.9.0-beta.1, F4: at 900×560 with a quest pinned the first fix's notice lay over two floors;
    // DESIGN.md §4, "Screen anatomy"). With room, they keep the top centre. The quest view places its notes itself.
    private void NotesClearOfControls()
    {
        if (_stopped || _questsChosen || MapNotes.Parent is not FrameworkElement room)
            return;
        // Where they stand, not where the margins say: the map's panel holds the stacked pane's row too.
        var columnTop = MapControls.TransformToVisual(room).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
        var notesFoot = MapNotes.TransformToVisual(room).TransformPoint(new Windows.Foundation.Point(0, 0)).Y + MapNotes.ActualHeight;
        var meet = MapControls.Visibility == Visibility.Visible && MapControls.ActualHeight >= 1 && MapNotes.ActualHeight >= 1
            && columnTop < notesFoot + 8;
        var clear = meet ? MapControls.ActualWidth + 8 : 0;
        if (Math.Abs(clear - _notesClearRight) < 0.5)
            return;
        _notesClearRight = clear;
        PlaceInsideGrid();
    }

    // The map's own controls over the map while the grid shows, for its drawing: its names and labels keep off the WIKI MAP
    // link with the credit, the buttons and the floor list, and the squares' references are left out under them (UI QA pass
    // of the squad grid, 2026-10-26, F2: inside the strips the credit ran over "Transit to Interchange" and the link stood
    // over "A9"; MapView.ControlsOver). Without the grid, none: everything stands where it did.
    private void ControlsOverMap()
    {
        if (_stopped)
            return;
        var over = new List<Windows.Foundation.Rect>();
        if (Map.ShowGrid)
        {
            Windows.Foundation.Rect Of(FrameworkElement control) =>
                control.TransformToVisual(Map).TransformBounds(new Windows.Foundation.Rect(0, 0, control.ActualWidth, control.ActualHeight));
            bool Shows(FrameworkElement control) => control.Visibility == Visibility.Visible && control.ActualWidth >= 1 && control.ActualHeight >= 1;
            // The link and the credit each on its own: right of the link, above the credit, a name may stand.
            if (MapFoot.Visibility == Visibility.Visible)
                over.AddRange(MapFoot.Children.OfType<FrameworkElement>().Where(Shows).Select(Of));
            // Each of the column's parts on its own: the floor list is wider than the buttons. Stepped aside (a cue, a plate,
            // the crash question) it keeps its place unseen, so it counts all the same (ShowFloors).
            if (MapControls.Visibility == Visibility.Visible)
                over.AddRange(MapControls.Children.Concat(MapButtons.Children).Where(c => c != MapButtons).OfType<FrameworkElement>().Where(Shows).Select(Of));
        }
        if (!over.SequenceEqual(Map.ControlsOver))
            Map.ControlsOver = over;
    }
}
