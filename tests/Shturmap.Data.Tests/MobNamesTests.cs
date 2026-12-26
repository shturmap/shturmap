using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// The enemies a game update adds are named by the game's ids until tarkov.dev has their texts; a player reads words.
public class MobNamesTests
{
    [Theory]
    [InlineData("bossPovadyr", "Povodyr")]
    [InlineData("bossPovadyr Guard", "Povodyr Guard")]
    [InlineData("bossPovadyrPhantom Guard", "Povodyr Phantom Guard")]
    [InlineData("untarPatrolman", "UNTAR Patrolman")]
    [InlineData("untarQRF", "UNTAR QRF")]
    [InlineData("somethingNew", "Something New")]
    public void An_id_becomes_words(string id, string words) => Assert.Equal(words, MobNames.Readable(id));

    [Theory]
    [InlineData("Kaban Guard (Sniper)")]
    [InlineData("Black Div.")]
    [InlineData("USEC")]
    [InlineData("The Wedge (Labs) Guard")]
    [InlineData("")]
    public void A_name_stays_as_it_is(string name) => Assert.Equal(name, MobNames.Readable(name));
}
