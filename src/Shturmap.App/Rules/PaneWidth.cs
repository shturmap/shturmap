using System.Globalization;

namespace Shturmap.App.Rules;

/// <summary>
/// The pinned quest's pane width (docs/QUESTVIEW.md §15, *The splitter*; spec ruling, 2026-12-19): 440 DIP at first, at
/// least 360, at most <c>min(720, room − 400)</c> where <c>room</c> is the width right of the rail, so the map or the graph
/// keeps 400 DIP. One width for Plan and Quests, kept in <see cref="Setting"/>; applied clamped to each window's room,
/// never rewritten by the clamp. Below <see cref="Stacked"/> DIP of window width the pane stands under the middle.
/// </summary>
public static class PaneWidth
{
    /// <summary>The setting in shturmap.db that keeps the width the player dragged.</summary>
    public const string Setting = "details.width";

    /// <summary>The first width, the details' and the raid rail's; a double-click on the splitter goes back to it.</summary>
    public const double First = 440;

    /// <summary>The least and the most width; the middle keeps at least <see cref="MiddleLeast"/>.</summary>
    public const double Least = 360, Most = 720, MiddleLeast = 400;

    /// <summary>Left and Right on the splitter.</summary>
    public const double Step = 16;

    /// <summary>Below this window width the pane stands under the middle, with no splitter (§15, *A narrow window*).</summary>
    public const double Stacked = 1100;

    /// <summary>The kept width; the first one where none is kept or it doesn't read.</summary>
    public static double Parse(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var width) && double.IsFinite(width) && width > 0 ? width : First;

    public static string Format(double width) => Math.Round(width).ToString(CultureInfo.InvariantCulture);

    /// <summary>The most the pane may take in <paramref name="room"/> DIP, never under <see cref="Least"/>.</summary>
    public static double MostIn(double room) => Math.Max(Least, Math.Min(Most, room - MiddleLeast));

    /// <summary>The width shown in <paramref name="room"/> DIP: the kept one clamped to it.</summary>
    public static double In(double width, double room) => Math.Clamp(width, Least, MostIn(room));

    /// <summary>A drag of the splitter by <paramref name="dx"/> DIP to the right from <paramref name="from"/>: the pane at
    /// the right narrows; clamped to the room.</summary>
    public static double Dragged(double from, double dx, double room) => In(from - dx, room);

    /// <summary>A key on the splitter (Windows' virtual-key codes): Left widens the pane by <see cref="Step"/> (the
    /// splitter moves left), Right narrows it, Home the least, End the most; null for any other key.</summary>
    public static double? ByKey(double width, double room, int virtualKey) => virtualKey switch
    {
        0x25 => In(In(width, room) + Step, room),
        0x27 => In(In(width, room) - Step, room),
        0x24 => Least,
        0x23 => MostIn(room),
        _ => null,
    };
}
