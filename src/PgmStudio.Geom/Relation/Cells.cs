namespace PgmStudio.Geom;

/// <summary>What stands between two places of a column set: the ways round a hole, and the ground that holds them apart.</summary>
public static class Cells
{
    /// <summary>On how many sides of <paramref name="hole"/>, 0 to 2, a route passes, cut along x where <paramref name="horizontal"/>.</summary>
    public static int WaysRound(Column from, Column to, Columns hole, Columns within, bool horizontal = true)
    {
        if (hole.IsEmpty || !within.Contains(from) || !within.Contains(to)) return 0;
        var bounds = within.Bounds.Around(hole.Bounds);
        var ends = Columns.Of([from, to]);
        return new[] { true, false }.Count(forward =>
            within.Except(RayCut(hole, bounds, horizontal, forward).Except(ends)).Reached([from]).Contains(to));
    }

    /// <summary>The columns from the edge of <paramref name="hole"/> along its median line out to <paramref name="bounds"/>.</summary>
    public static Columns RayCut(Columns hole, ColumnRect bounds, bool horizontal, bool forward)
    {
        if (hole.IsEmpty) return Columns.Empty;
        var line = hole.Select(column => horizontal ? column.Z : column.X).Order().ElementAt(hole.Count / 2);
        var on = hole.Where(column => (horizontal ? column.Z : column.X) == line).Select(column => horizontal ? column.X : column.Z).ToList();
        return Columns.Where(bounds, column =>
        {
            var (across, along) = horizontal ? (column.Z, column.X) : (column.X, column.Z);
            return across == line && (forward ? along > on.Max() : along < on.Min());
        });
    }

    /// <summary>The shortest walk through <paramref name="within"/> that joins two places and cuts no corner, or empty.</summary>
    public static IReadOnlyList<Column> ShortestWay(Columns from, Columns to, Columns within)
    {
        var length = new Dictionary<Column, double>();
        var before = new Dictionary<Column, Column>();
        var frontier = new PriorityQueue<Column, double>();
        foreach (var start in from.Intersect(within)) { length[start] = 0; frontier.Enqueue(start, 0); }
        while (frontier.TryDequeue(out var column, out var walked))
        {
            if (walked > length[column]) continue;
            if (to.Contains(column))
            {
                var way = new List<Column> { column };
                while (before.TryGetValue(way[^1], out var last)) way.Add(last);
                way.Reverse();
                return way;
            }
            foreach (var next in column.Beside(Neighbours.Eight))
            {
                if (!within.Contains(next) || !within.Contains(next.X, column.Z) || !within.Contains(column.X, next.Z)) continue;
                var reached = walked + column.DistanceTo(next);
                if (length.TryGetValue(next, out var held) && held <= reached) continue;
                (length[next], before[next]) = (reached, column);
                frontier.Enqueue(next, reached);
            }
        }
        return [];
    }

    /// <summary>Whether two held columns anywhere meet at a corner alone, the two beside that corner both unheld.</summary>
    public static bool HasDiagonalPinch(Columns cells) =>
        cells.Any(column => new[] { -1, 1 }.Any(side =>
            cells.Contains(column.Shifted(side, 1)) && !cells.Contains(column.Shifted(side, 0)) && !cells.Contains(column.Shifted(0, 1))));

    /// <summary>The fewest columns that keep the two ends apart, empty where they already are, null where they touch.</summary>
    public static Columns? MinVertexCut(Columns from, Columns to, Columns within)
    {
        var ends = from.Intersect(within);
        var far = to.Intersect(within);
        if (ends.IsEmpty || far.IsEmpty || ShapeRelation.Of(ends, far).Joins) return null;

        var index = new Dictionary<Column, int>();
        foreach (var cell in within) index[cell] = index.Count;
        const int unbounded = int.MaxValue / 4;
        var residual = new Dictionary<int, int>[index.Count * 2 + 2];
        for (var node = 0; node < residual.Length; node++) residual[node] = [];
        void Link(int tail, int head, int amount)
        {
            residual[tail][head] = residual[tail].GetValueOrDefault(head) + amount;
            residual[head].TryAdd(tail, 0);
        }
        foreach (var (cell, id) in index)
        {
            Link(id * 2, id * 2 + 1, ends.Contains(cell) || far.Contains(cell) ? unbounded : 1);
            foreach (var side in cell.Beside())
                if (index.TryGetValue(side, out var other)) Link(id * 2 + 1, other * 2, unbounded);
        }
        var source = residual.Length - 2;
        var sink = residual.Length - 1;
        foreach (var cell in ends) Link(source, index[cell] * 2, unbounded);
        foreach (var cell in far) Link(index[cell] * 2 + 1, sink, unbounded);
        var parent = new int[residual.Length];
        while (true)
        {
            Array.Fill(parent, -1);
            parent[source] = source;
            var queue = new Queue<int>();
            queue.Enqueue(source);
            while (queue.Count > 0 && parent[sink] < 0)
            {
                var node = queue.Dequeue();
                foreach (var (next, left) in residual[node])
                    if (left > 0 && parent[next] < 0) { parent[next] = node; queue.Enqueue(next); }
            }
            if (parent[sink] < 0) break;
            var bottleneck = unbounded;
            for (var node = sink; node != source; node = parent[node])
                bottleneck = Math.Min(bottleneck, residual[parent[node]][node]);
            for (var node = sink; node != source; node = parent[node])
            {
                residual[parent[node]][node] -= bottleneck;
                residual[node][parent[node]] += bottleneck;
            }
        }

        var reached = new bool[residual.Length];
        var walk = new Queue<int>();
        reached[source] = true;
        walk.Enqueue(source);
        while (walk.Count > 0)
        {
            var node = walk.Dequeue();
            foreach (var (next, left) in residual[node])
                if (left > 0 && !reached[next]) { reached[next] = true; walk.Enqueue(next); }
        }
        return Columns.Of(index.Where(pair => reached[pair.Value * 2] && !reached[pair.Value * 2 + 1]).Select(pair => pair.Key));
    }
}
