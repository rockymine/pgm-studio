using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Compose;

/// <summary>
/// The compile step that gives a composed board's negative space a name (docs/tools/generator.md). Terrain is
/// stated by the pieces that generate it, so the ground a compound encircles and no piece covers, a ring hub's
/// hole, is void by omission. Every enclosed void becomes a <see cref="PieceRoles.Buffer"/> piece, the role that
/// means reserved empty space, and compiles to a subtract shape.
///
/// <para><b>A hole is never scenery.</b> What a compound encircles is ground players go round, the middle of a
/// <c>donut</c> wool room or the yard of a ring hub, so it is stated as negative space and a later shape that
/// puts ground back in it is named (<c>SK13</c>).</para>
/// </summary>
public static class BoardVoids
{
    /// <summary>The board with a buffer piece over every enclosed void, its markers named. Returns the same
    /// instance when there is none.</summary>
    public static ComposedBoard Declare(ComposedBoard plan)
    {
        var missing = Undeclared(plan);
        if (missing.Count == 0) return plan;

        var next = 1;
        var taken = plan.Pieces.Select(p => p.Id).ToHashSet();
        var buffers = new List<BoardPiece>();
        foreach (var rect in missing)
        {
            string id;
            do { id = $"void-{next++}"; } while (!taken.Add(id));
            buffers.Add(new BoardPiece(id, PieceRoles.Buffer, rect));
        }
        return plan.WithPieces(buffers);
    }

    /// <summary>The enclosed voids no buffer covers yet, as cell rects: what <see cref="Declare"/> adds.</summary>
    private static List<CellRect> Undeclared(ComposedBoard plan)
    {
        var graph = ContactGraph.Build(plan);
        var cell = graph.Cell;

        // A void is enclosed by a whole component, whatever height its pieces stand at: a hole ringed by five
        // pieces at five surfaces is the same hole as one ringed by five pieces at one, and it is players who
        // walk round it rather than the compiler's shape emission. Everything that generates terrain counts as
        // ground against it, whatever component it belongs to, so a void a stepped plateau seats a piece into
        // is a plateau and never reported.
        var ground = graph.Pieces.Select(p => Cells(p.Rect, cell)).ToList();
        var declared = plan.Pieces
            .Where(p => p.Role == PieceRoles.Buffer)
            .Select(p => Bounds(p.Rect)).ToList();

        var found = new List<CellRect>();
        foreach (var component in graph.Components)
        {
            var pieces = component.Select(id => graph.Piece(id)!.Value).ToList();
            var compound = pieces.Select(piece => Cells(piece.Rect, cell)).ToList();
            foreach (var (minX, minZ, maxX, maxZ) in RectilinearUnion.EnclosedVoids(compound, [.. ground, .. declared]))
                found.Add(CellRect.FromBounds(minX, minZ, maxX, maxZ));
        }
        return found;
    }

    private static (int MinX, int MinZ, int MaxX, int MaxZ) Cells(ColumnRect rect, int cell)
        => (rect.MinX / cell, rect.MinZ / cell, rect.MaxX / cell, rect.MaxZ / cell);

    private static (int MinX, int MinZ, int MaxX, int MaxZ) Bounds(CellRect rect)
        => (rect.X, rect.Z, rect.X + rect.Width, rect.Z + rect.Height);
}
