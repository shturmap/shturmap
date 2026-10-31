using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

public class HalloweenTests
{
    [Theory]
    [InlineData(2026, 10, 24)]
    [InlineData(2026, 10, 31)]
    [InlineData(2026, 11, 1)]
    [InlineData(2026, 11, 2)]
    [InlineData(2031, 10, 24)]
    [InlineData(2031, 11, 2)]
    public void It_is_on_from_24_October_to_2_November_of_every_year(int year, int month, int day) =>
        Assert.True(Halloween.IsOn(new DateOnly(year, month, day)));

    [Theory]
    [InlineData(2026, 10, 23)]
    [InlineData(2026, 11, 3)]
    [InlineData(2026, 1, 1)]
    [InlineData(2026, 9, 30)]
    [InlineData(2026, 12, 2)]
    [InlineData(2027, 2, 24)]
    public void It_goes_by_itself_for_the_rest_of_the_year(int year, int month, int day) =>
        Assert.False(Halloween.IsOn(new DateOnly(year, month, day)));
}
