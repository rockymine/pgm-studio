using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>Groups the blocks of a finding into the places they lie in.</summary>
internal static class Places
{
    private const int Most = 3;

    /// <summary>The places with the most blocks, and how many places there are.</summary>
    internal static (IReadOnlyList<FoundPlace> Largest, int Count) Of(IReadOnlyList<BlockPlace> blocks)
    {
        var parts = Columns.Of(blocks.Select(block => block.Column)).Components();
        var held = parts.Index().SelectMany(part => part.Item.Select(column => (column, part.Index))).ToDictionary(entry => entry.column, entry => entry.Index);
        var largest = blocks.GroupBy(block => held[block.Column])
            .Select(place => (At: DistanceTransform.Inmost(parts[place.Key]), Blocks: FoundBlocks.Of([.. place], 0)!))
            .OrderByDescending(place => place.Blocks.Count).ThenBy(place => place.At).Take(Most)
            .Select(place => new FoundPlace(place.Blocks.Count, [place.At.X, place.At.Z], place.Blocks.Min, place.Blocks.Max));
        return ([.. largest], parts.Count);
    }
}
