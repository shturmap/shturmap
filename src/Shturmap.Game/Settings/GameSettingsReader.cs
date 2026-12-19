using System.Text.Json;
using Shturmap.Game.Install;

namespace Shturmap.Game.Settings;

/// <param name="ScreenshotKeys">The keys bound to "MakeScreenshot", e.g. Print and Home, named when shown ("PrtSc",
/// "Home"; <see cref="GameKey.Name"/>). Empty if unbound.</param>
/// <param name="Language">The game's UI language code, e.g. "en".</param>
public sealed record GameSettings(IReadOnlyList<GameKey> ScreenshotKeys, string? Language, bool Found)
{
    /// <summary>Every key or combination Control.ini binds to any action, once each: the optional global hotkeys warn of a
    /// clash with them (docs/QUESTVIEW.md §17).</summary>
    public IReadOnlyList<GameKey> BoundKeys { get; init; } = [];
}

/// <summary>Reads Control.ini and Game.ini (JSON despite the extension), read-only.</summary>
public sealed class GameSettingsReader(IGameEnvironment env)
{
    public GameSettings Read(string settingsFolder)
    {
        var control = env.ReadAllText(Path.Combine(settingsFolder, "Control.ini"));
        var game = env.ReadAllText(Path.Combine(settingsFolder, "Game.ini"));
        return new GameSettings(
            control is null ? [] : ScreenshotKeys(control),
            game is null ? null : Language(game),
            control is not null || game is not null)
        {
            BoundKeys = control is null ? [] : BoundKeys(control),
        };
    }

    /// <summary>Every binding's variants, as <see cref="ScreenshotKeys"/> reads the screenshot key's, once each.</summary>
    internal static IReadOnlyList<GameKey> BoundKeys(string controlJson)
    {
        var keys = new List<GameKey>();
        try
        {
            using var doc = JsonDocument.Parse(controlJson);
            if (!Property(doc.RootElement, "keyBindings", out var bindings) || bindings.ValueKind != JsonValueKind.Array)
                return [];
            foreach (var binding in bindings.EnumerateArray())
                keys.AddRange(Variants(binding));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return [];
        }
        return keys.Distinct().ToList();
    }

    private static IEnumerable<GameKey> Variants(JsonElement binding)
    {
        if (!Property(binding, "variants", out var variants) || variants.ValueKind != JsonValueKind.Array)
            yield break;
        foreach (var variant in variants.EnumerateArray())
        {
            if (!Property(variant, "keyCode", out var codes) || codes.ValueKind != JsonValueKind.Array)
                continue;
            var combo = codes.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String)
                .Select(c => c.GetString() ?? "").Where(s => s.Length > 0 && !s.Contains('+')).ToList();
            if (combo.Count > 0)
                yield return new GameKey(string.Join("+", combo));
        }
    }

    internal static IReadOnlyList<GameKey> ScreenshotKeys(string controlJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(controlJson);
            if (!Property(doc.RootElement, "keyBindings", out var bindings) || bindings.ValueKind != JsonValueKind.Array)
                return [];
            foreach (var binding in bindings.EnumerateArray())
            {
                if (!Property(binding, "keyName", out var name) || name.ValueKind != JsonValueKind.String || name.GetString() != "MakeScreenshot")
                    continue;
                return Variants(binding).ToList();
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Not JSON, or JSON of another shape than the game writes today: no keys known, never a crash.
        }
        return [];
    }

    internal static string? Language(string gameJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(gameJson);
            return Property(doc.RootElement, "Language", out var lang) && lang.ValueKind == JsonValueKind.String ? lang.GetString() : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    // TryGetProperty throws on anything but an object (a number where a binding should be, a file that is a list).
    private static bool Property(JsonElement e, string name, out JsonElement value)
    {
        value = default;
        return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out value);
    }
}
