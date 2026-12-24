using PgmStudio.Build.Composition;
using PgmStudio.Geom;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>One side of a box, read off the form laid in it.</summary>
/// <param name="Edge">The side.</param>
/// <param name="Intervals">The stretch each piece takes on it, from the low end up.</param>
/// <param name="Parts">The part each stretch is, in the same order.</param>
public sealed record BoxEdgeInterface(Side Edge, IReadOnlyList<EdgeSpan> Intervals, IReadOnlyList<string> Parts)
{
    /// <summary>The first stretch that is <paramref name="part"/>, or null.</summary>
    public EdgeSpan? Of(string part) => Intervals.Zip(Parts).Where(pair => pair.Second == part).Select(pair => (EdgeSpan?)pair.First).FirstOrDefault();

    /// <summary>The stretches ground takes on it, abutting ones as one.</summary>
    public IReadOnlyList<Span> Runs => Span.Merged(Intervals.Select(interval => interval.Span));
}

/// <summary>The sides of a box, read off the form laid in it.</summary>
public static class BoxInterfaces
{
    /// <summary>The four sides of <paramref name="bounds"/> with the pieces of <paramref name="compound"/> that reach each.</summary>
    public static IReadOnlyList<BoxEdgeInterface> Of(Compound compound, ColumnRect bounds) =>
        [.. new[] { Side.North, Side.South, Side.West, Side.East }.Select(side => On(compound, bounds, side))];

    /// <summary>One side of <paramref name="bounds"/> with the pieces of <paramref name="compound"/> that reach it.</summary>
    public static BoxEdgeInterface On(Compound compound, ColumnRect bounds, Side side)
    {
        var reaching = compound.Rects.Where(piece => Alignment.Of(bounds, piece.Rect, side) == 0).OrderBy(piece => piece.Rect.Along(side).Min).ToList();
        return new(side, [.. reaching.Select(piece => new EdgeSpan(side, piece.Rect.Along(side)))], [.. reaching.Select(piece => piece.Part)]);
    }
}
