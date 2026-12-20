using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Shturmap.Core.Quests;

/// <summary>Shared by the story import and picture reader: a set of word hashes, never stored objective text.</summary>
public static class StoryObjectiveFingerprint
{
    public const double MinimumJaccard = 0.5;

    public static IReadOnlyList<string> Create(string? text) => Regex.Matches((text ?? "").ToLowerInvariant(), @"[\p{L}\p{N}]+")
        .Select(m => m.Value).Where(w => w.Length > 2 && !StopWords.Contains(w))
        .Select(w => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(w)))[..8])
        .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "the", "and", "with", "from", "into", "for", "that", "this", "your", "hand", "over", "locate", "find", "visit", "search",
        "ensure", "access", "get", "place", "item", "items", "objective", "objectives", "optional", "unknown",
    };
}
