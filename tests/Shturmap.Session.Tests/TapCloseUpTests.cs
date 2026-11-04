using Shturmap.Data.Progress;
using Shturmap.Map;

namespace Shturmap.Session.Tests;

// The screenshot taps' close-up is settings' choice, kept in shturmap.db, the closest until the player chooses another
// (owner, 2026-11-04: "Near should be a fixed close up value that should be able to set in the settings. But it should be
// really close per default").
public class TapCloseUpTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("shturmap-closeup-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void The_choice_comes_back_next_time_and_nothing_is_stored_before_it()
    {
        var path = Path.Combine(_folder, "shturmap.db");
        using (var store = new ProgressStore(path))
        {
            // Nothing is stored until the player chooses, so a changed default reaches every install that never chose.
            Assert.Null(store.GetSetting(TapCloseUp.Setting));
            Assert.Equal(CloseUp.Closest, TapCloseUp.Parse(store.GetSetting(TapCloseUp.Setting)));
            store.SetSetting(TapCloseUp.Setting, TapCloseUp.Format(CloseUp.Close));
        }
        using (var store = new ProgressStore(path))
        {
            Assert.Equal(CloseUp.Close, TapCloseUp.Parse(store.GetSetting(TapCloseUp.Setting)));
            store.SetSetting(TapCloseUp.Setting, TapCloseUp.Format(CloseUp.Closer));
        }
        using (var again = new ProgressStore(path))
            Assert.Equal(CloseUp.Closer, TapCloseUp.Parse(again.GetSetting(TapCloseUp.Setting)));
    }
}
