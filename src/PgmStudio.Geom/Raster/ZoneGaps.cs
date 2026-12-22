namespace PgmStudio.Geom.Algorithms;

/// <summary>Finds the void a build zone stops short of a coast by.</summary>
public static class ZoneGaps
{
    /// <summary>One gap: its box in blocks, the columns it covers and its widest run across.</summary>
    /// <param name="MinX">Its west block.</param>
    /// <param name="MinZ">Its north block.</param>
    /// <param name="MaxX">Its east block.</param>
    /// <param name="MaxZ">Its south block.</param>
    /// <param name="Columns">How many columns it covers.</param>
    /// <param name="Width">Its widest run across, in blocks.</param>
    public readonly record struct Gap(int MinX, int MinZ, int MaxX, int MaxZ, int Columns, int Width);

    /// <summary>How far out from a coast a zone still counts as meant to reach it, in columns.</summary>
    public const int Reach = 10;

    private const int BayRectangleSide = 5;

    private const double BayRectangleFill = 0.9;

    private const int BaySide = 8;

    private static readonly (int X, int Z)[] Axes = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Every gap between a coast and a build zone over <paramref name="zones"/>, largest first.</summary>
    /// <param name="zones">The void and the zone of each column.</param>
    /// <param name="occupied">Whether a block stands in a column at any height.</param>
    public static IReadOnlyList<Gap> Of(ZoneFront.Grid zones, Func<(int X, int Z), bool> occupied)
    {
        var grid = new Grid(zones);

        var runs = new Dictionary<(int X, int Z), int[]>();
        for (var iz = 0; iz < zones.Height; iz++)
        for (var ix = 0; ix < zones.Width; ix++)
        {
            if (zones.Void[iz * zones.Width + ix]) continue;
            foreach (var (dx, dz) in Axes)
                for (var step = 1; step <= Reach; step++)
                {
                    var (x, z) = (zones.MinX + ix + dx * step, zones.MinZ + iz + dz * step);
                    if (!grid.Inside((x, z)) || !grid.Void((x, z))) break;
                    if (!grid.Bridgeable((x, z))) continue;
                    for (var back = 1; back < step; back++)
                    {
                        var cell = (zones.MinX + ix + dx * back, zones.MinZ + iz + dz * back);
                        if (!runs.TryGetValue(cell, out var shortest)) runs[cell] = shortest = [int.MaxValue, int.MaxValue];
                        var axis = dx != 0 ? 0 : 1;
                        shortest[axis] = Math.Min(shortest[axis], step - 1);
                    }
                    break;
                }
        }
        if (runs.Count == 0) return [];

        return [.. Columns.Of(runs.Keys.Select(cell => (Column)cell)).Components()
            .Where(patch => !patch.All(cell => occupied(cell)))
            .Where(patch => !IsBay(grid.HoleOf(patch)))
            .OrderByDescending(patch => patch.Count)
            .Select(patch => new Gap(patch.Bounds.MinX, patch.Bounds.MinZ, patch.Bounds.LastX, patch.Bounds.LastZ, patch.Count,
                patch.Max(cell => Width(patch, cell, runs[cell]))))];
    }

    private static bool IsBay(Hole? hole)
    {
        if (hole is not { } enclosed) return false;
        var side = Math.Min(enclosed.Wide, enclosed.Deep);
        return (enclosed.Fill >= BayRectangleFill && side >= BayRectangleSide) || side >= BaySide;
    }

    private static int Width(Columns patch, (int X, int Z) cell, int[] shortest)
    {
        var width = int.MaxValue;
        for (var axis = 0; axis < 2; axis++)
        {
            if (shortest[axis] == int.MaxValue) continue;
            var across = axis == 0 ? (X: 0, Z: 1) : (X: 1, Z: 0);
            var thickness = 1;
            for (var step = 1; patch.Contains(cell.X + across.X * step, cell.Z + across.Z * step); step++) thickness++;
            for (var step = 1; patch.Contains(cell.X - across.X * step, cell.Z - across.Z * step); step++) thickness++;
            width = Math.Min(width, Math.Min(shortest[axis], thickness));
        }
        return width;
    }

    private readonly record struct Hole(int Wide, int Deep, double Fill);

    private sealed class Grid(ZoneFront.Grid zones)
    {
        private readonly ColumnRect bounds = ColumnRect.FromSize(zones.MinX, zones.MinZ, zones.Width, zones.Height);
        private IReadOnlyList<Columns>? holes;

        public bool Inside((int X, int Z) cell) => bounds.Contains(cell.X, cell.Z);

        private int Index((int X, int Z) cell) => (cell.Z - zones.MinZ) * zones.Width + cell.X - zones.MinX;

        public bool Void((int X, int Z) cell) => zones.Void[Index(cell)];

        public bool Bridgeable((int X, int Z) cell) => Inside(cell) && zones.Zone[Index(cell)];

        public Hole? HoleOf(Columns patch)
        {
            holes ??= Columns.Where(bounds, cell => Void(cell) && !Bridgeable(cell)).Components();
            var hole = holes.First(part => part.Contains(patch.First()));
            var box = hole.Bounds;
            return box.Around(bounds.Grown(-1)) == bounds.Grown(-1) ? new Hole(box.Width, box.Depth, (double)hole.Count / box.Area) : null;
        }
    }
}
