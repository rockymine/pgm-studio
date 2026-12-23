namespace PgmStudio.Geom;

/// <summary>How two shapes on one grid touch: apart, at a single corner, along an edge, or sharing ground.</summary>
public enum ShapeContact
{
    /// <summary>No column of either touches the other, with at least one column of gap between them.</summary>
    Apart,

    /// <summary>They meet at corners only, so every step between them is diagonal.</summary>
    Corner,

    /// <summary>They abut along an edge of positive length and share no column.</summary>
    Edge,

    /// <summary>They share at least one column.</summary>
    Overlap,
}

/// <summary>How two shapes on one grid lie to each other: how they touch, the length of the edge they share,
/// and the steps and distance between their nearest columns. Every relation a caller asks of two shapes (do
/// they overlap, do they share an edge, how long is it, how wide is the gap, are they nearer than a margin)
/// is a property of this answer. Two column sets are related by their columns, whatever outline drew them; a
/// rectangle is answered by the same rule from its bounds alone.</summary>
/// <param name="Contact">Which of the four ways they touch.</param>
/// <param name="EdgeLength">The unit edges where a column of one stands beside a column of the other, 0 where
/// they share ground or do not abut.</param>
/// <param name="Reach">The fewest steps, diagonal ones allowed, from a column of one to a column of the other:
/// 0 where they overlap and 1 where they touch.</param>
/// <param name="Distance">The straight distance across the gap between their nearest columns, 0 where they
/// touch.</param>
public readonly record struct ShapeRelation(ShapeContact Contact, int EdgeLength, int Reach, double Distance)
{
    /// <summary>The relation of two rectangles of block columns.</summary>
    public static ShapeRelation Of(ColumnRect a, ColumnRect b) =>
        Spanning(Across(a.MinX, a.MaxX, b.MinX, b.MaxX), Across(a.MinZ, a.MaxZ, b.MinZ, b.MaxZ));

    /// <summary>The stretch of <paramref name="a"/>'s side that <paramref name="b"/> abuts, or null where no side abuts.</summary>
    public static EdgeSpan? SharedEdge(ColumnRect a, ColumnRect b)
    {
        foreach (var side in (Side[])[Side.East, Side.West, Side.South, Side.North])
        {
            var (out1, out2) = (a.Across(side), b.Across(side));
            if (side.Positive() ? out1.Max != out2.Min : out1.Min != out2.Max) continue;
            var (mine, theirs) = (a.Along(side), b.Along(side));
            if (mine.Shared(theirs) > 0)
                return new EdgeSpan(side, new Span(Math.Max(mine.Min, theirs.Min), Math.Min(mine.Max, theirs.Max)));
        }
        return null;
    }

    /// <summary>The relation of the block columns two PGM rectangles cover.</summary>
    public static ShapeRelation Of(Rectangle a, Rectangle b) => Of(RegionSpan.Blocks(a), RegionSpan.Blocks(b));

    /// <summary>The relation of two column sets, by their columns. An empty set is apart from everything, at no
    /// reach.</summary>
    public static ShapeRelation Of(Columns a, Columns b)
    {
        if (a.IsEmpty || b.IsEmpty) return new(ShapeContact.Apart, 0, int.MaxValue, double.PositiveInfinity);
        if (a.Overlaps(b)) return new(ShapeContact.Overlap, 0, 0, 0);

        var near = b.Rim(Neighbours.Eight);
        var edges = 0;
        var corner = false;
        foreach (var column in a.Rim(Neighbours.Eight))
        {
            edges += column.Beside(Neighbours.Four).Count(near.Contains);
            corner = corner || column.Beside(Neighbours.Eight).Any(near.Contains);
        }
        if (edges > 0) return new(ShapeContact.Edge, edges, 1, 0);
        if (corner) return new(ShapeContact.Corner, 0, 1, 0);

        var reach = int.MaxValue;
        var distance = double.PositiveInfinity;
        foreach (var from in a.Rim(Neighbours.Eight))
            foreach (var to in near)
            {
                int stepsX = Math.Abs(from.X - to.X), stepsZ = Math.Abs(from.Z - to.Z);
                reach = Math.Min(reach, from.StepsTo(to));
                distance = Math.Min(distance, Straight(stepsX - 1, stepsZ - 1));
            }
        return new(ShapeContact.Apart, 0, reach, distance);
    }

    /// <summary>The two nearest columns of two sets that share none, or null where one is empty.</summary>
    public static (Column From, Column To)? NearestPair(Columns a, Columns b)
    {
        var far = b.Rim(Neighbours.Eight);
        (Column, Column)? nearest = null;
        var least = double.PositiveInfinity;
        foreach (var from in a.Rim(Neighbours.Eight))
            foreach (var to in far)
                if (Straight(Math.Abs(from.X - to.X) - 1, Math.Abs(from.Z - to.Z) - 1) is var distance && distance < least)
                    (nearest, least) = ((from, to), distance);
        return nearest;
    }

    /// <summary>Whether they share a column.</summary>
    public bool Overlaps => Contact == ShapeContact.Overlap;

    /// <summary>Whether they abut along an edge of positive length without sharing a column.</summary>
    public bool SharesEdge => Contact == ShapeContact.Edge;

    /// <summary>Whether they share an edge or a column, so ground on one reaches the other by a straight step. A
    /// bare corner does not join.</summary>
    public bool Joins => Contact is ShapeContact.Edge or ShapeContact.Overlap;

    /// <summary>Whether they touch in any way, a bare corner included.</summary>
    public bool Touches => Contact != ShapeContact.Apart;

    /// <summary>The columns between them along the fewest steps, diagonal ones allowed: 0 where they touch. The
    /// clearance a margin must exceed.</summary>
    public int Gap => Math.Max(0, Reach - 1);

    /// <summary>Whether they come within <paramref name="margin"/> columns of each other, so that either grown by
    /// the margin with diagonal steps would share ground with the other. A pair exactly the margin apart is not
    /// nearer, and at a margin of 0 only shared ground is.</summary>
    public bool NearerThan(int margin) => Reach <= margin;

    // Two rectangles spanning a common length on each axis, negative where a gap lies between them.
    private static ShapeRelation Spanning(int acrossX, int acrossZ)
    {
        if (acrossX > 0 && acrossZ > 0) return new(ShapeContact.Overlap, 0, 0, 0);
        int gapX = Math.Max(0, -acrossX), gapZ = Math.Max(0, -acrossZ);
        if (gapX > 0 || gapZ > 0) return new(ShapeContact.Apart, 0, Math.Max(gapX, gapZ) + 1, Straight(gapX, gapZ));
        return acrossX == 0 && acrossZ == 0
            ? new(ShapeContact.Corner, 0, 1, 0)
            : new(ShapeContact.Edge, Math.Max(acrossX, acrossZ), 1, 0);
    }

    private static double Straight(int gapX, int gapZ)
    {
        gapX = Math.Max(0, gapX);
        gapZ = Math.Max(0, gapZ);
        return Math.Sqrt((double)gapX * gapX + (double)gapZ * gapZ);
    }

    private static int Across(int aMin, int aMax, int bMin, int bMax) => Math.Min(aMax, bMax) - Math.Max(aMin, bMin);
}
