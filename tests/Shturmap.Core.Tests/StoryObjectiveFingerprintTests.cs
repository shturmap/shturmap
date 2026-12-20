using Shturmap.Core.Quests;

namespace Shturmap.Core.Tests;

public sealed class StoryObjectiveFingerprintTests
{
    [Fact]
    public void Normalised_words_are_distinct_sorted_hashes_without_stop_words_or_stemming()
    {
        Assert.Equal(StoryObjectiveFingerprint.Create("copper antenna"),
            StoryObjectiveFingerprint.Create("Locate THE Copper, antenna! copper on a 12"));
        Assert.Equal(new[] { "47dd1274", "d16f06fe" }, StoryObjectiveFingerprint.Create("copper antenna"));
        Assert.Empty(StoryObjectiveFingerprint.Create(null));
        Assert.NotEqual(StoryObjectiveFingerprint.Create("antenna"), StoryObjectiveFingerprint.Create("antennas"));
    }
}
