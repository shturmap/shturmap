using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Shturmap.App.Rules;

namespace Shturmap.App.Controls;

/// <summary>
/// The raid's time in the raid's head (docs/QUESTVIEW.md §8): the minutes left as the rail's largest figure with their
/// words beside it (owner, 2026-10-05). What it shows is <see cref="RaidTime"/>'s reading. Nothing in it moves: at a new
/// minute the figure just changes (owner, 2026-10-09), so it never pulls at the eye from the second monitor. The last ten
/// minutes are red, as the game's own timer is. docs/DESIGN.md §4, "Screen anatomy".
/// </summary>
public sealed partial class RaidClock : StackPanel
{
    public static readonly DependencyProperty ReadingProperty = DependencyProperty.Register(
        nameof(Reading), typeof(RaidTime.Reading), typeof(RaidClock), new PropertyMetadata(null, (d, _) => ((RaidClock)d).Show()));

    /// <summary>The raid's time now, or null outside a raid: then nothing is shown.</summary>
    public RaidTime.Reading? Reading
    {
        get => (RaidTime.Reading?)GetValue(ReadingProperty);
        set => SetValue(ReadingProperty, value);
    }

    private readonly TextBlock _figure;
    private readonly TextBlock _unit = Word(HorizontalAlignment.Left);
    private readonly TextBlock _other = Word(HorizontalAlignment.Right);

    public RaidClock()
    {
        Visibility = Visibility.Collapsed;
        // Tooltips need something to point at between the words.
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        // The figure on the tight box of its digits, so the words beside it sit on its foot.
        _figure = new TextBlock
        {
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"], FontSize = 44, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontStretch = Windows.UI.Text.FontStretch.SemiCondensed, TextLineBounds = TextLineBounds.Tight, VerticalAlignment = VerticalAlignment.Bottom,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        row.Children.Add(_figure);
        row.Children.Add(_unit);
        Children.Add(row);
        _other.Margin = new Thickness(0, 6, 0, 0);
        Children.Add(_other);
    }

    private static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    private static TextBlock Word(HorizontalAlignment side) => new()
    {
        Style = (Style)Application.Current.Resources["StatusText"], TextLineBounds = TextLineBounds.Tight,
        VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = side,
    };

    private void Show()
    {
        if (Reading is not { } time)
        {
            Visibility = Visibility.Collapsed;
            return;
        }
        Visibility = Visibility.Visible;
        ToolTipService.SetToolTip(this, time.Tip);
        AutomationProperties.SetName(this, time.Text);

        // The time left where it is known; else the time in the raid, said as that, and why under it.
        _figure.Text = (time.Left ?? time.In).ToString(Shturmap.Core.UiLanguage.Culture);
        _figure.Foreground = Brush(time.Low ? "RedBrush" : "InkBrush");
        _unit.Text = time.Left is null ? AppTexts.ClockMinIn : AppTexts.ClockMinLeft;
        _other.Text = time.Left is not null ? ""
            : time.Over ? AppTexts.ClockPastLength(minutes: time.RaidMinutes)
            : time.Scav ? AppTexts.ClockTimeLeftUnknown : "";
        _other.Foreground = Brush(time.Over ? "RedBrush" : "MutedBrush");
        _other.Visibility = _other.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
