using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

/// <summary>
/// The raid card's "Distances from your screenshot … ago" says the age the status bar says, at any moment (it is set
/// with the clock): it stood at "1 min ago" from 45 s until the next snapshot (the review of 2026-10-04).
/// </summary>
public class FixAgeTests
{
    [Theory]
    [InlineData(0, "0\u00A0s")]
    [InlineData(44, "44\u00A0s")]
    [InlineData(59, "59\u00A0s")]
    [InlineData(60, "1\u00A0min")]
    [InlineData(119, "1\u00A0min")]
    [InlineData(9 * 60 + 30, "9\u00A0min")]
    [InlineData(59 * 60 + 59, "59\u00A0min")]
    [InlineData(3600, "1\u00A0h")]
    [InlineData(2 * 3600 + 1800, "2\u00A0h")]
    public void The_age_is_in_whole_units(int seconds, string text) =>
        Assert.Equal(text, FixAge.Text(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void A_clock_running_backwards_never_gives_a_negative_age() =>
        Assert.Equal("0\u00A0s", FixAge.Text(TimeSpan.FromSeconds(-3)));
}
