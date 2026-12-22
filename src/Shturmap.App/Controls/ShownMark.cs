using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Shturmap.App.Controls;

/// <summary>
/// What says a row's quest is the one shown at the right (docs/QUESTVIEW.md §15, *Shown and marked never look alike*;
/// owner, 2026-12-22): a line around the row and a bar of ink at its left, its name semibold; the row's Raised ground is
/// the linked highlight's (<see cref="Linked.ShowsShownProperty"/>). It lies over the whole row and takes no pointer.
/// </summary>
public sealed partial class ShownMark : Grid
{
    public static readonly DependencyProperty QuestIdProperty = DependencyProperty.Register(
        nameof(QuestId), typeof(string), typeof(ShownMark), new PropertyMetadata(null, (d, _) => ((ShownMark)d).Update()));

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(object), typeof(ShownMark), new PropertyMetadata(null, (d, _) => ((ShownMark)d).Update()));

    public ShownMark()
    {
        IsHitTestVisible = false;
        BorderBrush = (Brush)Application.Current.Resources["LineStrongBrush"];
        BorderThickness = new Thickness(1);
        Visibility = Visibility.Collapsed;
        Children.Add(new Rectangle { Width = 4, Margin = new Thickness(-1, -1, 0, -1), HorizontalAlignment = HorizontalAlignment.Left, Fill = (Brush)Application.Current.Resources["InkBrush"] });
        Loaded += (_, _) =>
        {
            Linked.ShownChanged += Update;
            Update();
        };
        Unloaded += (_, _) => Linked.ShownChanged -= Update;
    }

    /// <summary>In a raid, a nub of ink at the rail's right edge, 10 DIP out of the row, points at the pane (§15).</summary>
    public bool Nub
    {
        get;
        set
        {
            field = value;
            if (value && Children.Count == 1)
                Children.Add(new Polygon
                {
                    Points = [new(0, 0), new(7, 7), new(0, 14)], Fill = (Brush)Application.Current.Resources["InkBrush"],
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, -11, 0),
                });
        }
    }

    public string? QuestId
    {
        get => (string?)GetValue(QuestIdProperty);
        set => SetValue(QuestIdProperty, value);
    }

    /// <summary>The row's name (a TextBlock), semibold while its quest is shown.</summary>
    public object? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    private void Update()
    {
        var shown = QuestId is { } quest && quest == Linked.ShownQuest;
        Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (Title is TextBlock title)
            title.FontWeight = shown ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
    }
}
