using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Shturmap.App.Controls;

/// <summary>
/// The items of an objective too many to name in its line ("Hand over 5 of these 38 items"): "Show the items" under
/// the line, and once clicked the names, one to a line, with "Hide the items" (docs/QUESTVIEW.md §7). Nothing where the
/// objective names its items itself.
/// </summary>
public sealed partial class ItemChoices : StackPanel
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items), typeof(IReadOnlyList<string>), typeof(ItemChoices), new PropertyMetadata(null, (d, _) => ((ItemChoices)d).Update()));

    private readonly TextBlock _word = new() { Style = (Style)Application.Current.Resources["StatusText"], FontSize = 11, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AmberBrush"] };
    private readonly StackPanel _list = new() { Margin = new Thickness(0, 2, 0, 2), Visibility = Visibility.Collapsed };
    private bool _open;

    public ItemChoices()
    {
        var link = new HyperlinkButton { Padding = new Thickness(0), Margin = new Thickness(0, 2, 0, 0), Content = _word };
        link.Click += (_, _) => Toggle();
        Children.Add(link);
        Children.Add(_list);
        Update();
    }

    /// <summary>The item names; empty or null hides it.</summary>
    public IReadOnlyList<string>? Items
    {
        get => (IReadOnlyList<string>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    private void Update()
    {
        _list.Children.Clear();
        foreach (var name in Items ?? [])
            _list.Children.Add(new TextBlock { Text = name, Style = (Style)Application.Current.Resources["NoteText"], TextWrapping = TextWrapping.Wrap });
        Visibility = _list.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Show();
    }

    private void Show()
    {
        _word.Text = _open ? ViewTexts.QuestsDetailsHideItems : ViewTexts.QuestsDetailsShowItems;
        _list.Visibility = _open ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Opens or folds the list, as a click on its link does (a developer script's step).</summary>
    public void Toggle()
    {
        _open = !_open;
        Show();
    }
}
