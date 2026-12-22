using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

/// <summary>The film grain's square (docs/DESIGN.md §4, *Grain and the worn sign*).</summary>
public class FilmGrainTests
{
    private static readonly sbyte[] Dots = FilmGrain.Dots();

    // Muted words (#8A8778) keep 4.5:1 against the lightest dot on Ground (#0B0C0B) and Rail (#101110).
    [Theory]
    [InlineData(0x0B, 0x0C, 0x0B)]
    [InlineData(0x10, 0x11, 0x10)]
    public void Muted_words_stay_readable_on_the_lightest_dot(int r, int g, int b)
    {
        var lightest = Dots.Max();
        Assert.True((Light(0x8A, 0x87, 0x78) + 0.05) / (Light(r + lightest, g + lightest, b + lightest) + 0.05) >= 4.5);

        static double Light(int r, int g, int b) => 0.2126 * Part(r) + 0.7152 * Part(g) + 0.0722 * Part(b);
        static double Part(int v) => v / 255.0 <= 0.04045 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
    }

    [Fact]
    public void The_ground_stays_as_light_as_it_was_and_the_grain_as_strong_as_said()
    {
        var mean = Dots.Average(d => (double)d);
        Assert.InRange(mean, -0.1, 0.1);
        Assert.InRange(Math.Sqrt(Dots.Average(d => (d - mean) * (d - mean))), FilmGrain.Strength * 0.95, FilmGrain.Strength * 1.05);
    }

    // The step across the square's edge is no larger than the step between any two neighbours inside it.
    [Fact]
    public void Squares_side_by_side_show_no_seam()
    {
        double Step(int x)
        {
            var next = (x + 1) % FilmGrain.Side;
            return Enumerable.Range(0, FilmGrain.Side).Average(y => Math.Abs(Dots[y * FilmGrain.Side + x] - Dots[y * FilmGrain.Side + next]));
        }
        Assert.InRange(Step(FilmGrain.Side - 1), Step(100) * 0.8, Step(100) * 1.2);
    }

    [Fact]
    public void Over_its_ground_a_pixel_comes_out_as_its_dot()
    {
        const int ground = 16;
        var pixels = FilmGrain.Pixels(Dots, ground);
        for (var i = 0; i < Dots.Length; i++)
            Assert.InRange(pixels[i * 4] + ground * (255 - pixels[i * 4 + 3]) / 255.0, ground + Dots[i] - 0.6, ground + Dots[i] + 0.6);
    }
}
