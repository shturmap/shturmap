#if DEVTOOLS
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Web.WebView2.Core;
using Shturmap.App.Dev.Review;
using Shturmap.Session;
using Windows.Storage.Streams;

namespace Shturmap.App.Dev;

/// <summary>
/// The card's pictures in a browser view (owner, 2026-11-18; docs/DESIGN.md §3 and §8, *The review window*). The wiki's
/// image host challenges every client that isn't a browser (Cloudflare), so WebView2 loads the pictures as a reader's
/// browser does: a page the window builds in memory (ReviewPictures) with only the card's pictures and their credits,
/// never the wiki page around them. It is made only once FROM THE WIKI shows a card with pictures; its own data (cookies,
/// cache) lives in the data folder's wiki-check\browser. A picture that fails to load lets Cloudflare's check run once
/// per card, top level on the picture's own address, as a browser would; after it the page comes back. If the pictures
/// still fail, the card lists their captions with links to open them in the browser. Navigation anywhere else, new
/// windows, downloads, the context menu, devtools and script dialogs are off; the page's messages are taken only in the
/// shapes it sends. The page passes the window's keys back while it has the focus.
/// </summary>
internal sealed partial class ReviewWindow
{
    private const double StripHeight = 184, CheckHeight = 420;

    private WebView2? _web;
    private Task<bool>? _webReady;
    private string? _webFolder;
    private readonly Border _webHost = new() { Height = StripHeight };
    private readonly TextBlock _pictureLine = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private readonly HyperlinkButton _giveUp = new() { Content = "Stop the check", Padding = new Thickness(0), FontSize = 12.5, Visibility = Visibility.Collapsed };
    private Grid? _picturesBox;
    private string? _viewKey;
    private bool _ownPending;
    private string? _checking;
    private long _checkingRev = -1;
    private readonly HashSet<long> _checkedRevs = [];
    private readonly Dictionary<long, string> _failedRevs = [];
    private IReadOnlyList<ReviewPictureSource> _sources = [];

    // The line above the view, the view's frame and the "stop" link: one box, moved between the card and the large view.
    private Grid PicturesBox()
    {
        if (_picturesBox is not null)
            return _picturesBox;
        _picturesBox = new Grid { RowSpacing = 4 };
        _picturesBox.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _picturesBox.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        _pictureLine.Foreground = B("AmberBrush");
        line.Children.Add(_pictureLine);
        _giveUp.Click += (_, _) =>
        {
            Fail(_checkingRev, "The check was stopped.");
            _host.Focus(FocusState.Programmatic);
        };
        line.Children.Add(_giveUp);
        _picturesBox.Children.Add(line);
        Grid.SetRow(_webHost, 1);
        _webHost.Background = B("RaisedBrush");
        _picturesBox.Children.Add(_webHost);
        Closed += (_, _) => _web?.Close();
        return _picturesBox;
    }

    // The panel the box stands in, kept here: a panel taken out of the tree with the card it was on doesn't always say
    // so through the box's Parent, and a box still in one can't be added to another.
    private Panel? _boxParent;

    private void PlaceBox(Panel into, int row = 0)
    {
        var box = PicturesBox();
        Grid.SetRow(box, row);
        if (ReferenceEquals(_boxParent, into))
            return;
        _boxParent?.Children.Remove(box);
        into.Children.Add(box);
        _boxParent = into;
    }

    // The large view emptied; the box it held is in no panel then.
    private void ClearViewer()
    {
        _viewer.Children.Clear();
        if (ReferenceEquals(_boxParent, _viewer))
            _boxParent = null;
    }

