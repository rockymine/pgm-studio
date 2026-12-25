using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>The arms of a ground too narrow to stand on; where the ground ends is no edge of one.</summary>
public static class NarrowArms
{
    /// <summary>The narrowest ground that is no arm, in blocks; an odd number.</summary>
    public const int Width = 3;

    /// <summary>The columns of raised arms, each with the height of the ground without the arm.</summary>
    public static IReadOnlyDictionary<Column, int> Raised(IReadOnlyDictionary<Column, int> tops, int width = Width) =>
        Unlike(tops, Spread(Spread(tops, width, Math.Min), width, Math.Max));

    /// <summary>The columns of sunk arms, each with the height of the ground without the arm.</summary>
    public static IReadOnlyDictionary<Column, int> Sunk(IReadOnlyDictionary<Column, int> tops, int width = Width) =>
        Unlike(tops, Spread(Spread(tops, width, Math.Max), width, Math.Min));

    private static Dictionary<Column, int> Unlike(IReadOnlyDictionary<Column, int> tops, Dictionary<Column, int> without) =>
        without.Where(column => column.Value != tops[column.Key]).ToDictionary(column => column.Key, column => column.Value);

    private static Dictionary<Column, int> Spread(IReadOnlyDictionary<Column, int> tops, int width, Func<int, int, int> pick)
    {
        Column[] window = [.. default(Column).Within(width / 2).Cells()];
        var spread = new Dictionary<Column, int>(tops.Count);
        foreach (var (cell, top) in tops)
        {
            var value = top;
            foreach (var step in window)
                if (tops.TryGetValue(cell.Shifted(step.X, step.Z), out var next)) value = pick(value, next);
            spread[cell] = value;
        }
        return spread;
    }
}
