namespace Shturmap.Session.Tests;

/// <summary>Tests that read or set the app log's DEBUG switch (one value for the whole app, and every session sets it as it
/// opens) run alone, after the others.</summary>
[CollectionDefinition("AppLog", DisableParallelization = true)]
public sealed class AppLogCollection;

// The Detailed log setting (owner, 2026-11-01: "add an option to include the extensive logging even in the release
// version"; docs/DESIGN.md §8, "App log"): off unless ticked, saved with the app's settings and published, the app log's
// DEBUG lines following it at once and at the next start; --verbose and --demo keep them on whatever it says.
[Collection("AppLog")]
public class DetailedLogTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("off", false)]
    [InlineData("true", false)]
    [InlineData("on", true)]
    public void Only_the_saved_word_on_turns_it_on(string? setting, bool on) =>
        Assert.Equal(on, GameSession.DetailedLogOn(setting));

    [Fact]
    public async Task The_tick_is_saved_published_and_followed_by_the_log_at_once_and_at_the_next_start()
    {
        var (forced, detailed) = (AppLog.VerboseForced, AppLog.Detailed);
        try
        {
            AppLog.VerboseForced = false;
            await using var rig = new SessionRig();
            await rig.StartAsync();
            Assert.False(rig.Snapshot.DetailedLog);
            Assert.Null(rig.Session.GetSetting(GameSession.DetailedLogSetting));
            Assert.False(AppLog.Verbose);

            await rig.Session.SetDetailedLogAsync(true);
            Assert.True(rig.Snapshot.DetailedLog);
            Assert.Equal("on", rig.Session.GetSetting(GameSession.DetailedLogSetting));
            Assert.True(AppLog.Verbose);

            // The next start reads it back before anything else of the session: the log has its DEBUG lines from the start.
            AppLog.Detailed = false;
            await rig.RestartAsync();
            await rig.StartAsync();
            Assert.True(AppLog.Verbose);
            Assert.True(rig.Snapshot.DetailedLog);

            await rig.Session.SetDetailedLogAsync(false);
            Assert.False(rig.Snapshot.DetailedLog);
            Assert.Equal("off", rig.Session.GetSetting(GameSession.DetailedLogSetting));
            Assert.False(AppLog.Verbose);
        }
        finally
        {
            (AppLog.VerboseForced, AppLog.Detailed) = (forced, detailed);
        }
    }

    // --verbose and the website demo (--demo) write the DEBUG lines whatever the setting says; the setting is still saved.
    [Fact]
    public async Task Verbose_on_the_command_line_wins_over_the_setting()
    {
        var (forced, detailed) = (AppLog.VerboseForced, AppLog.Detailed);
        try
        {
            AppLog.VerboseForced = true;
            await using var rig = new SessionRig();
            await rig.StartAsync();
            Assert.False(rig.Snapshot.DetailedLog);
            Assert.True(AppLog.Verbose);

            await rig.Session.SetDetailedLogAsync(true);
            await rig.Session.SetDetailedLogAsync(false);
            Assert.Equal("off", rig.Session.GetSetting(GameSession.DetailedLogSetting));
            Assert.False(rig.Snapshot.DetailedLog);
            Assert.True(AppLog.Verbose);

            AppLog.VerboseForced = false;
            Assert.False(AppLog.Verbose);
        }
        finally
        {
            (AppLog.VerboseForced, AppLog.Detailed) = (forced, detailed);
        }
    }
}
