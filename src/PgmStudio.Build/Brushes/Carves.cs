using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Geom.Relief;

namespace PgmStudio.Build.Brushes;

/// <summary>The blocks a carve cuts out of the ground.</summary>
public static class Carves
{
    private const int LadderFacingNorth = 2;

    /// <summary>What a carve cuts, image by image alike; a column without ground is left alone.</summary>
    /// <param name="spec">The carve.</param>
    /// <param name="groundTop">The first course of air over a column's ground.</param>
    public static CarveCut Cut(CarveSpec spec, Func<int, int, int?> groundTop)
    {
        var air = new HashSet<(int X, int Y, int Z)>();
        var ladders = new List<(int X, int Y, int Z, int Data)>();
        foreach (var area in spec.Areas)
        {
            switch (spec.Op)
            {
                case CarveOp.Tunnel when area.Kind == ShapeKind.Line:
                    Tunnel.Cut(spec, area, groundTop, air);
                    break;
                case CarveOp.Chamber when area is { Kind: ShapeKind.Area, IsBoard: false }:
                    Chamber(spec, area, groundTop, air);
                    break;
                case CarveOp.Shaft when area is { Kind: ShapeKind.Area, IsBoard: false }:
                    Shaft(spec, area, groundTop, air, ladders);
                    break;
            }
        }
        return new CarveCut([.. air.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ThenBy(cell => cell.Z)], ladders);
    }

    private static void Chamber(CarveSpec spec, MaskArea area, Func<int, int, int?> groundTop, HashSet<(int X, int Y, int Z)> air)
    {
        double height = Math.Max(1, spec.Height ?? CarveDefaults.ChamberHeight), cover = spec.Cover ?? CarveDefaults.Cover;
        var jag = spec.Jag ?? CarveDefaults.ChamberJag;
        var inside = Inside(area, groundTop);
        if (inside.Count == 0) return;
        var floor = spec.Floor ?? inside.Min(cell => cell.Top) - height - cover;
        foreach (var (column, reach, top) in inside)
        {
            var centre = column.Centre;
            var (drawnX, drawnZ, _) = area.ToDrawn(centre[0], centre[1]);
            var jagged = reach * (1 + jag * ValueNoise.Fractal(drawnX, drawnZ, 5, 2, spec.Seed));
            if (jagged >= 1) continue;
            var roof = floor + height * Disc.HalfChord(1, jagged);
            for (var y = (int)Math.Round(floor); y < roof && y < top - cover; y++) air.Add((column.X, y, column.Z));
        }
    }

    private static void Shaft(CarveSpec spec, MaskArea area, Func<int, int, int?> groundTop,
                              HashSet<(int X, int Y, int Z)> air, List<(int X, int Y, int Z, int Data)> ladders)
    {
        var inside = Inside(area, groundTop);
        if (inside.Count == 0) return;
        var floor = (int)Math.Round(spec.Floor ?? inside.Min(cell => cell.Top) - CarveDefaults.ShaftDepth);
        foreach (var (column, _, top) in inside)
            for (var y = floor; y < top; y++) air.Add((column.X, y, column.Z));
        if (!spec.Ladder) return;
        var middle = Column.AxisHolding(area.Centre.X);
        var (wall, _, wallTop) = inside.Where(cell => cell.Column.X == middle).DefaultIfEmpty(inside[0]).OrderByDescending(cell => cell.Column.Z).First();
        for (var y = floor; y < wallTop; y++) ladders.Add((wall.X, y, wall.Z, LadderFacingNorth));
    }

    private static List<(Column Column, double Out, int Top)> Inside(MaskArea area, Func<int, int, int?> groundTop)
    {
        var cells = new List<(Column Column, double Out, int Top)>();
        foreach (var (column, e) in area.Cells())
            if (groundTop(column.X, column.Z) is { } top) cells.Add((column, e, top));
        return cells;
    }
}
