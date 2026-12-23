using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>One place the board reading names: what it is, which one, whose, and its columns.</summary>
/// <param name="Word">What it is, a <see cref="Vocabulary.BoardRegions"/> word.</param>
/// <param name="Number">Which one of its word; crossings into one zone share it.</param>
/// <param name="Team">The team it belongs to, or null for none.</param>
/// <param name="Columns">Its columns, in blocks.</param>
/// <param name="Edges">Its edges to the zone or the room it meets.</param>
/// <param name="Entered">The edges a lane is walked into over, or null.</param>
public sealed record BoardRegion(string Word, int Number, string? Team, Columns Columns, IReadOnlyList<BlockEdge> Edges, IReadOnlyList<BlockEdge>? Entered = null)
{
    /// <summary>The region as a subject a measure is asked of, its team as the part.</summary>
    public Subject Subject => new(SubjectKind.Region, Word, Team, Number: Number);
}
