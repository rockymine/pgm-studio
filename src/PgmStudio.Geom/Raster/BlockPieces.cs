namespace PgmStudio.Geom.Algorithms;

/// <summary>The pieces a set of blocks falls into when two blocks are joined only by a shared face.</summary>
public static class BlockPieces
{
    /// <summary>The largest piece of a body whose blocks are joined face to face; every block touching it by no
    /// face is a stray and is dropped. Ties keep the piece whose first block comes first in x, y, z
    /// order.</summary>
    public static HashSet<(int X, int Y, int Z)> Largest(IEnumerable<(int X, int Y, int Z)> body)
    {
        var remaining = body.ToHashSet();
        var largest = new HashSet<(int X, int Y, int Z)>();
        foreach (var seed in remaining.OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ThenBy(cell => cell.Z).ToList())
        {
            if (!remaining.Remove(seed)) continue;
            var piece = new HashSet<(int X, int Y, int Z)> { seed };
            var frontier = new Queue<(int X, int Y, int Z)>([seed]);
            while (frontier.Count > 0)
            {
                var (x, y, z) = frontier.Dequeue();
                foreach (var next in new[] { (x + 1, y, z), (x - 1, y, z), (x, y + 1, z), (x, y - 1, z), (x, y, z + 1), (x, y, z - 1) })
                    if (remaining.Remove(next))
                    {
                        piece.Add(next);
                        frontier.Enqueue(next);
                    }
            }
            if (piece.Count > largest.Count) largest = piece;
        }
        return largest;
    }
}
