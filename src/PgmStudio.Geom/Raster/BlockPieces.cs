namespace PgmStudio.Geom.Algorithms;

/// <summary>The pieces a set of blocks falls into when two blocks are joined only by a shared face.</summary>
public static class BlockPieces
{
    /// <summary>The largest piece of blocks joined face to face, on a tie the one with the least first block.</summary>
    public static HashSet<BlockPlace> Largest(IEnumerable<BlockPlace> body)
    {
        var remaining = body.ToHashSet();
        var largest = new HashSet<BlockPlace>();
        foreach (var seed in remaining.OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ThenBy(cell => cell.Z).ToList())
        {
            if (!remaining.Remove(seed)) continue;
            var piece = new HashSet<BlockPlace> { seed };
            var frontier = new Queue<BlockPlace>([seed]);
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
