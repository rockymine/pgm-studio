using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

/// <summary>
/// Void between a coast and a build zone that nobody may build across (<see cref="EditZoneRules.BuildZoneGap"/>).
///
/// <para>Read along the four axes from every column with a block at y=0, up to <see cref="Reach"/> columns
/// out: a run of void nobody may build across that ends on a void column a player may build across passes
/// through gap columns. A run that meets ground again, or reaches no build zone within the reach, is open void
/// between islands, which is the board's shape rather than this fault. The gap columns are grouped into
/// 4-connected patches.</para>
///
/// <para><b>Two kinds of patch are not a gap.</b> A patch whose every column holds a block above y=0 is
/// standing ground with no floor, which <see cref="EditZoneRules.DeadGround"/> names. A patch the island encloses
/// as a hole that reads as meant is a bay (<see cref="IsBay"/>). Every other patch is a gap, the one open to the
/// outer void at the end of the zone too, since a player walking off the zone's corner falls through it.</para>
///
/// <para>Findings come one per raised patch, largest first, each with its box and its width: across each run,
/// the shorter of the run and the patch's thickness across it, so a one-row patch a run crosses lengthwise is
/// one block wide.</para>
/// </summary>
public static class BuildZoneGap
{
    /// <summary>One gap: its box in blocks, how many columns it covers and its widest run across.</summary>
    /// <param name="MinX">Its west block.</param>
    /// <param name="MinZ">Its north block.</param>
    /// <param name="MaxX">Its east block.</param>
    /// <param name="MaxZ">Its south block.</param>
    /// <param name="Columns">How many columns it covers.</param>
    /// <param name="Width">Its widest run across, in blocks.</param>
    public readonly record struct Gap(int MinX, int MinZ, int MaxX, int MaxZ, int Columns, int Width);

    /// <summary>How far out from a coast a build zone still counts as the one that coast was meant to reach,
    /// in columns. Past it the void is a crossing the board asks for, not a strip the zone stops short of.</summary>
    public const int Reach = 10;

    /// <summary>The short side, in blocks, from which an enclosed hole that fills its box as a rectangle reads
    /// as meant.</summary>
    public const int BayRectangleSide = 5;

    /// <summary>The share of its bounding box an enclosed hole fills to count as a rectangle.</summary>
    public const double BayRectangleFill = 0.9;

    /// <summary>The short side, in blocks, from which any enclosed hole reads as meant.</summary>
    public const int BaySide = 8;

    /// <summary>The most patches reported before the rest are summarised.</summary>
    private const int MostReported = 8;

    private static readonly (int X, int Z)[] Axes = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Patches of void between a coast and a build zone that nobody may build across, largest first,
    /// over the zone grid's own y=0 layer. <paramref name="occupied"/> is every column a block stands in at any
    /// height. Empty without a Y=0 layer, where void cannot be told from ground.</summary>
    public static Findings Check(Editability.Result zones, IReadOnlySet<(int X, int Z)> occupied)
    {
        if (!zones.HasY0) return Findings.None;
        var patches = Patches(BuildZoneFit.GridOf(zones), occupied.Contains);
        var findings = new List<Finding>();
        foreach (var patch in patches.Take(MostReported))
            findings.Add(new Finding(EditZoneRules.BuildZoneGap,
                $"the void between a coast and a build region at x between {patch.MinX} and {patch.MaxX}, "
                + $"z between {patch.MinZ} and {patch.MaxZ} is up to {Wording.Count(patch.Width, "block")} wide across "
                + $"{Wording.Count(patch.Columns, "column", "columns")}, less than {Reach} blocks",
                Severity.Complaint, Subjects: [$"{patch.MinX},{patch.MinZ}"]));
        if (patches.Count > MostReported)
            findings.Add(new Finding(EditZoneRules.BuildZoneGap,
                $"the layout has {Wording.Count(patches.Count - MostReported, "further void", "further voids")} "
                + "between a coast and a build region, across "
                + $"{Wording.Count(patches.Skip(MostReported).Sum(patch => patch.Columns), "column", "columns")}, "
                + $"each less than {Reach} blocks wide",
                Severity.Complaint));
        return findings;
    }

    /// <summary>Every gap between a coast and a build zone over <paramref name="zones"/>, largest first.</summary>
    /// <param name="zones">The void and the zone of each column.</param>
    /// <param name="occupied">Whether a block stands in a column at any height.</param>
    public static IReadOnlyList<Gap> Patches(ZoneFront.Grid zones, Func<(int X, int Z), bool> occupied)
    {
        var grid = new Grid(zones);

        // The shortest run through each gap column, per axis (0 along x, 1 along z).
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

        return [.. GridComponents.Label(runs.Keys, connectivity: 4)
            .Where(patch => !patch.All(cell => occupied(cell)))
            .Select(patch => new Patch(patch))
            .Where(patch => !IsBay(grid.HoleOf(patch)))
            .OrderByDescending(patch => patch.Cells.Count)
            .Select(patch => new Gap(patch.MinX, patch.MinZ, patch.MaxX, patch.MaxZ, patch.Cells.Count,
                patch.Cells.Max(cell => Width(patch, cell, runs[cell]))))];
    }

