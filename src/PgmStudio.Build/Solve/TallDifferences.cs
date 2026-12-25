using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>A tall height difference between two neighbouring columns.</summary>
/// <param name="Head">The column over it.</param>
/// <param name="Foot">The column under it.</param>
/// <param name="Height">The blocks between their tops.</param>
public readonly record struct TallDifference(Column Head, Column Foot, int Height);

/// <summary>The tall differences of a ground: what a hill breaks into, taller than the steeper stretches of a slope.</summary>
public static class TallDifferences
{
    /// <summary>The fewest blocks a height difference stands for it to be tall.</summary>
    public const int Least = 6;

    /// <summary>Every height difference of at least <paramref name="least"/> blocks between two neighbouring columns.</summary>
    /// <param name="tops">The course each column tops at.</param>
    /// <param name="least">The least height of a tall one.</param>
    public static IEnumerable<TallDifference> Of(IReadOnlyDictionary<Column, int> tops, int least = Least) =>
        from column in tops
        from foot in column.Key.Beside()
        where tops.TryGetValue(foot, out var low) && column.Value - low >= least
        select new TallDifference(column.Key, foot, column.Value - tops[foot]);
}
