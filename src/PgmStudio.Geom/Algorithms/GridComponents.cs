namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// The connected parts of a set of grid cells as lists, the form a reader that keeps cells in lists takes.
/// The parts are <see cref="Columns.Components"/>'s; this orders them by their first cell in raster order (x
/// then z) and lists each part's cells in that order, so ids derived from the result are reproducible whatever
/// order the caller supplied the cells in.
/// </summary>
public static class GridComponents
{
    /// <summary>
    /// The cells partitioned into connected components. <paramref name="connectivity"/> is 4 (orthogonal) or 8
    /// (orthogonal + diagonal). Two in-set neighbours join when <paramref name="canJoin"/> is null or returns
    /// true for the (current, neighbour) pair, which must answer the same either way round.
    /// </summary>
    public static List<List<(int X, int Z)>> Label(
        IEnumerable<(int X, int Z)> cells,
        int connectivity = 4,
        Func<(int X, int Z), (int X, int Z), bool>? canJoin = null)
    {
        var neighbours = connectivity == 8 ? Neighbours.Eight : Neighbours.Four;
        Func<Column, Column, bool>? joins = canJoin is null ? null : (from, to) => canJoin(from, to);
        return [.. Columns.Of(cells.Select(column => (Column)column)).Components(neighbours, joins)
            .Select(part => part.Select(column => (column.X, column.Z)).OrderBy(cell => cell.X).ThenBy(cell => cell.Z).ToList())
            .OrderBy(part => part[0].X).ThenBy(part => part[0].Z)];
    }
}
