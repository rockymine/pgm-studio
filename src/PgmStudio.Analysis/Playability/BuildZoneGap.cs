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
/// <para><b>Three kinds of patch are not a gap.</b> A patch whose every column holds a block above y=0 is
/// standing ground with no floor, which <see cref="EditZoneRules.DeadGround"/> names. A patch the island encloses
/// as a hole that reads as meant is a bay (<see cref="IsBay"/>). A patch open to the outer void at the end of the
/// zone, where the zone stands a few blocks past the flank of the land or a small patch lies beside it, is the
/// zone's corner (<see cref="IsCorner"/>). A slit closed by ground at both ends is enclosed,
/// so it is never a corner, and it is a gap unless it is as wide as a bay.</para>
///
/// <para>Findings come one per raised patch, largest first, each with its box and its width: across each run,
/// the shorter of the run and the patch's thickness across it, so a one-row patch a run crosses lengthwise is
/// one block wide.</para>
/// </summary>
public static class BuildZoneGap
{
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

    /// <summary>How far, in blocks across the zone, a zone's edge may stand past the flank of the land at the
    /// grid's rim for the patch beside it to be the zone's corner.</summary>
    public const int RimOverhang = 4;

    /// <summary>The most columns an open patch beside the crossing, or against a zone lying on land, may have and
    /// still be the zone's corner.</summary>
    public const int CornerColumns = 9;

    /// <summary>The most patches reported before the rest are summarised.</summary>
    private const int MostReported = 8;

