using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The land one side of a goal over the void looks at.</summary>
/// <param name="Side">The side of the goal.</param>
/// <param name="Gap">The blocks of void before the land.</param>
/// <param name="At">The nearest column of land on that side.</param>
/// <param name="Top">The course the land tops at there.</param>
public readonly record struct LandAhead(Side Side, int Gap, Column At, int Top);

/// <summary>A monument or core over the void and the land round it.</summary>
/// <param name="Lowest">The lowest course of the goal.</param>
/// <param name="Nearest">The blocks of void to the nearest land.</param>
/// <param name="OverLand">How many of its columns lie over land.</param>
/// <param name="Sides">Every side with land within <see cref="VoidGoals.Look"/> blocks, nearest first.</param>
public sealed record VoidGoal(int Lowest, int Nearest, int OverLand, IReadOnlyList<LandAhead> Sides);

/// <summary>Reads how a goal over the void lies to land.</summary>
public static class VoidGoals
{
    /// <summary>How far from a goal land is looked for, in blocks.</summary>
    public const int Look = 32;

    /// <summary>How the goal lies to the land, or null where all of it stands over land.</summary>
    public static VoidGoal? Of(Space space, Subject goal)
    {
        var own = goal.BlocksIn(space.Record);
        if (space.World is null || own.Count == 0 || !own.Keys.Any(cell => Extent.Void(space, cell))) return null;
        var columns = Columns.Of(own.Keys.Select(cell => (Column)cell));
        var near = columns.SelectMany(column => column.NearestWithin(Look, cell => !Extent.Void(space, cell)) is { } land ? new[] { column.StepsTo(land) } : [])
            .DefaultIfEmpty(Look + 1).Min();
        return new VoidGoal(own.Values.Min(courses => courses.Lowest), Math.Max(0, near - 1), columns.Count(column => !Extent.Void(space, column)),
            [.. new[] { Side.North, Side.East, Side.South, Side.West }.Select(side => Ahead(space, columns.Bounds, side)).OfType<LandAhead>().OrderBy(land => land.Gap)]);
    }

    private static LandAhead? Ahead(Space space, ColumnRect box, Side side) =>
        Enumerable.Range(0, Look).SelectMany(gap => Columns.Of(box.Strip(side, gap + 1)).Except(Columns.Of(box.Strip(side, gap)))
                .Where(column => !Extent.Void(space, column))
                .Select(column => (LandAhead?)new LandAhead(side, gap, column, HeightDifference.Ground(space.Record, column.X, column.Z)?.Top ?? space.Zones.Floor)))
            .FirstOrDefault();
}
