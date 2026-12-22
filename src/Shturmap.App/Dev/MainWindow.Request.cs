#if DEVTOOLS
using System.ComponentModel;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Shturmap.App.Rules;
using Shturmap.Map;
using Shturmap.Session;
using Shturmap.Session.Dev;
using SkiaSharp;

namespace Shturmap.App;

// F11 in a developer build (docs/DESIGN.md §8, "Developer aids", *Requests*): what the window shows at the key press, as
// Shturmap draws it itself (never the screen), with its state, and the developer's words, into a folder of their own for a
// coding agent. A key of the window's own, while it has the focus.
public sealed partial class MainWindow
{
    // The dialog's parts while it is up; null otherwise.
    private sealed record RequestDialog(DevRequest Request, Popup Popup, Grid Layer, TextBox Words, Button Save, TextBlock Problem, Control? Before);

    private RequestDialog? _devRequest;
    private bool _devRequestTaking;
    private Action? _devRequestNoticeOver;

    // In any state of the window, a field with the focus, the tour and the Report dialog included: F11 is no text, and what
    // stands there is what a request may be about.
    private void AddRequestShortcut()
    {
        var key = new KeyboardAccelerator { Key = Windows.System.VirtualKey.F11 };
        key.Invoked += async (_, e) =>
        {
            e.Handled = true;
            await DevTakeRequestAsync();
        };
        Content.KeyboardAccelerators.Add(key);
    }

    private async Task DevTakeRequestAsync()
    {
        if (_devRequest is not null || _devRequestTaking)
            return;
        _devRequestTaking = true;
        try
        {
            var at = DateTime.Now;
            // The state first: the picture's frames take a moment.
            var state = DevRequestState(at);
            ShowRequestDialog(new DevRequest(at, await DevPictureAsync(), state));
        }
        catch (Exception e)
        {
            AppLog.Error("Developer view: taking a request's picture failed", e);
            ShowNotice("The picture for a request couldn't be taken. The app log says why.");
        }
        finally
        {
            _devRequestTaking = false;
        }
    }

    private System.Text.Json.Nodes.JsonObject DevRequestState(DateTime at)
    {
        var s = Volatile.Read(ref _snapshot) ?? new SessionSnapshot();
        var root = (FrameworkElement)Content;
        var chapters = s.Data is { } data && _questsChosen
            ? _questOpenChapters.Select(id => data.Tasks.GetValueOrDefault(id)?.Name).OfType<string>().Order(StringComparer.Ordinal).Select(name => $"{name} in the list")
            : [];
        // Plan's pane may be hidden with its quest kept.
        var paneShown = _questsChosen || PlanPaneShown;
        var details = paneShown ? _questDetails : null;
        var view = new DevRequestView
        {
            View = State.ToString(),
            Floor = _shownFloor >= 0 && _shownFloor < _floors.Count && _floors[_shownFloor] is { } floor ? floor.Name : AppTexts.MapFloorGround,
            Zoom = Map.View.Zoom,
            Quest = paneShown ? PaneQuest : null,
            Details = details?.Details,
            Expanded = [.. details?.DevUnfolded() ?? [], .. chapters],
            Pane = DevPaneNow(),
            Quests = DevQuestsNow(),
            Cards = DevCards(),
            Lit = Controls.Linked.DevLit(),
            Raid = string.Join(" · ", new[] { ViewModel.RaidText, ViewModel.RaidClock?.Text }.Where(t => !string.IsNullOrEmpty(t))),
            Window = FormattableString.Invariant($"{root.ActualWidth:0}×{root.ActualHeight:0} DIP at ×{Content.XamlRoot.RasterizationScale:0.##}"),
            TextSize = Controls.TextScale.Said("Text size"),
        };
        var readings = new DirectoryInfo(AppPaths.Default.Readings);
        return DevRequest.StateOf(s, view, at, GameSession.Version, App.BuildKind, DiagnosticsText(),
            readings.Exists ? readings.EnumerateFiles("*.txt").OrderByDescending(f => f.LastWriteTimeUtc).Select(f => f.Name) : [],
            AppLog.Tail(DevRequest.LogLines), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    // ---- the picture ----

    /// <summary>
    /// The window as it stands, from its own XAML as every snapshot is: the map's drawing under it (its GPU surface comes out
    /// empty in a render of the window), then what is open over it: cards, flyouts, a list's drop-down, tooltips.
    /// </summary>
    private async Task<byte[]> DevPictureAsync()
    {
        var root = (Grid)Content;
        var scale = (float)root.XamlRoot.RasterizationScale;
        SKPoint At(UIElement element)
        {
            var at = element.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point(0, 0));
            return new SKPoint((float)Math.Round(at.X * scale), (float)Math.Round(at.Y * scale));
        }
        // The map and where everything stands now, before the first frame waited for.
        using var map = State is WindowState.Plan or WindowState.Raid ? SKImage.FromEncodedData(Map.Picture()) : null;
        var mapAt = At(Map);
        var popups = VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Reverse().Select(p => p.Child).OfType<FrameworkElement>()
            .Where(c => c is { ActualWidth: > 0, ActualHeight: > 0 }).Select(Drawable).Select(c => (Child: c, At: At(c))).ToList();
        // Without the window's ground for this render, so the map shows through where it stands, and what lies over it over it.
        var ground = root.Background;
        root.Background = null;
        SKImage window;
        try
        {
            window = await RenderedAsync(root);
        }
        finally
        {
            root.Background = ground;
        }
        using var drawn = window;
        using var surface = SKSurface.Create(new SKImageInfo(window.Width, window.Height));
        surface.Canvas.Clear(Palette.Sk(Palette.Ground));
        if (map is not null)
            surface.Canvas.DrawImage(map, mapAt);
        surface.Canvas.DrawImage(window, 0, 0);
        foreach (var (child, at) in popups)
        {
            try
            {
                using var popup = await RenderedAsync(child);
                surface.Canvas.DrawImage(popup, at);
            }
            catch (ArgumentException e)
            {
                // Closed by itself meanwhile (a tooltip, a card the pointer left).
                AppLog.Debug("Developer view: a popup closed before its picture (" + e.Message + ")");
            }
        }
        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 90);
        return png.ToArray();
    }

