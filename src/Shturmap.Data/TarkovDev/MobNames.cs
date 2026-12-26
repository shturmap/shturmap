using System.Text.RegularExpressions;

namespace Shturmap.Data.TarkovDev;

/// <summary>
/// Names for the enemies a game update adds before tarkov.dev has their texts: until then its files name them by the
/// game's own ids ("bossPovadyr", "untarQRF", "bossPovadyr Guard"), and a player would read those on the map and in the
/// boss line. A name that is a text already stays as it is.
/// </summary>
public static partial class MobNames
{
    public static string Readable(string name)
    {
        if (!IdLike().IsMatch(name))
            return name;
        var words = Hump().Replace(name.StartsWith("boss", StringComparison.Ordinal) ? name["boss".Length..] : name, " ");
        if (words.StartsWith("untar ", StringComparison.Ordinal))
            return "UNTAR" + words["untar".Length..];
        // The id spells this boss otherwise than the game's own texts do (its items: "Povodyr's key").
        words = words.Replace("Povadyr", "Povodyr", StringComparison.Ordinal);
        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    // An id starts with a small word and goes on with a capital; no name the game writes does.
    [GeneratedRegex("^[a-z]+[A-Z]", RegexOptions.CultureInvariant)]
    private static partial Regex IdLike();

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])", RegexOptions.CultureInvariant)]
    private static partial Regex Hump();
}
