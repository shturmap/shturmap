namespace Shturmap.Session;

/// <summary>
/// "Follow my position", kept between runs (a setting in shturmap.db, written only when the player turns it on or off).
/// On unless the player turned it off (owner, 2026-10-28; off by default from 2026-10-03, while following still zoomed
/// the view; docs/DESIGN.md "Follow my position").
/// </summary>
public static class MapFollow
{
    public const string Setting = "followPosition";

    /// <summary>Where the player never chose: on (owner, 2026-10-28).</summary>
    public const bool Default = true;

    public static bool Parse(string? value) => value switch
    {
        "on" => true,
        "off" => false,
        _ => Default,
    };

    public static string Format(bool on) => on ? "on" : "off";
}
