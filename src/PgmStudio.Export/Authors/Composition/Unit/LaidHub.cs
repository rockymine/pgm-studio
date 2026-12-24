using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>A hub with its form laid: where its sides hold ground, and its holes.</summary>
/// <param name="Box">The box of the hub.</param>
/// <param name="Front">The side that looks at the enemy.</param>
/// <param name="Sides">What each side of the box holds.</param>
/// <param name="Holes">The holes of its form.</param>
public sealed record LaidHub(Box Box, Side Front, IReadOnlyList<BoxEdgeInterface> Sides, Columns Holes)
{
    /// <summary>The hub <paramref name="box"/> with its form laid, or null where the form does not fit it.</summary>
    public static LaidHub? Of(Box box, Frame frame)
    {
        if (HubBoxEmitter.Fill(box, out _) is not { } compound) return null;
        var land = Columns.Of([.. UnitRects.Lay(compound, box).Rects.Select(piece => piece.Rect)]);
        var bounds = ColumnRect.FromSize(0, 0, box.Rect.Width, box.Rect.Depth);
        return new(box, UnitSide.Front.On(frame), BoxInterfaces.Of(compound, bounds), land.Filled().Except(land));
    }

    /// <summary>The stretches of <paramref name="side"/> that hold ground, counted from its low end.</summary>
    public IReadOnlyList<Span> Ground(Side side) => Sides.First(held => held.Edge == side).Runs;

    /// <summary>How long <paramref name="side"/> is.</summary>
    public int Length(Side side) => Box.Rect.Along(side).Length;

    /// <summary>The middle of its holes along <paramref name="side"/>, or of the side where it has none.</summary>
    public double Middle(Side side)
    {
        if (Holes.IsEmpty) return Length(side) / 2.0;
        var onSide = Frame.OfSide(Box.Rect, side);
        var along = Holes.Select(hole => onSide.ToLocal(hole).X).ToList();
        return (along.Min() + along.Max() + 1) / 2.0;
    }
}
