namespace PgmStudio.Geom;

/// <summary>One block edge, from a column to the column beside it across that edge.</summary>
public readonly record struct BlockEdge(Column Inside, Column Outside)
{
    /// <summary>The side of the inner column the edge lies on.</summary>
    public Side Side => Sides.OfStep(Outside.X - Inside.X, Outside.Z - Inside.Z)!.Value;

    /// <summary>Every edge from a column of <paramref name="columns"/> to a column beside it that
    /// <paramref name="inside"/> does not hold, in the order the columns are given and, round each, east, west, south,
    /// north.</summary>
    public static IEnumerable<BlockEdge> Leaving(IEnumerable<Column> columns, Func<Column, bool> inside)
    {
        foreach (var column in columns)
            foreach (var beside in column.Beside())
                if (!inside(beside)) yield return new BlockEdge(column, beside);
    }

    /// <summary>Every edge between two columns <paramref name="owner"/> gives different owners, each once: from a
    /// column of <paramref name="columns"/> to the column east of it and to the one south of it. A column with no
    /// owner, on either side, is no seam.</summary>
    public static IEnumerable<BlockEdge> Seams<TOwner>(IEnumerable<Column> columns, Func<Column, TOwner?> owner)
        where TOwner : notnull
    {
        foreach (var column in columns)
        {
            if (owner(column) is not { } here) continue;
            foreach (var beside in new[] { column.Shifted(1, 0), column.Shifted(0, 1) })
                if (owner(beside) is { } there && !EqualityComparer<TOwner>.Default.Equals(here, there))
                    yield return new BlockEdge(column, beside);
        }
    }

    /// <summary>The edges joined corner to corner into chains, in the order their first edges are given.</summary>
    public static IReadOnlyList<IReadOnlyList<BlockEdge>> Chains(IEnumerable<BlockEdge> edges)
    {
        var chainAt = new Dictionary<Column, List<(BlockEdge Edge, int Place)>>();
        foreach (var (edge, place) in edges.Select((edge, place) => (edge, place)))
        {
            var met = edge.Ends.Select(end => chainAt.GetValueOrDefault(end)).OfType<List<(BlockEdge Edge, int Place)>>().Distinct().OrderByDescending(chain => chain.Count).ToList();
            var into = met.FirstOrDefault() ?? [];
            into.Add((edge, place));
            foreach (var other in met.Skip(1))
            {
                into.AddRange(other);
                foreach (var end in other.SelectMany(joined => joined.Edge.Ends)) chainAt[end] = into;
            }
            foreach (var end in edge.Ends) chainAt[end] = into;
        }
        return [.. chainAt.Values.Distinct().Select(chain => chain.OrderBy(joined => joined.Place).ToList()).OrderBy(chain => chain[0].Place).Select(chain => chain.Select(joined => joined.Edge).ToList())];
    }

    private Column[] Ends
    {
        get
        {
            var low = new Column(Math.Max(Inside.X, Outside.X), Math.Max(Inside.Z, Outside.Z));
            return [low, Inside.X == Outside.X ? low.Shifted(1, 0) : low.Shifted(0, 1)];
        }
    }
}
