using PgmStudio.Geom;
using PgmStudio.Build.Composition.Boards;

namespace PgmStudio.Build.Composition;

/// <summary>The line between two facing strips of cells, where a wall may stand.</summary>
/// <param name="Before">The strip on its low side.</param>
/// <param name="After">The strip on its high side.</param>
/// <param name="Toward">The side of the low strip the line lies on.</param>
public readonly record struct WallSeam(ColumnRect Before, ColumnRect After, Side Toward)
{
    /// <summary>The line along <paramref name="side"/> of <paramref name="rect"/>.</summary>
    public static WallSeam On(ColumnRect rect, Side side)
    {
        ColumnRect inside = rect.Strip(side, -1), outside = rect.Strip(side, 1);
        return side.Positive() ? new(inside, outside, side) : new(outside, inside, side.Opposite());
    }

    /// <summary>How many cells long it is.</summary>
    public int Length => Before.Along(Toward).Length;

    /// <summary>The cells that face each other across it.</summary>
    public IEnumerable<SeamFace> Faces() => Before.Cells().Zip(After.Cells(), (before, after) => new SeamFace(before, after));

    /// <summary>The cells just past its two ends.</summary>
    public IEnumerable<Column> Ends()
    {
        Side[] ends = Toward.AlongX() ? [Side.West, Side.East] : [Side.North, Side.South];
        foreach (var strip in new[] { Before, After })
            foreach (var end in ends)
                foreach (var cell in strip.Strip(end, 1).Cells()) yield return cell;
    }
}

/// <summary>Two cells that face each other across a line.</summary>
/// <param name="Before">The cell on its low side.</param>
/// <param name="After">The cell on its high side.</param>
public readonly record struct SeamFace(Column Before, Column After);

/// <summary>A rectangle cut in two along a line.</summary>
/// <param name="Whole">The rectangle.</param>
/// <param name="Low">Its part on the low side.</param>
/// <param name="High">Its part on the high side.</param>
public sealed record RectCut(UnitRect Whole, ColumnRect Low, ColumnRect High);

/// <summary>A line a wall may stand on.</summary>
/// <param name="Seam">The line.</param>
/// <param name="Cut">The piece it cuts in two, or null.</param>
/// <param name="Standoff">The blocks of walk between it and the room.</param>
public sealed record WallPlace(WallSeam Seam, RectCut? Cut, int Standoff)
{
    /// <summary>How far it lies from the best standoff, any place past the greatest one counting as further.</summary>
    public int OffTheStandoff => Standoff <= ApproachWall.StandoffMaxBlocks
        ? Math.Abs(Standoff - (ApproachWall.StandoffMinBlocks + ApproachWall.StandoffMaxBlocks) / 2)
        : Standoff - ApproachWall.StandoffMinBlocks;
}
