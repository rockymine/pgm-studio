using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

internal static class Clearing
{
    internal static DocumentEdit? Move(Space space, Criterion criterion, Subject subject)
    {
        if (criterion is not { Against.Word: { } against, Limits: [{ Low: { } low }, ..] } || subject.Piece is not { Image: 0 } piece) return null;
        if (Array.IndexOf(PieceKinds.Props, piece.Kind) < 0) return null;
        if (space.Record.Listed(piece) is not { } prop || Extent.Box(space.Record, piece) is not { } box) return null;
        var holding = space.Holding(against, CourseSet.Span(box.MinY, box.LastY));
        var least = (int)low;
        var from = Columns.Of(subject.BlocksIn(space.Record).Keys.Select(cell => (Column)cell));
        var moves = new[] { Side.South, Side.North, Side.East, Side.West }.Select(side =>
        {
            var (moved, to) = (from, prop.Placement.Frame.Origin);
            for (var by = 1; by <= least + 1; by++)
            {
                var (dx, dz) = side.Outward();
                (moved, to) = (moved.Shifted(dx, dz), to.Shifted(dx, dz));
                if (Distance.Across([.. moved], holding, least - 1) is null) return (Side: side, By: by, To: to);
            }
            return (Side: side, By: int.MaxValue, To: to);
        });
        var nearest = moves.MinBy(move => move.By);
        return nearest.By == int.MaxValue ? null
            : DocumentEdit.Of(DocumentNames.Layout, $"dressing.props[{piece.Unit}]", DocumentEdit.Move, new { x = nearest.To.X, z = nearest.To.Z },
                $"move `dressing.props[{piece.Unit}]` {Wording.Count(nearest.By, "block")} {nearest.Side.ToString().ToLowerInvariant()} "
                + $"to ({nearest.To.X}, {nearest.To.Z})");
    }
}
