using PgmStudio.Contracts;

namespace PgmStudio.Api.Tests;

/// <summary>What a columns payload holds, read out of its run stride
/// <c>[x, z, runCount, (yTop, yBottom, colour, layer) × runCount]</c>.</summary>
internal static class ColumnsRead
{
    private static IEnumerable<(int X, int Z, int Top, int Bottom, string Colour)> Runs(WorldColumnsDto columns)
    {
        for (var at = 0; at < columns.Cols.Count;)
        {
            var (x, z, count) = (columns.Cols[at], columns.Cols[at + 1], columns.Cols[at + 2]);
            at += 3;
            for (var run = 0; run < count; run++, at += 4)
                yield return (x, z, columns.Cols[at], columns.Cols[at + 1], columns.Palette[columns.Cols[at + 2]]);
        }
    }

    /// <summary>Every colour standing anywhere in it.</summary>
    public static HashSet<string> Colours(WorldColumnsDto columns) => Runs(columns).Select(run => run.Colour).ToHashSet();

    /// <summary>The colour on top of each column, as a view from above shows it.</summary>
    public static HashSet<string> Tops(WorldColumnsDto columns)
        => Runs(columns).GroupBy(run => (run.X, run.Z)).Select(column => column.MaxBy(run => run.Top).Colour).ToHashSet();

    /// <summary>The courses from the lowest block to the highest.</summary>
    public static int Tall(WorldColumnsDto columns) => Runs(columns).Max(run => run.Top) - Runs(columns).Min(run => run.Bottom);

    /// <summary>How many blocks of one colour stand in it.</summary>
    public static int Count(WorldColumnsDto columns, string colour)
        => Runs(columns).Where(run => run.Colour == colour).Sum(run => run.Top - run.Bottom + 1);
}
