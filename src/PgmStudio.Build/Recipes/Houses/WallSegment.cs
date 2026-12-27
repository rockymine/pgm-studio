using PgmStudio.Geom;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>One straight run of wall, from corner cell to corner cell.</summary>
/// <param name="Facing">The way its outward face points.</param>
/// <param name="Fixed">The line it stands on: a z where it runs along x.</param>
/// <param name="Lo">Its first cell along the line.</param>
/// <param name="Hi">Its last cell along the line.</param>
public readonly record struct WallSegment(Side Facing, int Fixed, int Lo, int Hi)
{
    /// <summary>Whether the wall runs along x.</summary>
    public bool AlongX => Facing.AlongX();

    /// <summary>How many blocks of wall the run holds, corner cells included.</summary>
    public int Length => Hi - Lo + 1;

    /// <summary>The column at <paramref name="along"/> on the line.</summary>
    public Column this[int along] => AlongX ? new(along, Fixed) : new(Fixed, along);

    /// <summary>Whether <paramref name="along"/> falls within the run.</summary>
    public bool Holds(int along) => along >= Lo && along <= Hi;

    /// <summary>The run without its two corner cells.</summary>
    public Span BetweenCorners => Span.FromLast(Lo + 1, Hi - 1);

    /// <summary>Where an opening may be cut: a block of wall further in than <see cref="BetweenCorners"/> at each end.</summary>
    public Span Seat => Span.FromLast(Lo + 2, Hi - 2);
}

/// <summary>A doorway taken out of one run of wall.</summary>
/// <param name="Wall">The run it is cut through.</param>
/// <param name="Lo">Its first cell along the run.</param>
/// <param name="Width">How many cells wide it is.</param>
public readonly record struct WallOpening(WallSegment Wall, int Lo, int Width)
{
    /// <summary>The cells it takes along the run.</summary>
    public Span Along => new(Lo, Lo + Width);
}
