namespace Shturmap.App.Rules;

/// <summary>
/// The ground of a marked quest's row (docs/DESIGN.md §4, *Grain and the worn sign*; owner, 2026-12-22): the mark's colour at
/// 11 % on the ground the row lies on, as one solid colour, so no grain stands behind its words.
/// </summary>
public static class MarkGround
{
    /// <summary>How much of 255 the mark's colour takes.</summary>
    public const byte Share = 0x1C;

    /// <summary>One channel of the colour that <paramref name="over"/> at <paramref name="alpha"/> of 255 makes on
    /// <paramref name="ground"/>.</summary>
    public static byte On(byte ground, byte over, byte alpha = Share) => (byte)Math.Round(ground + (over - ground) * (alpha / 255.0));
}
