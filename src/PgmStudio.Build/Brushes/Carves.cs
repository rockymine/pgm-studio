using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Geom.Relief;

namespace PgmStudio.Build.Brushes;

/// <summary>The blocks a carve cuts out of the ground.</summary>
public static class Carves
{
    /// <summary>What a carve opens; a column without ground is left alone.</summary>
    /// <param name="spec">The carve.</param>
    /// <param name="areas">The outlines it is cut along.</param>
    /// <param name="ground">The ground, column by column.</param>
    public static IReadOnlyCollection<BlockPlace> Cut(CarveSpec spec, IReadOnlyList<MaskArea> areas, CarveGround ground)
    {
        var air = new HashSet<BlockPlace>();
        foreach (var area in areas)
        {
            switch (spec.Op)
            {
                case CarveOp.Tunnel when area.Kind == ShapeKind.Line:
                    Tunnel.Cut(spec, area, ground, air);
                    break;
                case CarveOp.Chamber when area is { Kind: ShapeKind.Area, IsBoard: false }:
                    Chamber(spec, area, ground, air);
                    break;
                case CarveOp.Shaft when area is { Kind: ShapeKind.Area, IsBoard: false }:
                    Shaft(spec, area, ground, air);
                    break;
            }
        }
        return air;
    }

    /// <summary>The blocks of the ladder up one wall of a shaft, or none for a carve without one.</summary>
    /// <param name="spec">The carve.</param>
    /// <param name="area">The outline of the shaft.</param>
    /// <param name="ground">The ground, column by column.</param>
    /// <param name="wall">The side of the shaft it hangs on.</param>
    public static IEnumerable<BlockPlace> Ladder(CarveSpec spec, MaskArea area, CarveGround ground, Side wall)
    {
        if (spec is not { Op: CarveOp.Shaft, Ladder: true } || area is not { Kind: ShapeKind.Area, IsBoard: false }) return [];
        var inside = Inside(area, ground);
        if (inside.Count == 0) return [];
        var middle = ground.Holding(area.Centre.X, area.Centre.Z);
        var (at, _, top) = inside.Where(cell => wall.AlongX() ? cell.Column.X == middle.X : cell.Column.Z == middle.Z).DefaultIfEmpty(inside[0])
            .MaxBy(cell => wall.Lean((cell.Column.X, cell.Column.Z)));
        var floor = FloorOf(spec, inside);
        return Enumerable.Range(floor, Math.Max(0, top - floor)).Select(y => new BlockPlace(at.X, y, at.Z));
    }

    private static void Chamber(CarveSpec spec, MaskArea area, CarveGround ground, HashSet<BlockPlace> air)
    {
        double height = Math.Max(1, spec.Height ?? CarveDefaults.ChamberHeight), cover = spec.Cover ?? CarveDefaults.Cover;
        var jag = spec.Jag ?? CarveDefaults.ChamberJag;
        var inside = Inside(area, ground);
        if (inside.Count == 0) return;
        var floor = spec.Floor ?? inside.Min(cell => cell.Top) - height - cover;
        foreach (var (column, reach, top) in inside)
        {
            var centre = column.Centre;
            var jagged = reach * (1 + jag * ValueNoise.Fractal(centre[0], centre[1], 5, 2, spec.Seed));
            if (jagged >= 1) continue;
            var roof = floor + height * Disc.HalfChord(1, jagged);
            for (var y = (int)Math.Round(floor); y < roof && y < top - cover; y++) air.Add((column.X, y, column.Z));
        }
    }

    private static void Shaft(CarveSpec spec, MaskArea area, CarveGround ground, HashSet<BlockPlace> air)
    {
        var inside = Inside(area, ground);
        if (inside.Count == 0) return;
        var floor = FloorOf(spec, inside);
        foreach (var (column, _, top) in inside)
            for (var y = floor; y < top; y++) air.Add((column.X, y, column.Z));
    }

    private static int FloorOf(CarveSpec spec, List<(Column Column, double Out, int Top)> inside) =>
        (int)Math.Round(spec.Floor ?? inside.Min(cell => cell.Top) - CarveDefaults.ShaftDepth);

    private static List<(Column Column, double Out, int Top)> Inside(MaskArea area, CarveGround ground)
    {
        var cells = new List<(Column Column, double Out, int Top)>();
        foreach (var (column, e) in area.Cells())
            if (ground.Top(column.X, column.Z) is { } top) cells.Add((column, e, top));
        return cells;
    }
}