    // A flyout's or a tooltip's presenter renders with no pixel at all: its frame, the first thing in it, is what draws.
    private static UIElement Drawable(FrameworkElement child) =>
        child is Control and not UserControl && VisualTreeHelper.GetChildrenCount(child) > 0 && VisualTreeHelper.GetChild(child, 0) is UIElement frame ? frame : child;

    private static async Task<SKImage> RenderedAsync(UIElement element)
    {
        var rendered = new RenderTargetBitmap();
        await rendered.RenderAsync(element);
        var pixels = (await rendered.GetPixelsAsync()).ToArray();
        if (pixels.Length == 0)
            throw new ArgumentException("drawn empty");
        return SKImage.FromPixelCopy(new SKImageInfo(rendered.PixelWidth, rendered.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul), pixels);
    }

    // ---- the dialog ----

    // As the Report dialog looks, built here so a release's XAML holds nothing of it; in a popup, over open cards.
    private void ShowRequestDialog(DevRequest request)
    {
        var root = (FrameworkElement)Content;
        var picture = new BitmapImage();
        _ = picture.SetSourceAsync(new MemoryStream(request.Picture).AsRandomAccessStream());
        var words = new TextBox
        {
            Header = "What should change?", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 130,
        };
        var problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Resource("AmberBrush"), Visibility = Visibility.Collapsed };
        Button Choice(string text, bool leads) => new()
        {
            Content = text, Padding = new Thickness(leads ? 20 : 16, 5, leads ? 20 : 16, 5), FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontStretch = Windows.UI.Text.FontStretch.SemiCondensed, CharacterSpacing = 80,
        };
        var cancel = Choice("CANCEL", leads: false);
        var save = Choice("SAVE", leads: true);
        save.BorderBrush = save.Foreground = Resource("AmberBrush");
        save.IsEnabled = false;
        words.TextChanged += (_, _) => save.IsEnabled = words.Text.Trim().Length > 0;
        cancel.Click += (_, _) => CancelRequest();
        save.Click += (_, _) => SaveRequest();
        var layer = new Grid
        {
            Width = root.ActualWidth, Height = root.ActualHeight, Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0xC8, 0x0B, 0x0C, 0x0B)),
            TabFocusNavigation = KeyboardNavigationMode.Cycle,
            Children =
            {
                new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = new Border
                    {
                        Width = 560, Margin = new Thickness(0, 12, 0, 12), Padding = new Thickness(22, 18, 22, 16),
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                        Background = Resource("CardBrush"), BorderBrush = Resource("AmberBrush"), BorderThickness = new Thickness(1),
                        Child = new StackPanel
                        {
                            Spacing = 10,
                            Children =
                            {
                                new TextBlock { Text = "REQUEST A CHANGE", Style = (Style)Application.Current.Resources["TitleText"], CharacterSpacing = 80 },
                                new Border
                                {
                                    BorderBrush = Resource("LineStrongBrush"), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left,
                                    Child = new Image { Source = picture, MaxHeight = 200, Stretch = Stretch.Uniform },
                                },
                                words,
                                new TextBlock
                                {
                                    Text = "The picture, what Shturmap shows and your words are saved on this PC only. Ctrl+Enter saves, Esc cancels.",
                                    Style = (Style)Application.Current.Resources["NoteText"],
                                },
                                problem,
                                new StackPanel
                                {
                                    Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 10,
                                    Children = { cancel, save },
                                },
                            },
                        },
                    },
                },
            },
        };
        // Before the text box takes them.
        layer.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Escape)
                CancelRequest();
            else if (e.Key == Windows.System.VirtualKey.Enter
                     && Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
                SaveRequest();
            else
                return;
            e.Handled = true;
        };
        var popup = new Popup { Child = layer, XamlRoot = root.XamlRoot, ShouldConstrainToRootBounds = true };
        _devRequest = new RequestDialog(request, popup, layer, words, save, problem, FocusManager.GetFocusedElement(root.XamlRoot) as Control);
        root.SizeChanged += OnRequestRootResized;
        popup.IsOpen = true;
        layer.UpdateLayout();
        words.Focus(FocusState.Programmatic);
    }

    private void OnRequestRootResized(object sender, SizeChangedEventArgs e)
    {
        if (_devRequest is { } up)
            (up.Layer.Width, up.Layer.Height) = (e.NewSize.Width, e.NewSize.Height);
    }

    private void CancelRequest() => CloseRequest();

    private void CloseRequest()
    {
        if (_devRequest is not { } up)
            return;
        ((FrameworkElement)Content).SizeChanged -= OnRequestRootResized;
        _devRequest = null;
        up.Popup.IsOpen = false;
        up.Popup.Child = null;
        up.Before?.Focus(FocusState.Programmatic);
    }

    // The folder written, or null (nothing typed, or the files couldn't be written: the dialog says so and stays).
    private string? SaveRequest()
    {
        if (_devRequest is not { } up || up.Words.Text.Trim().Length == 0)
            return null;
        string folder;
        try
        {
            // A text box breaks its lines with \r.
            folder = up.Request.Save(Path.Combine(AppPaths.Default.Root, DevRequest.FolderName), up.Words.Text.ReplaceLineEndings());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("Developer view: saving a request failed", e);
            up.Problem.Text = "The request couldn't be saved: " + e.Message;
            up.Problem.Visibility = Visibility.Visible;
            return null;
        }
        CloseRequest();
        AppLog.Info("Developer view: request saved to " + folder);
        ShowNotice(CopyRequestLine(folder) ? "Request saved. The line for your agent is on the clipboard." : "Request saved.", TimeSpan.FromSeconds(10));
        AddOpenFolder(folder);
        return folder;
    }

    // A script leaves the clipboard of whoever is at the PC alone, as "desk copy" does.
    private bool CopyRequestLine(string folder)
    {
        if (Quiet)
            return false;
        try
        {
            var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
            package.SetText(DevRequest.ClipboardLine(folder));
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
            Windows.ApplicationModel.DataTransfer.Clipboard.Flush();
            return true;
        }
        catch (Exception e)
        {
            AppLog.Warn("Developer view: copying a request's line failed", e);
            return false;
        }
    }

    // "OPEN FOLDER" on the notice just shown, for as long as it is that one.
    private void AddOpenFolder(string folder)
    {
        _devRequestNoticeOver?.Invoke();
        if (NoticeUndo.Parent is not StackPanel links)
            return;
        var open = new HyperlinkButton
        {
            Padding = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            Content = new TextBlock { Text = "OPEN FOLDER", Style = (Style)Application.Current.Resources["StatusText"], FontSize = 11, Foreground = Resource("AmberBrush") },
        };
        open.Click += (_, _) => OpenFolder(folder, "request's");
        void Changed(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(ViewModel.NoticeOpen) or nameof(ViewModel.NoticeText))
                _devRequestNoticeOver?.Invoke();
        }
        _devRequestNoticeOver = () =>
        {
            _devRequestNoticeOver = null;
            ViewModel.PropertyChanged -= Changed;
            links.Children.Remove(open);
        };
        links.Children.Insert(0, open);
        ViewModel.PropertyChanged += Changed;
    }

    // ---- a script's steps ----

    /// <summary>A script's "request" (<see cref="DevScript.RequestOf"/>), through the code the keys call; what was done.</summary>
    internal async Task<string> DevRequestStepAsync(string act, string text)
    {
        switch (act)
        {
            case "press":
                await DevTakeRequestAsync();
                return "request: " + (_devRequest is null ? "no dialog" : "the dialog is up");
            case "write" when _devRequest is { } up:
                up.Words.Text = text;
                return "request: written";
            case "save" when _devRequest is not null:
                return "request: " + (SaveRequest() is { } folder ? "saved to " + folder : "not saved");
            case "cancel" when _devRequest is not null:
                CancelRequest();
                return "request: cancelled";
        }
        return $"request {act}: no dialog up";
    }

    // The window with the dialog over it, for a script's snapshot ("request.png").
    private async Task DevRequestSnapshotAsync(string folder)
    {
        if (_devRequest is not null)
            await File.WriteAllBytesAsync(Path.Combine(folder, "request.png"), await DevPictureAsync());
    }
}
#endif