    private void Line(string text, bool checking = false)
    {
        _pictureLine.Text = text;
        _pictureLine.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _giveUp.Visibility = checking ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The card's pictures under FROM THE WIKI: the browser view's strip, or after a failed check the captions with
    /// links to the browser.</summary>
    private void PicturesInto(StackPanel panel, ReviewQuest quest, WikiReading reading)
    {
        var rev = quest.First.WikiRevId;
        _sources = reading.Pictures.Select(p => ReviewPictures.Read(p, _place.Images)).ToList();
        if (_checking is not null && _checkingRev != rev)
            StopCheck();
        if (_failedRevs.TryGetValue(rev, out var why))
        {
            panel.Children.Add(Fallback(why, _sources));
            return;
        }
        // While a picture is shown large the view stands there; the card gets it back when the picture closes.
        if (_viewer.Visibility == Visibility.Visible)
            return;
        _webHost.Height = _checking is null ? StripHeight : CheckHeight;
        PicturesBox().Margin = new Thickness(0);
        PlaceBox(panel);
        if (_checking is null)
        {
            Line("");
            ShowPage($"strip:{rev}", () => ReviewPictures.Strip(_sources, ReviewPictures.Sources(_place.Demo), ReviewPictures.Nonce()));
        }
    }

    private UIElement Fallback(string why, IReadOnlyList<ReviewPictureSource> pictures)
    {
        var list = new StackPanel { Spacing = 4 };
        list.Children.Add(new TextBlock { Text = why + " The pictures' captions instead; each opens in your browser.", FontSize = 12.5, Foreground = B("AmberBrush"), TextWrapping = TextWrapping.Wrap });
        foreach (var p in pictures)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new TextBlock { Text = $"{p.Number} · {p.Shown}" + (p.Credit is { } c ? $" · {c}" : ""), FontSize = 12.5, Foreground = B("InkBrush"), TextWrapping = TextWrapping.Wrap, MaxWidth = 620 });
            row.Children.Add(OpenLink(p));
            list.Children.Add(row);
        }
        return list;
    }

    // The file's page on the wiki, else the thumbnail on its image host; disabled for a made-up picture.
    private static HyperlinkButton OpenLink(ReviewPictureSource p)
    {
        var link = new HyperlinkButton { Content = "Open picture ↗", Padding = new Thickness(0), FontSize = 12.5 };
        var uri = Rules.OutsideLink.Wiki(p.FilePage)
                  ?? (ReviewPictures.Allowed(p.ThumbUrl, [ReviewPictures.WikiImages]) ? new Uri(p.ThumbUrl!) : null);
        if (uri is null)
            link.IsEnabled = false;
        else
            link.NavigateUri = uri;
        return link;
    }

    /// <summary>A picture large in the same browser view (P, a click, a script's <c>review picture &lt;n&gt;</c>).</summary>
    private void LargeInto(Grid viewer, ReviewQuest quest, ReviewPictureSource p)
    {
        var rev = quest.First.WikiRevId;
        if (_failedRevs.TryGetValue(rev, out var why))
        {
            var note = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            note.Children.Add(Note(why + " Open it in your browser:", halign: HorizontalAlignment.Center));
            var link = OpenLink(p);
            link.HorizontalAlignment = HorizontalAlignment.Center;
            note.Children.Add(link);
            viewer.Children.Add(note);
            return;
        }
        _webHost.Height = double.NaN;
        PicturesBox().Margin = new Thickness(24, 20, 24, 8);
        PlaceBox(viewer);
        if (_checking is null)
        {
            Line("");
            ShowPage($"large:{rev}:{p.Number}", () => ReviewPictures.Large(p, ReviewPictures.Sources(_place.Demo), ReviewPictures.Nonce()));
        }
    }

    // ---- the view ----

    private async void ShowPage(string key, Func<string> html)
    {
        if (_viewKey == key)
            return;
        _viewKey = key;
        if (!await EnsureWebAsync() || _web?.CoreWebView2 is not { } core || _viewKey != key)
            return;
        try
        {
            if (_place.Demo)
                core.SetVirtualHostNameToFolderMapping(ReviewPictures.DemoHost, _place.Images, CoreWebView2HostResourceAccessKind.DenyCors);
            else
                core.ClearVirtualHostNameToFolderMapping(ReviewPictures.DemoHost);
        }
        catch (Exception e) when (e is ArgumentException or System.Runtime.InteropServices.COMException)
        {
            // No mapping to clear.
        }
        _ownPending = true;
        core.NavigateToString(html());
    }

    private Task<bool> EnsureWebAsync()
    {
        if (_web is not null && _webReady is not null && _webFolder == _place.BrowserFolder)
            return _webReady;
        _web?.Close();
        _webFolder = _place.BrowserFolder;
        _web = new WebView2 { DefaultBackgroundColor = Windows.UI.Color.FromArgb(0xFF, 0x1E, 0x1F, 0x1B) };
        _webHost.Child = _web;
        _webReady = InitAsync(_web, _webFolder);
        return _webReady;
    }

    private async Task<bool> InitAsync(WebView2 web, string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var env = await CoreWebView2Environment.CreateWithOptionsAsync("", folder, new CoreWebView2EnvironmentOptions());
            await web.EnsureCoreWebView2Async(env);
            var core = web.CoreWebView2;
            var s = core.Settings;
            s.AreDevToolsEnabled = false;
            s.AreDefaultContextMenusEnabled = false;
            s.AreDefaultScriptDialogsEnabled = false;
            s.AreBrowserAcceleratorKeysEnabled = false;
            s.IsStatusBarEnabled = false;
            s.IsZoomControlEnabled = false;
            s.IsGeneralAutofillEnabled = false;
            s.IsPasswordAutosaveEnabled = false;
            s.IsBuiltInErrorPageEnabled = true;
            s.IsWebMessageEnabled = true;
            core.NavigationStarting += (_, e) =>
            {
                if (!ReviewPictures.MayNavigate(e.Uri, _ownPending, _checking, frame: false))
                {
                    e.Cancel = true;
                    AppLog.Info("Review pictures: a navigation cancelled");
                }
                else if (!e.Uri.StartsWith("https:", StringComparison.Ordinal))
                    _ownPending = false;
            };
            core.FrameNavigationStarting += (_, e) =>
            {
                if (!ReviewPictures.MayNavigate(e.Uri, false, _checking, frame: true))
                    e.Cancel = true;
            };
            core.NewWindowRequested += (_, e) => e.Handled = true;
            core.DownloadStarting += (_, e) =>
            {
                e.Cancel = true;
                e.Handled = true;
            };
            core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
            core.WebMessageReceived += OnWebMessage;
            core.NavigationCompleted += OnNavigated;
            AppLog.Info($"Review pictures: browser view ready (WebView2 {env.BrowserVersionString})");
            return true;
        }
        catch (Exception e)
        {
            AppLog.Warn("Review pictures: no browser view", e);
            if (_session?.Current is { } q)
                Fail(q.First.WikiRevId, "The browser view can't start (" + e.Message + ").");
            return false;
        }
    }

    private void OnWebMessage(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_checking is not null || !(sender.Source == "about:blank" || sender.Source.StartsWith("data:", StringComparison.Ordinal)))
            return;
        if (ReviewPictures.Message(e.WebMessageAsJson, _sources.Count) is not { } m)
            return;
        switch (m.Kind)
        {
            case ReviewPictureMessage.KeyKind:
                _host.Focus(FocusState.Programmatic);
                AppLog.Info($"Review pictures: key {m.Key} from the browser view: {Key(m.Key!)}");
                break;
            case ReviewPictureMessage.ShowKind:
                ShowPicture(m.Number);
                break;
            case ReviewPictureMessage.FailedKind:
                Failed(m.Number);
                break;
        }
    }

    // A picture didn't load: the first time on this card, Cloudflare's check runs top level on its address; after that,
    // or for a picture that isn't the wiki's (the replay's), the card falls back to the captions.
    private void Failed(int number)
    {
        if (_session?.Current is not { } quest || _checking is not null)
            return;
        var rev = quest.First.WikiRevId;
        if (_failedRevs.ContainsKey(rev))
            return;
        var url = _sources.FirstOrDefault(s => s.Number == number)?.ThumbUrl;
        AppLog.Info($"Review pictures: picture {number} of revision {rev} didn't load");
        if (_checkedRevs.Contains(rev) || !ReviewPictures.Allowed(url, [ReviewPictures.WikiImages]) || _web?.CoreWebView2 is not { } core)
        {
            Fail(rev, _checkedRevs.Contains(rev) ? "The wiki's picture server still sends no pictures." : "A picture didn't load.");
            return;
        }
        _checkedRevs.Add(rev);
        _checking = url;
        _checkingRev = rev;
        _viewKey = null;
        if (_viewer.Visibility != Visibility.Visible)
            _webHost.Height = CheckHeight;
        Line("Checking with the wiki's picture server…", checking: true);
        AppLog.Info("Review pictures: the wiki's picture server's check, top level on the picture's address");
        core.Navigate(url);
    }

    private async void OnNavigated(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_checking is null)
            return;
        AppLog.Info($"Review pictures: check navigation ended, success {e.IsSuccess}, HTTP {e.HttpStatusCode}, {e.WebErrorStatus}");
        if (e.IsSuccess && e.HttpStatusCode == 200)
        {
            var type = await sender.ExecuteScriptAsync("document.contentType");
            if (_checking is not null && type.StartsWith("\"image/", StringComparison.Ordinal))
            {
                AppLog.Info("Review pictures: the check passed, the picture came");
                StopCheck();
                Line("");
                Refresh();
                return;
            }
        }
        if (!e.IsSuccess && e.HttpStatusCode == 0 && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
        {
            Fail(_checkingRev, $"The wiki's picture server can't be reached ({e.WebErrorStatus}).");
            return;
        }
        Line("The wiki's picture server checks this browser: tick its box below if it shows one.", checking: true);
    }

    private void StopCheck()
    {
        _checking = null;
        _checkingRev = -1;
        _viewKey = null;
    }

    private void Fail(long rev, string why)
    {
        StopCheck();
        _failedRevs[rev] = why;
        Line("");
        AppLog.Info($"Review pictures: revision {rev}'s pictures shown as captions: {why}");
        if (_web?.CoreWebView2 is { } core)
        {
            _ownPending = true;
            core.NavigateToString("<!DOCTYPE html><html><body style=\"background:#1E1F1B\"></body></html>");
        }
        Refresh();
    }

    // The card or the large picture drawn again with the pictures as they stand now.
    private void Refresh()
    {
        _viewKey = null;
        if (_viewer.Visibility == Visibility.Visible)
            ShowPicture(_shownPicture);
        else
            Render();
    }

    /// <summary>A script's <c>review page-key &lt;key&gt;</c>: the browser view takes the focus, as a click into it gives
    /// it, and the key is pressed inside its page (a keydown there), which passes it back to the window.</summary>
    public async Task PageKeyAsync(string token)
    {
        if (_web?.CoreWebView2 is not { } core || !_web.IsLoaded)
        {
            AppLog.Info("Review pictures: page-key " + token + ": no browser view on the card");
            return;
        }
        _web.Focus(FocusState.Programmatic);
        var (key, shift) = token switch
        {
            "right" => ("ArrowRight", false),
            "left" => ("ArrowLeft", false),
            "down" => ("ArrowDown", false),
            "shift-down" => ("ArrowDown", true),
            "shift-up" => ("ArrowUp", true),
            "esc" => ("Escape", false),
            _ => (token, false),
        };
        var focused = FocusManager.GetFocusedElement(_root.XamlRoot)?.GetType().Name ?? "nothing";
        AppLog.Info($"Review pictures: page-key {token}, the focus on {focused}");
        await core.ExecuteScriptAsync(
            $"document.dispatchEvent(new KeyboardEvent('keydown',{{key:{System.Text.Json.JsonSerializer.Serialize(key)},shiftKey:{(shift ? "true" : "false")},bubbles:true}}))");
    }

    /// <summary>The browser view's own capture as pictures.png beside review.png (WebView2 isn't drawn into a XAML
    /// render), with where it stands in the window in the app log. Never the screen.</summary>
    private async Task SavePicturesSnapshotAsync(string folder)
    {
        if (_web?.CoreWebView2 is not { } core || !_web.IsLoaded || _web.ActualWidth < 1)
            return;
        using var stream = new InMemoryRandomAccessStream();
        await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
        var bytes = new byte[stream.Size];
        stream.Seek(0);
        using (var reader = new DataReader(stream.GetInputStreamAt(0)))
        {
            await reader.LoadAsync((uint)stream.Size);
            reader.ReadBytes(bytes);
        }
        await File.WriteAllBytesAsync(Path.Combine(folder, "pictures.png"), bytes);
        var at = _web.TransformToVisual(_host).TransformPoint(new Windows.Foundation.Point(0, 0));
        AppLog.Info(string.Create(CultureInfo.InvariantCulture,
            $"Snapshot: pictures.png at {at.X:0},{at.Y:0} DIP of review.png, {_web.ActualWidth:0}×{_web.ActualHeight:0}{(_checking is not null ? ", during the check" : "")}"));
    }
}
#endif
