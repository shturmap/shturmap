using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Shturmap.App.Controls;

/// <summary>
/// The words of a button whose content is plain text, in the middle of its height (docs/DESIGN.md §4, "Shape and spacing"):
/// their box is their capitals', as the status bar's words' is. A button with a text of its own sets
/// <see cref="TextLineBounds.Tight"/> on it instead.
/// </summary>
public static class ButtonWords
{
    public static readonly DependencyProperty CentredProperty = DependencyProperty.RegisterAttached(
        "Centred", typeof(bool), typeof(ButtonWords), new PropertyMetadata(false, OnCentredChanged));

    public static bool GetCentred(DependencyObject element) => (bool)element.GetValue(CentredProperty);

    public static void SetCentred(DependencyObject element, bool value) => element.SetValue(CentredProperty, value);

    private static void OnCentredChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ContentControl button || e.NewValue is not true)
            return;
        button.Loaded += (_, _) => Tighten(button);
        // The text is made anew with other words (a language, the mode).
        button.RegisterPropertyChangedCallback(ContentControl.ContentProperty, (_, _) => button.DispatcherQueue.TryEnqueue(() => Tighten(button)));
    }

    private static void Tighten(DependencyObject part)
    {
        if (part is TextBlock words)
            words.TextLineBounds = TextLineBounds.Tight;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(part); i++)
            Tighten(VisualTreeHelper.GetChild(part, i));
    }
}
