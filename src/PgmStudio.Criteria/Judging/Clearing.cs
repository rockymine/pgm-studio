using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

internal static class Clearing
{
    private const int Bench = 2;

    internal static DocumentEdit? Edit(Space space, Criterion criterion, Subject subject) => Level(space, criterion, subject) ?? Move(space, criterion, subject);

    private static DocumentEdit? Level(Space space, Criterion criterion, Subject subject)
    {
        if (criterion is not { Subject.Part: { } part, Reads: { Measure: MeasureName.HeightDifference, Way: MeasureWay.Neighbours } } || part != StampParts.HouseFoundation) return null;
        if (subject.Piece is not { } room || Extent.Box(space.Record, subject) is not { } box) return null;
        var ring = box.Footprint.Grown(Bench);
        int[][] corners = [[ring.MinX, ring.MinZ], [ring.LastX, ring.MinZ], [ring.LastX, ring.LastZ], [ring.MinX, ring.LastZ]];
        return DocumentEdit.Of(DocumentNames.Layout, "modifiers", DocumentEdit.Add,
            new { id = $"bench-{room.Unit}-{room.Image}", op = ModifierOps.Level, top = box.MaxY,
                mask = new { areas = new[] { new { kind = MaskKinds.Polygon, points = corners } }, mirror = false } },
            $"add a Level modifier at {box.MaxY} over x between {ring.MinX} and {ring.LastX}, z between {ring.MinZ} and {ring.LastZ} to `modifiers`");
    }

    private static DocumentEdit? Move(Space space, Criterion criterion, Subject subject)
    {
        if (criterion is not { Reads.Measure: MeasureName.Distance, Against: { } against, Limits: [{ Low: { } low }, ..] } || subject.Piece is not { Image: 0 } piece) return null;
        if (Array.IndexOf(PieceKinds.Props, subject.Word) < 0) return null;
        if (space.Record.Listed(piece) is not { } prop || space.Record.Steps.Any(step => step.Piece == piece && step.Stage == BuildStages.GamePieces) || Distance.Over(space, subject) is not { } courses) return null;
        var holding = space.Holding(against, courses, piece);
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
