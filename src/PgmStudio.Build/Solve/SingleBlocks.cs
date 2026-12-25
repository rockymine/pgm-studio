using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>A column that stands over or under at least <see cref="SingleBlocks.StandsOutFrom"/> of its four neighbours.</summary>
/// <param name="Cell">The column.</param>
/// <param name="Top">The course it tops at.</param>
/// <param name="Beside">The tops of the neighbours the surface holds, lowest first.</param>
public sealed record SingleBlock(Column Cell, int Top, IReadOnlyList<int> Beside)
{
    /// <summary>Whether it stands over them; under them where false.</summary>
    public bool Raised => Beside[SingleBlocks.StandsOutFrom - 1] < Top;

    /// <summary>Whether it stands over or under all four neighbours.</summary>
    public bool Alone => Beside.Count == 4 && (Raised ? Beside[^1] < Top : Beside[0] > Top);

    /// <summary>The nearest height of the three neighbours it stands out from the most.</summary>
    public int Nearest => Raised ? Beside[SingleBlocks.StandsOutFrom - 1] : Beside[^SingleBlocks.StandsOutFrom];
}

/// <summary>The columns of a surface that stand out from the ground beside them on their own.</summary>
public static class SingleBlocks
{
    /// <summary>How many neighbours a column stands out from, and the fewest it needs.</summary>
    public const int StandsOutFrom = 3;

    /// <summary>Every single block; a column off the surface is no neighbour, so a corner is never one.</summary>
    /// <param name="tops">The course each column tops at.</param>
    public static IEnumerable<SingleBlock> Of(IReadOnlyDictionary<Column, int> tops)
    {
        foreach (var (cell, top) in tops)
        {
            int higher = 0, lower = 0;
            foreach (var beside in cell.Beside())
                if (tops.TryGetValue(beside, out var next))
                {
                    if (next > top) higher++;
                    else if (next < top) lower++;
                }
            if (higher >= StandsOutFrom || lower >= StandsOutFrom)
                yield return new SingleBlock(cell, top, [.. cell.Beside().Where(tops.ContainsKey).Select(beside => tops[beside]).Order()]);
        }
    }
}
