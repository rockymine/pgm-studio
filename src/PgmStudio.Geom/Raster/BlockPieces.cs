namespace PgmStudio.Geom.Algorithms;

/// <summary>The pieces a set of blocks falls into when two blocks are joined only by a shared face.</summary>
public static class BlockPieces
{
    /// <summary>The pieces in the order the body first names a block of each, a piece from that block outward.</summary>
    public static IReadOnlyList<IReadOnlyList<BlockPlace>> Of(IEnumerable<BlockPlace> body)
    {
        IReadOnlyList<BlockPlace> blocks = [.. body];
        var remaining = blocks.ToHashSet();
        var pieces = new List<IReadOnlyList<BlockPlace>>();
        foreach (var seed in blocks)
        {
            if (!remaining.Remove(seed)) continue;
            var piece = new List<BlockPlace> { seed };
            for (var at = 0; at < piece.Count; at++)
                foreach (var face in BlockStep.Faces)
                    if (face.From(piece[at]) is var next && remaining.Remove(next)) piece.Add(next);
            pieces.Add(piece);
        }
        return pieces;
    }

    /// <summary>The largest piece of blocks joined face to face, on a tie the one with the least first block.</summary>
    public static HashSet<BlockPlace> Largest(IEnumerable<BlockPlace> body) =>
        Of(body.OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ThenBy(cell => cell.Z)).MaxBy(piece => piece.Count)?.ToHashSet() ?? [];
}
