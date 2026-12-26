using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Brushes;

/// <summary>One cell a channel carves: where it is, and how deep the bed is cut below the line there —
/// deepest on the centerline, one block at the shore.</summary>
public readonly record struct BedCell(int X, int Z, int Depth);

/// <summary>The bed a drawn fluid cuts: a depth for each cell, deepest in the middle and one block at the shore.</summary>
public static class FluidBed
{
    /// <summary>The cells a channel carves.</summary>
    /// <param name="line">The polyline it runs along.</param>
    /// <param name="depth">The deepest cut, on the line.</param>
    public static IEnumerable<BedCell> Cells(StatedOutline line, double depth)
    {
        if (line.Vertices is not { Length: >= 2 } points || line.Radius is not > 0 || depth <= 0) yield break;
        var band = OutlineReader.BandOf(line, points);
        foreach (var (x, z, hit) in band.Hits())
        {
            var at = new Column(x, z).Centre;
            var offset = Math.Clamp(hit.Distance / band.HalfWidthAt(hit, at[0], at[1]), 0, 1);
            yield return new BedCell(x, z, Math.Max(1, (int)Math.Round(1 + (depth - 1) * (1 - offset * offset))));
        }
    }

    /// <summary>The cells a pool fills, one block deep at the shore.</summary>
    /// <param name="area">The outline it lies in.</param>
    /// <param name="shallows">How far in from the shore the bed reaches its full depth.</param>
    /// <param name="depth">The deepest cut.</param>
    public static IEnumerable<BedCell> PoolCells(StatedOutline area, double shallows, double depth)
    {
        if (depth <= 0) yield break;
        var reach = Math.Max(1.0, shallows);
        foreach (var (at, inset) in Inside(area))
            yield return new BedCell(at.X, at.Z, Math.Max(1, (int)Math.Round(1 + (depth - 1) * Math.Clamp(inset / reach, 0, 1))));
    }

    /// <summary>Every column a basin can wet.</summary>
    public static IEnumerable<Column> BasinCells(StatedOutline area) => Inside(area).Select(cell => cell.At);

    /// <summary>The columns inside the shore, each with how far in it lies once roughened.</summary>
    private static IEnumerable<(Column At, double Inset)> Inside(StatedOutline stated)
    {
        if (OutlineReader.ShapeOf(stated) is not { Outline: { Count: >= 3 } ring } area) yield break;
        IReadOnlyList<double[]> rim = [.. ring, ring[0]];
        var moved = OutlineReader.MovedBy(stated.Rough);
        var middle = moved is null ? 0 : MaskArea.Deepest(area);
        var share = moved is null ? 0 : stated.Rough!.Share!.Value;
        var (minX, minZ, maxX, maxZ) = area.Bounds.Grown(middle * share / (1 - share));
        foreach (var at in Shape.Rectangle(minX, minZ, maxX, maxZ).Cells())
        {
            var (x, z) = (at.Centre[0], at.Centre[1]);
            var inset = Polyline.Nearest(rim, x, z).Distance * (area.Contains(x, z) ? 1 : -1);
            if (moved is not null) inset = middle - (middle - inset) * moved(x, z);
            if (inset > 0) yield return (at, inset);
        }
    }
}
