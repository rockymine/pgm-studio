using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>A tall step between two neighbouring columns.</summary>
/// <param name="Head">The column over it.</param>
/// <param name="Foot">The column under it.</param>
/// <param name="Height">The blocks between their tops.</param>
public readonly record struct SteepWall(Column Head, Column Foot, int Height);

/// <summary>The walls of a ground: the faces a hill breaks into, taller than the steeper stretches of a slope.</summary>
public static class SteepWalls
{
    /// <summary>The fewest blocks a step stands for it to be a wall.</summary>
    public const int Wall = 6;

    /// <summary>Every step of at least <paramref name="wall"/> blocks between two neighbouring columns.</summary>
    /// <param name="tops">The course each column tops at.</param>
    /// <param name="wall">The least height of a wall.</param>
    public static IEnumerable<SteepWall> Of(IReadOnlyDictionary<Column, int> tops, int wall = Wall) =>
        from column in tops
        from foot in column.Key.Beside()
        where tops.TryGetValue(foot, out var low) && column.Value - low >= wall
        select new SteepWall(column.Key, foot, column.Value - tops[foot]);
}
