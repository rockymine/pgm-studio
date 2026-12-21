using PgmStudio.Geom;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Vocabulary;

namespace PgmStudio.Migrations.Migrations.M0110;

using PgmStudio.Pgm;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Build.Composition.Derive;

internal static class BoardVoids
{
    public static BoardModel Declare(BoardModel plan)
    {
        var missing = Undeclared(plan);
        if (missing.Count == 0) return plan;

        // A fresh document rather than the caller's — a compile must not mutate the plan handed to it.
        var declared = BoardModel.Parse(plan.ToJson())!;
        var next = 1;
        var taken = plan.Pieces.Select(p => p.Id).ToHashSet();
        foreach (var (rect, mirrors) in missing)
        {
            string id;
            do { id = $"void-{next++}"; } while (!taken.Add(id));
            declared.Pieces.Add(new BoardPiece
            {
                Id = id,
                Role = PieceRoles.Buffer,
                Rect = rect,
                Mirrors = mirrors ? null : false,
            });
        }
        return declared;
    }

    public static IReadOnlyList<(CellRect Rect, bool Mirrors)> Undeclared(BoardModel plan)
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

        var found = new List<(CellRect, bool)>();
        foreach (var component in graph.Components)
        {
            var pieces = component.Select(id => graph.Piece(id)!.Value).ToList();
            var compound = pieces.Select(piece => Cells(piece.Rect, cell)).ToList();
            foreach (var (minX, minZ, maxX, maxZ) in RectilinearUnion.EnclosedVoids(compound, [.. ground, .. declared]))
                found.Add((CellRect.FromBounds(minX, minZ, maxX, maxZ), pieces[0].Mirrors));
        }
        return found;
    }

    private static (int MinX, int MinZ, int MaxX, int MaxZ) Cells(ColumnRect rect, int cell)
        => (rect.MinX / cell, rect.MinZ / cell, rect.MaxX / cell, rect.MaxZ / cell);

    private static (int MinX, int MinZ, int MaxX, int MaxZ) Bounds(CellRect rect)
        => (rect.X, rect.Z, rect.X + rect.Width, rect.Z + rect.Height);
}
