using PgmStudio.Geom;

namespace PgmStudio.Build.Lay;

/// <summary>The water the modifiers of a sketch made, and the floor it pours down to past the edge of the ground.</summary>
/// <param name="Columns">Each wet cell. The surface is in the unit of a column's top, so the fill reaches the
/// block under it.</param>
/// <param name="FallFloor">The lowest y falling water reaches: the bottom of the ground the board built.</param>
public sealed record StackedWater(
    IReadOnlyDictionary<Column, WetColumn> Columns,
    int FallFloor = 0);

/// <summary>One column the water of the modifier stack stands in.</summary>
/// <param name="Surface">The course over the top of its water.</param>
/// <param name="Body">The modifier whose water it is.</param>
public readonly record struct WetColumn(int Surface, string Body);
