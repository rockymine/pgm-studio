namespace PgmStudio.Geom;

/// <summary>Joined block edges in one straight line, their inside on one side.</summary>
/// <param name="FromX">The low corner's x.</param>
/// <param name="FromZ">The low corner's z.</param>
/// <param name="ToX">The high corner's x.</param>
/// <param name="ToZ">The high corner's z.</param>
/// <param name="Inward">1 with the inside toward higher coordinates, -1 toward the lower.</param>
/// <param name="ReachesBefore">Whether an edge turns off at the low end.</param>
/// <param name="ReachesAfter">The same at the high end.</param>
public readonly record struct EdgeRun(int FromX, int FromZ, int ToX, int ToZ, int Inward, bool ReachesBefore, bool ReachesAfter)
{
    /// <summary>The row of blocks along its inner side.</summary>
    public ColumnRect Inside => FromX == ToX
        ? ColumnRect.FromSize(Inward > 0 ? FromX : FromX - 1, FromZ, 1, ToZ - FromZ)
        : ColumnRect.FromSize(FromX, Inward > 0 ? FromZ : FromZ - 1, ToX - FromX, 1);

    /// <summary>The side of its inner row it runs along.</summary>
    public Side Side => FromX == ToX ? Inward > 0 ? Side.West : Side.East : Inward > 0 ? Side.North : Side.South;

    /// <summary>The straight runs a set of block edges joins into, those along z first.</summary>
    public static IEnumerable<EdgeRun> Of(IEnumerable<BlockEdge> edges)
    {
        var upright = new SortedSet<(int X, int Inward, int Z)>();
        var across = new SortedSet<(int Z, int Inward, int X)>();
        foreach (var edge in edges)
        {
            if (edge.Inside.Z == edge.Outside.Z)
                upright.Add((Math.Max(edge.Inside.X, edge.Outside.X), edge.Inside.X > edge.Outside.X ? 1 : -1, edge.Inside.Z));
            else
                across.Add((Math.Max(edge.Inside.Z, edge.Outside.Z), edge.Inside.Z > edge.Outside.Z ? 1 : -1, edge.Inside.X));
        }
        var uprightAt = upright.Select(edge => (edge.X, edge.Z)).ToHashSet();
        var acrossAt = across.Select(edge => (edge.Z, edge.X)).ToHashSet();
        foreach (var ((x, inward), fromZ, toZ) in Runs(upright.Select(edge => ((edge.X, edge.Inward), edge.Z))))
        {
            var outsideX = inward > 0 ? x - 1 : x;
            yield return new EdgeRun(x, fromZ, x, toZ, inward, acrossAt.Contains((fromZ, outsideX)), acrossAt.Contains((toZ, outsideX)));
        }
        foreach (var ((z, inward), fromX, toX) in Runs(across.Select(edge => ((edge.Z, edge.Inward), edge.X))))
        {
            var outsideZ = inward > 0 ? z - 1 : z;
            yield return new EdgeRun(fromX, z, toX, z, inward, uprightAt.Contains((fromX, outsideZ)), uprightAt.Contains((toX, outsideZ)));
        }
    }

    private static IEnumerable<((int At, int Inward) Line, int From, int To)> Runs(IEnumerable<((int At, int Inward) Line, int At)> unit)
    {
        ((int At, int Inward) Line, int From, int To)? run = null;
        foreach (var (line, at) in unit)
        {
            if (run is { } open && open.Line == line && open.To == at) { run = (line, open.From, at + 1); continue; }
            if (run is { } done) yield return done;
            run = (line, at, at + 1);
        }
        if (run is { } last) yield return last;
    }
}
