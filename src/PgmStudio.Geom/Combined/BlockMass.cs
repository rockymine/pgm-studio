namespace PgmStudio.Geom;

/// <summary>Blocks that hang together by their faces, edges and corners not counting.</summary>
public static class BlockMass
{
    /// <summary>The masses in the order the body first names a block of each, a mass from that block outward.</summary>
    public static IReadOnlyList<IReadOnlyList<BlockPlace>> Components(IEnumerable<BlockPlace> body)
    {
        IReadOnlyList<BlockPlace> blocks = [.. body];
        var remaining = blocks.ToHashSet();
        var masses = new List<IReadOnlyList<BlockPlace>>();
        foreach (var seed in blocks)
            if (remaining.Remove(seed)) masses.Add([.. Reached([seed], remaining.Remove)]);
        return masses;
    }

    /// <summary>The largest mass, on a tie the one with the least first block.</summary>
    public static HashSet<BlockPlace> Largest(IEnumerable<BlockPlace> body) =>
        Components(body.OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ThenBy(cell => cell.Z)).MaxBy(mass => mass.Count)?.ToHashSet() ?? [];

    /// <summary>The body less every block that touches it by one face only, until there is none.</summary>
    public static HashSet<BlockPlace> Trimmed(IEnumerable<BlockPlace> body)
    {
        var kept = body.ToHashSet();
        while (kept.RemoveWhere(block => BlockStep.Faces.Count(step => kept.Contains(step.From(block))) == 1) > 0) { }
        return kept;
    }

    /// <summary>The seeds and every block reached from them face by face, breadth first, as the answer is read.</summary>
    /// <param name="seeds">The blocks the walk starts from, already marked by the caller.</param>
    /// <param name="join">Asked at every face, so it must mark what it accepts.</param>
    public static IEnumerable<BlockPlace> Reached(IEnumerable<BlockPlace> seeds, Func<BlockPlace, bool> join)
    {
        var open = new Queue<BlockPlace>(seeds);
        while (open.TryDequeue(out var block))
        {
            yield return block;
            foreach (var face in BlockStep.Faces)
                if (face.From(block) is var next && join(next)) open.Enqueue(next);
        }
    }
}
