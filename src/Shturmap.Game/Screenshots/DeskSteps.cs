using Shturmap.Core.Desk;

namespace Shturmap.Game.Screenshots;

/// <summary>
/// What the desk's reading of a menu screenshot hands over while it reads (owner, 2026-11-04, decision page: D1 C + D;
/// docs/DESIGN.md §4, *The stash desk*, *While a screenshot is read*), so the desk shows the reading as it goes: the layout
/// with every item's frame once the layout pass knows them (<see cref="DeskOutlined"/>, about 0.3 s in), each region as it
/// is read (<see cref="DeskRegionRead"/>), and the desk's whole reading before the stash marks and the Tasks check run
/// (<see cref="DeskRead"/>). Handed over only for the menus' GEAR tab and stash screen, never for a Tasks screen, a
/// trading screen or a picture of none of them.
/// </summary>
public abstract record DeskStep;

/// <summary>The layout pass is done and the picture is the GEAR tab or the stash: the page of its regions with each item's
/// frame as a cell of no item (<see cref="DeskReader"/>'s outline, read from the lines alone, before any label).</summary>
public sealed record DeskOutlined(DeskScreen Screen, DeskPage Outline) : DeskStep;

/// <summary>The layout pass is done and the picture is the raid's inventory screen, for the in-raid glance (owner,
/// 2026-12-22): handed over only where a raid's screenshot is read, before any label.</summary>
public sealed record DeskRaidTold : DeskStep;

/// <summary>A region read, as the page will hold it (the reading's own, before the page in hand merges it).</summary>
public sealed record DeskRegionRead(DeskRegion Region) : DeskStep;

/// <summary>The desk's reading is whole; the stash marks and the Tasks check come after it.</summary>
public sealed record DeskRead(DeskReading Reading) : DeskStep;