    private static readonly (int X, int Z)[] Axes = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Patches of void between a coast and a build zone that nobody may build across, largest first,
    /// over the zone grid's own y=0 layer. <paramref name="occupied"/> is every column a block stands in at any
    /// height. Empty without a Y=0 layer, where void cannot be told from ground.</summary>
    public static Findings Check(Editability.Result zones, IReadOnlySet<(int X, int Z)> occupied)
    {
        if (!zones.HasY0) return Findings.None;
        var grid = new Grid(zones);

        // The shortest run through each gap column, per axis (0 along x, 1 along z).
        var runs = new Dictionary<(int X, int Z), int[]>();
        for (var iz = 0; iz < zones.Height; iz++)
        for (var ix = 0; ix < zones.Width; ix++)
        {
            if (zones.IsVoid[iz * zones.Width + ix]) continue;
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
        if (runs.Count == 0) return Findings.None;

        var patches = GridComponents.Label(runs.Keys, connectivity: 4)
            .Where(patch => !patch.All(occupied.Contains))
            .Select(patch => new Patch(patch))
            .Where(patch => !IsBay(grid.HoleOf(patch)) && !IsCorner(grid, patch))
            .OrderByDescending(patch => patch.Cells.Count)
            .ToList();

        var findings = new List<Finding>();
        foreach (var patch in patches.Take(MostReported))
        {
            var width = patch.Cells.Max(cell => Width(patch, cell, runs[cell]));
            findings.Add(new Finding(EditZoneRules.BuildZoneGap,
                $"the void between a coast and a build region at x between {patch.MinX} and {patch.MaxX}, "
                + $"z between {patch.MinZ} and {patch.MaxZ} is up to {Wording.Count(width, "block")} wide across "
                + $"{Wording.Count(patch.Cells.Count, "column", "columns")}, less than {Reach} blocks",
                Severity.Complaint, Subjects: [$"{patch.MinX},{patch.MinZ}"]));
        }
        if (patches.Count > MostReported)
            findings.Add(new Finding(EditZoneRules.BuildZoneGap,
                $"the layout has {Wording.Count(patches.Count - MostReported, "further void", "further voids")} "
                + "between a coast and a build region, across "
                + $"{Wording.Count(patches.Skip(MostReported).Sum(patch => patch.Cells.Count), "column", "columns")}, "
                + $"each less than {Reach} blocks wide",
                Severity.Complaint));
        return findings;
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

    /// <summary>Whether an open patch is the zone's corner rather than a strip in the crossing: at the rim with
    /// the zone overhanging the land by at most <see cref="RimOverhang"/>, or at most
    /// <see cref="CornerColumns"/> columns lying beside the crossing or against a zone over ground.</summary>
    private static bool IsCorner(Grid grid, Patch patch)
    {
        if (grid.HoleOf(patch) is not null) return false;
        var face = grid.FaceOf(patch);
        return (face.Overhang is { } overhang && overhang <= RimOverhang)
               || ((face.BesideCrossing || face.OverGround) && patch.Cells.Count <= CornerColumns);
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

    /// <summary>The build-zone face a patch lies against, and the three ways it can be the zone's end. The
    /// overhang is null where the patch is not at the rim.</summary>
    private readonly record struct Face(bool BesideCrossing, int? Overhang, bool OverGround);

    /// <summary>The zone grid, read in world cells, with the void and the zones labelled once.</summary>
    private sealed class Grid(Editability.Result zones)
    {
        private Dictionary<(int X, int Z), int>? holeIds;
        private List<Hole?>? holes;
        private Dictionary<(int X, int Z), int>? zoneIds;
        private List<int[]>? zoneLand;

        public bool Inside((int X, int Z) cell) =>
            cell.X >= zones.MinX && cell.Z >= zones.MinZ && cell.X < zones.MinX + zones.Width && cell.Z < zones.MinZ + zones.Height;

        private int Index((int X, int Z) cell) => (cell.Z - zones.MinZ) * zones.Width + cell.X - zones.MinX;

        public bool Void((int X, int Z) cell) => zones.IsVoid[Index(cell)];

        public bool Bridgeable((int X, int Z) cell) => Inside(cell) && zones.Bridgeable(Index(cell));

        private bool Land((int X, int Z) cell) => Inside(cell) && !Void(cell);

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

        /// <summary>The build zone a zone cell belongs to, and the land it touches per axis direction: how many
        /// of its edge columns on that side have ground beyond them.</summary>
        private (int Id, int[] Land) ZoneOf((int X, int Z) zoneCell)
        {
            if (zoneIds is null || zoneLand is null)
            {
                zoneIds = [];
                zoneLand = [];
                foreach (var zone in GridComponents.Label(Cells().Where(Bridgeable)))
                {
                    var members = zone.ToHashSet();
                    var land = new int[Axes.Length];
                    for (var direction = 0; direction < Axes.Length; direction++)
                    {
                        var (dx, dz) = Axes[direction];
                        land[direction] = zone.Count(cell => !members.Contains((cell.X + dx, cell.Z + dz))
                                                              && Land((cell.X + dx, cell.Z + dz)));
                    }
                    foreach (var cell in zone) zoneIds[cell] = zoneLand.Count;
                    zoneLand.Add(land);
                }
            }
            var id = zoneIds[zoneCell];
            return (id, zoneLand[id]);
        }

        /// <summary>The face a patch lies against — the side of the zone it touches most that most of its
        /// contacts take — and whether it is the zone's end: a face parallel to the axis the zone crosses on, a
        /// face whose end opens along it to the edge of the grid, or a zone lying over ground there.</summary>
        public Face FaceOf(Patch patch)
        {
            var contacts = new List<((int X, int Z) Outward, (int X, int Z) Zone, int ZoneId)>();
            foreach (var cell in patch.Cells)
                foreach (var (dx, dz) in Axes)
                    if (Bridgeable((cell.X + dx, cell.Z + dz)))
                        contacts.Add(((-dx, -dz), (cell.X + dx, cell.Z + dz), ZoneOf((cell.X + dx, cell.Z + dz)).Id));
            var zoneId = contacts.GroupBy(contact => contact.ZoneId)
                .OrderByDescending(group => group.Count()).ThenBy(group => group.Key).First().Key;
            var outward = contacts.Where(contact => contact.ZoneId == zoneId).GroupBy(contact => contact.Outward)
                .OrderByDescending(group => group.Count()).ThenBy(group => Array.IndexOf(Axes, group.Key)).First().Key;
            var touched = contacts.Where(contact => contact.ZoneId == zoneId && contact.Outward == outward)
                .Select(contact => contact.Zone).ToList();

            var overGround = touched.Count(Void) * 2 < touched.Count;

            // The zone crosses on the axis whose weaker side still touches more land.
            var land = ZoneOf(touched[0]).Land;
            var crossesAlongX = Math.Min(land[0], land[1]) > Math.Min(land[2], land[3]);
            var besideCrossing = crossesAlongX ? outward.X == 0 : outward.Z == 0;

            return new Face(besideCrossing, RimOverhangOf(patch, outward, touched), overGround);
        }

        /// <summary>How far the zone's edge stands past the flank of the land at the grid's rim, or null where
        /// the patch is not at the rim. The patch is at the rim when its contact reaches within one block of an
        /// end of the face line and, from that end, a straight line along the face runs through void nobody may
        /// build across to the edge of the grid. The overhang counts the face cells from an end the contact
        /// reaches, inward, up to the first with ground beyond it; the larger of the two ends.</summary>
        private int? RimOverhangOf(Patch patch, (int X, int Z) outward, List<(int X, int Z)> touched)
        {
            var normalX = outward.X != 0;
            (int X, int Z) At(int line, int along) => normalX ? (line, along) : (along, line);
            var lineOf = (Func<(int X, int Z), int>)(cell => normalX ? cell.X : cell.Z);
            var alongOf = (Func<(int X, int Z), int>)(cell => normalX ? cell.Z : cell.X);

            var line = touched.GroupBy(lineOf).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).First().Key;
            var onLine = touched.Where(cell => lineOf(cell) == line).Select(alongOf).ToList();
            int first = onLine.Min(), last = onLine.Max();
            var step = outward.X + outward.Z;
            bool IsFace(int along) => Bridgeable(At(line, along)) && !Bridgeable(At(line + step, along));
            int low = first, high = last;
            while (IsFace(low - 1)) low--;
            while (IsFace(high + 1)) high++;

            var atRim = false;
            int? overhang = null;
            foreach (var sign in new[] { -1, 1 })
            {
                if (sign < 0 ? first - low > 1 : high - last > 1) continue;
                var end = sign < 0 ? low : high;
                var past = 0;
                while (past <= high - low && !Land(At(line + step, end - sign * past))) past++;
                overhang = Math.Max(overhang ?? 0, past);

                var edge = sign < 0 ? (normalX ? patch.MinZ : patch.MinX) : (normalX ? patch.MaxZ : patch.MaxX);
                var direction = normalX ? (X: 0, Z: sign) : (X: sign, Z: 0);
                foreach (var start in patch.Cells.Where(cell => alongOf(cell) == edge))
                {
                    var ray = (X: start.X + direction.X, Z: start.Z + direction.Z);
                    while (Inside(ray) && Void(ray) && !Bridgeable(ray)) ray = (ray.X + direction.X, ray.Z + direction.Z);
                    atRim |= !Inside(ray);
                }
            }
            return atRim ? overhang : null;
        }
    }
}
