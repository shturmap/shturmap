namespace Shturmap.App.Rules;

/// <summary>
/// When the app dresses up for Halloween (owner, 2026-10-31: "I want the update to be live always around Halloween, so
/// it disables these seasonal changes by itself"; from a panel, the same day: 24 October to 2 November): every year, by
/// the PC's own date, with no network and no release. docs/DESIGN.md, "Halloween".
/// </summary>
public static class Halloween
{
    public static bool IsOn(DateOnly today) =>
        today.Month == 10 && today.Day >= 24 || today.Month == 11 && today.Day <= 2;
}
