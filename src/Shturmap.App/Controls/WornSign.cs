using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace Shturmap.App.Controls;

/// <summary>
/// The worn radiation sign in the empty room under a quest's details (docs/DESIGN.md §4, *Grain and the worn sign*; owner,
/// 2026-12-22): drawn here, a shade over the ground, with paint rubbed off it. It stands at the room's lower right only where
/// it fits whole, never behind words, never on the map; it is still, takes no pointer and is nothing to a screen reader. Not
/// in a Windows contrast theme.
/// </summary>
public sealed partial class WornSign : Grid
{
    private const int Wide = 360, High = 300;
    private const float Radius = 20;

    /// <summary>The empty height it needs: from its upper blade's top to its picture's foot.</summary>
    public const double Least = 212;

    private static readonly SKColor Tone = new(0x1A, 0x1B, 0x17);
    private static (double Scale, ImageSource Picture)? _drawn;
    private readonly Image _image = new() { Width = Wide, Height = High, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
    private XamlRoot? _root;
    private double _room;

    public WornSign()
    {
        IsHitTestVisible = false;
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Bottom;
        Visibility = Visibility.Collapsed;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        AutomationProperties.SetAccessibilityView(_image, AccessibilityView.Raw);
        Children.Add(_image);
        Loaded += (_, _) =>
        {
            Atmosphere.Changed += Show;
            _root = XamlRoot;
            _root.Changed += OnRootChanged;
            Show();
        };
        Unloaded += (_, _) =>
        {
            Atmosphere.Changed -= Show;
            if (_root is not null)
                _root.Changed -= OnRootChanged;
            _root = null;
        };
    }

    /// <summary>The empty height under the words now.</summary>
    public double Room
    {
        get => _room;
        set
        {
            _room = value;
            Show();
        }
    }

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs e)
    {
        if (_drawn?.Scale != sender.RasterizationScale)
            Show();
    }

    private void Show()
    {
        if (_root is not { } root || _room < Least || !Atmosphere.Shown(root))
        {
            Visibility = Visibility.Collapsed;
            return;
        }
        if (_drawn?.Scale != root.RasterizationScale)
            _drawn = (root.RasterizationScale, Draw((float)root.RasterizationScale));
        _image.Source = _drawn.Value.Picture;
        Visibility = Visibility.Visible;
    }

    private static ImageSource Draw(float scale)
    {
        using var bitmap = new SKBitmap(new SKImageInfo((int)Math.Round(Wide * scale), (int)Math.Round(High * scale), SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear();
            canvas.Scale(scale);
            float x = Wide - 124, y = High - 112;
            using var paint = new SKPaint { Color = Tone, IsAntialias = true };
            canvas.DrawCircle(x, y, Radius, paint);
            for (var blade = 0; blade < 3; blade++)
            {
                using var path = new SKPath();
                path.ArcTo(Around(x, y, Radius * 5), blade * 120 - 120, 60, true);
                path.ArcTo(Around(x, y, Radius * 1.5f), blade * 120 - 60, -60, false);
                path.Close();
                canvas.DrawPath(path, paint);
            }
            Wear(canvas);
        }
        return bitmap.ToWriteableBitmap();

        static SKRect Around(float x, float y, float radius) => new(x - radius, y - radius, x + radius, y + radius);
    }

    // The paint rubbed off: fine specks, more of them in a few patches and towards the foot, and some long scratches.
    private static void Wear(SKCanvas canvas)
    {
        var random = new Random(17);
        float R() => random.NextSingle();
        using var paint = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.DstOut };
        var patches = Enumerable.Range(0, 7).Select(_ => (X: R() * Wide, Y: R() * High, Size: 30 + R() * 60)).ToArray();
        for (var i = 0; i < Wide * High * 0.075; i++)
        {
            float x = R() * Wide, y = High * (1 - R() * R()), turn = R() * MathF.Tau, away = R() * R();
            if (random.Next(11) is var at && at < patches.Length)
                (x, y) = (patches[at].X + MathF.Cos(turn) * patches[at].Size * away * 1.6f, patches[at].Y + MathF.Sin(turn) * patches[at].Size * away);
            var size = R();
            paint.Color = SKColors.Black.WithAlpha((byte)(255 * (0.3f + 0.7f * R())));
            canvas.Save();
            canvas.Translate(x, y);
            canvas.RotateRadians(R() * 3);
            canvas.DrawOval(0, 0, 0.35f + size * size * size * 1.9f, 0.35f + size * size * 1.1f, paint);
            canvas.Restore();
        }
        paint.Style = SKPaintStyle.Stroke;
        for (var i = 0; i < Wide / 16; i++)
        {
            float x = R() * Wide, y = R() * High, turn = -0.42f + R() * 0.16f, length = 15 + R() * R() * 110;
            paint.Color = SKColors.Black.WithAlpha((byte)(255 * (0.3f + 0.6f * R())));
            paint.StrokeWidth = 0.4f + R() * 0.7f;
            canvas.DrawLine(x, y, x + MathF.Cos(turn) * length, y + MathF.Sin(turn) * length, paint);
        }
    }
}
