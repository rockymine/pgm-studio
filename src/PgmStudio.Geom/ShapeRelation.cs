namespace PgmStudio.Geom;

/// <summary>How two shapes on one grid touch: apart, at a single corner, along an edge, or sharing ground.</summary>
public enum ShapeContact
{
    /// <summary>No column of either touches the other, with at least one column of gap between them.</summary>
    Apart,

    /// <summary>They meet at one corner point only, so a step between them is diagonal.</summary>
    Corner,

    /// <summary>They abut along an edge of positive length and share no column.</summary>
    Edge,

    /// <summary>They share at least one column.</summary>
    Overlap,
}

/// <summary>How two half-open rectangles on one grid lie to each other, read off what they share on each axis.
/// <see cref="AcrossX"/> and <see cref="AcrossZ"/> are the length both span on that axis: positive where they
/// overlap, zero where their edges meet, and the negated gap where they stand apart. Every relation a caller
/// asks of two rectangles (do they overlap, do they share an edge, how long is it, how wide is the gap) is a
/// property of these two numbers.</summary>
/// <param name="AcrossX">The length both span on x; negative is the gap between them.</param>
/// <param name="AcrossZ">The length both span on z; negative is the gap between them.</param>
public readonly record struct ShapeRelation(int AcrossX, int AcrossZ)
{
    /// <summary>The relation of two rectangles of block columns.</summary>
    public static ShapeRelation Of(ColumnRect a, ColumnRect b) =>
        new(Across(a.MinX, a.MaxX, b.MinX, b.MaxX), Across(a.MinZ, a.MaxZ, b.MinZ, b.MaxZ));

    /// <summary>The relation of two rectangles of plan cells, measured in cells.</summary>
    public static ShapeRelation Of(CellRect a, CellRect b) =>
        new(Across(a.X, a.MaxX, b.X, b.MaxX), Across(a.Z, a.MaxZ, b.Z, b.MaxZ));

    /// <summary>The relation of the block columns two PGM rectangles cover, read through
    /// <see cref="RegionSpan.Blocks(PgmRectangle)"/>.</summary>
    public static ShapeRelation Of(PgmRectangle a, PgmRectangle b) => Of(RegionSpan.Blocks(a), RegionSpan.Blocks(b));

    /// <summary>Which of the four ways they touch.</summary>
    public ShapeContact Contact =>
        AcrossX < 0 || AcrossZ < 0 ? ShapeContact.Apart
        : AcrossX > 0 && AcrossZ > 0 ? ShapeContact.Overlap
        : AcrossX == 0 && AcrossZ == 0 ? ShapeContact.Corner
        : ShapeContact.Edge;

    /// <summary>Whether they share a column.</summary>
    public bool Overlaps => Contact == ShapeContact.Overlap;

    /// <summary>Whether they abut along an edge of positive length without sharing a column.</summary>
    public bool SharesEdge => Contact == ShapeContact.Edge;

    /// <summary>Whether they share an edge or a column, so ground on one reaches the other by a straight step. A
    /// bare corner does not join.</summary>
    public bool Joins => Contact is ShapeContact.Edge or ShapeContact.Overlap;

    /// <summary>Whether they touch in any way, a bare corner included.</summary>
    public bool Touches => Contact != ShapeContact.Apart;

    /// <summary>The length of the edge they share, or 0 where they share none.</summary>
    public int EdgeLength => Contact == ShapeContact.Edge ? Math.Max(AcrossX, AcrossZ) : 0;

    /// <summary>The columns between them on x, 0 where they span a common x.</summary>
    public int GapX => Math.Max(0, -AcrossX);

    /// <summary>The columns between them on z, 0 where they span a common z.</summary>
    public int GapZ => Math.Max(0, -AcrossZ);

    /// <summary>The wider of the two axis gaps: the clearance a margin must exceed, measured as steps on the
    /// grid with diagonal steps allowed.</summary>
    public int Gap => Math.Max(GapX, GapZ);

    /// <summary>Whether they come nearer than <paramref name="margin"/> columns on both axes, so that either grown
    /// by the margin would share ground with the other. A pair exactly the margin apart is not nearer, and at a
    /// margin of 0 only shared ground is.</summary>
    public bool NearerThan(int margin) => AcrossX > -margin && AcrossZ > -margin;

    /// <summary>The straight distance across the gap, the axis gap where they span a common line on the other
    /// axis and the diagonal between the nearest corners otherwise.</summary>
    public double Distance => Math.Sqrt((double)GapX * GapX + (double)GapZ * GapZ);

    private static int Across(int aMin, int aMax, int bMin, int bMax) => Math.Min(aMax, bMax) - Math.Max(aMin, bMin);
}