    /// <summary>Whether an enclosed hole reads as meant: a near-perfect rectangle at least
    /// <see cref="BayRectangleSide"/> on its short side, or any hole at least <see cref="BaySide"/> on it. An open
    /// patch is no hole and never a bay.</summary>
    private static bool IsBay(Hole? hole)
    {
        if (hole is not { } enclosed) return false;
        var side = Math.Min(enclosed.Wide, enclosed.Deep);
        return (enclosed.Fill >= BayRectangleFill && side >= BayRectangleSide) || side >= BaySide;
    }

    /// <summary>The width a column measures: across each axis a run crosses it on, the shorter of the run and
    /// the patch's thickness across that axis at the column; the narrowest of the axes.</summary>
    private static int Width(Patch patch, (int X, int Z) cell, int[] shortest)
    {
        var width = int.MaxValue;
        for (var axis = 0; axis < 2; axis++)
        {
            if (shortest[axis] == int.MaxValue) continue;
            var across = axis == 0 ? (X: 0, Z: 1) : (X: 1, Z: 0);
            var thickness = 1;
            for (var step = 1; patch.Set.Contains((cell.X + across.X * step, cell.Z + across.Z * step)); step++) thickness++;
            for (var step = 1; patch.Set.Contains((cell.X - across.X * step, cell.Z - across.Z * step)); step++) thickness++;
            width = Math.Min(width, Math.Min(shortest[axis], thickness));
        }
        return width;
    }

    /// <summary>A patch of gap columns with its box.</summary>
    private sealed class Patch(List<(int X, int Z)> cells)
    {
        public List<(int X, int Z)> Cells { get; } = cells;
        public HashSet<(int X, int Z)> Set { get; } = [.. cells];
        public int MinX { get; } = cells.Min(c => c.X);
        public int MaxX { get; } = cells.Max(c => c.X);
        public int MinZ { get; } = cells.Min(c => c.Z);
        public int MaxZ { get; } = cells.Max(c => c.Z);
    }

    /// <summary>An enclosed hole: the void nobody may build across that a patch belongs to, closed by ground and
    /// build zone on every side, as its bounding box and the share of it the hole fills.</summary>
    private readonly record struct Hole(int Wide, int Deep, double Fill);

    private sealed class Grid(ZoneFront.Grid zones)
    {
        private Dictionary<(int X, int Z), int>? holeIds;
        private List<Hole?>? holes;

        public bool Inside((int X, int Z) cell) =>
            cell.X >= zones.MinX && cell.Z >= zones.MinZ && cell.X < zones.MinX + zones.Width && cell.Z < zones.MinZ + zones.Height;

        private int Index((int X, int Z) cell) => (cell.Z - zones.MinZ) * zones.Width + cell.X - zones.MinX;

        public bool Void((int X, int Z) cell) => zones.Void[Index(cell)];

        public bool Bridgeable((int X, int Z) cell) => Inside(cell) && zones.Zone[Index(cell)];

        private IEnumerable<(int X, int Z)> Cells() =>
            Enumerable.Range(0, zones.Height).SelectMany(iz => Enumerable.Range(0, zones.Width)
                .Select(ix => (zones.MinX + ix, zones.MinZ + iz)));

        /// <summary>The enclosed hole a patch belongs to, or null where its void reaches the edge of the grid.
        /// </summary>
        public Hole? HoleOf(Patch patch)
        {
            if (holeIds is null || holes is null)
            {
                holeIds = [];
                holes = [];
                foreach (var hole in GridComponents.Label(Cells().Where(cell => Void(cell) && !Bridgeable(cell))))
                {
                    var open = hole.Any(cell => Axes.Any(axis => !Inside((cell.X + axis.X, cell.Z + axis.Z))));
                    var wide = hole.Max(c => c.X) - hole.Min(c => c.X) + 1;
                    var deep = hole.Max(c => c.Z) - hole.Min(c => c.Z) + 1;
                    foreach (var cell in hole) holeIds[cell] = holes.Count;
                    holes.Add(open ? null : new Hole(wide, deep, (double)hole.Count / (wide * deep)));
                }
            }
            return holes[holeIds[patch.Cells[0]]];
        }
    }
}
