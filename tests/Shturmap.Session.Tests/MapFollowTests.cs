using Shturmap.Data.Progress;

namespace Shturmap.Session.Tests;

// Follow my position is kept between runs, in shturmap.db, and on until the player turns it off (owner, 2026-10-28;
// off until the player turned it on from 2026-10-03).
public class MapFollowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("shturmap-follow-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void Following_is_on_unless_the_player_turned_it_off()
    {
        Assert.True(MapFollow.Default);
        Assert.True(MapFollow.Parse(null));
        Assert.True(MapFollow.Parse("something else"));
        Assert.True(MapFollow.Parse(MapFollow.Format(true)));
        Assert.False(MapFollow.Parse(MapFollow.Format(false)));
    }

    [Fact]
    public void The_choice_comes_back_next_time()
    {
        var path = Path.Combine(_folder, "shturmap.db");
        using (var store = new ProgressStore(path))
        {
            // Nothing is stored until the player chooses, so a changed default reaches every install that never chose.
            Assert.Null(store.GetSetting(MapFollow.Setting));
            Assert.True(MapFollow.Parse(store.GetSetting(MapFollow.Setting)));
            store.SetSetting(MapFollow.Setting, MapFollow.Format(false));
        }
        using (var store = new ProgressStore(path))
        {
            Assert.False(MapFollow.Parse(store.GetSetting(MapFollow.Setting)));
            store.SetSetting(MapFollow.Setting, MapFollow.Format(true));
        }
        using (var again = new ProgressStore(path))
            Assert.True(MapFollow.Parse(again.GetSetting(MapFollow.Setting)));
    }
}
