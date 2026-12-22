using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Shturmap.Core.Planning;
using Shturmap.Map;

namespace Shturmap.App.Controls;

/// <summary>A note as the pane lists it: when it was written ("1 Jan 15:40"), its words, and its ×.</summary>
public sealed record NoteRow(string Id, string Stamp, string Text, Visibility Delete);

/// <summary>How an objective and a thing to bring look, in the pane and on a quest's short card alike.</summary>
public static class CardLook
{
    public static Visibility ShownIf(string? text) => string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility ShownIfTrue(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>A hand-over mark's tooltip: "Hand over ×3 to Therapist after the raid"; empty without one.</summary>
    public static string HandoverTip(string handover) => handover.Length > 0 ? AppTexts.HandoverAfterRaid(handover: handover) : "";

    /// <summary>An objective's text: muted once it is ticked as done.</summary>
    public static Brush TextBrush(bool done) => (Brush)Application.Current.Resources[done ? "MutedBrush" : "InkBrush"];

    /// <summary>An objective's type glyph: muted once it is ticked as done (grey means done, on the map too).</summary>
    public static Brush GlyphBrush(bool done) => (Brush)Application.Current.Resources[done ? "MutedBrush" : "AmberBrush"];

    public static string NeedGlyph(RequirementKind kind) => kind == RequirementKind.Key ? Glyphs.Key : Glyphs.Bring;
}
