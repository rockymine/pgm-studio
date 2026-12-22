using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Geom.Relief;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>Lays fluids: channels, pools and basins of water or lava with their beds and beaches.</summary>
public static class FluidOperations
{
    private const string StackWaterId = "terraform-water";

    // Minecraft 1.8: this data bit makes flowing water a falling column.
    private const int FallingWater = 8;

    /// <summary>Cuts the bed of a fluid and of its copies, fills them to their level and lays the beaches.</summary>
    public static void Fluid(DressingSite site, PropCopies<FluidProp> copies)
    {
        var laying = new Laying(site.World);
        var placed = copies.Prop.Shape == FluidShape.Basin ? Basin(site, laying, copies) : Bed(site, laying, copies);
        laying.Lay(site.Log, BuildOperations.Lay);
        site.Place(copies, placed, listed: false);
    }

    /// <summary>Fills the water the modifier stack made, a bed at a time, and pours it over the edges.</summary>
    public static void StackWater(DressingSite site)
    {
        if (site.Context.StackWater is not { Columns.Count: > 0 } water) return;
        var laying = new Laying(site.World);
        var covered = new List<(int X, int Z)>();
        PropCopies<FluidProp> Body(FluidProp fluid) =>
            new(fluid, [new Piece(new PieceId(PieceKinds.Fluid, StackWaterId, 0), new Placement(default, Height.OnGround))]);
        var whole = Body(new FluidProp { Id = StackWaterId, Shape = FluidShape.Basin });
        var claims = site.Claims(whole);
        foreach (var group in water.Columns.GroupBy(column => water.Beds?.ContainsKey(column.Value.Body) == true ? column.Value.Body : null)
                     .OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var body = group.Key is { } named ? Body(whole.Prop with { Bank = water.Beds![named] }) : whole;
            var cells = group.Select(column => column.Key).OrderBy(cell => cell.X).ThenBy(cell => cell.Z).ToList();
            covered.AddRange(Flood(site, laying, body, claims, cells, (x, z) => water.Columns[(x, z)].Surface - 1, Fold.None).Cells[0]);
        }
        PourOffEdges(laying, whole.Id, site.Context, water);
        laying.Lay(site.Log, BuildOperations.Lay);
        site.Place(whole, new PlacedCopies(covered.Count, [covered]), listed: false);
    }

    private static PlacedCopies Bed(DressingSite site, Laying laying, PropCopies<FluidProp> copies)
    {
        var (context, fluid) = (site.Context, copies.Prop);
        var ground = context.GroundFor(fluid);
        var pool = fluid.Shape == FluidShape.Pool;
        if (fluid.Points.Count < (pool ? 3 : 2) || fluid.Radius <= 0 || fluid.Depth <= 0) return PlacedCopies.None;
        var bed = (pool
            ? FluidBed.PoolCells(fluid.Points, fluid.Radius, fluid.Depth, fluid.Edge, fluid.Seed)
            : FluidBed.Cells(fluid.Points, fluid.Radius, fluid.Depth, fluid.Form, fluid.Edge, fluid.Seed, fluid.Ends)).ToList();
        if (bed.Count == 0) return PlacedCopies.None;
        List<double[]> centerline = pool ? [] : Centerline.Of(fluid.Points);
        var stationOf = bed.Select(cell => new Column(cell.X, cell.Z).Centre).Select(at => pool ? 0
            : (int)Math.Round(Polyline.Nearest(centerline, at[0], at[1]).Arc)).ToArray();
        var bothWays = !pool && context.Symmetry.RunsBack(fluid.Points);
        var shore = (pool
            ? FluidBed.PoolShoreCells(fluid.Points, fluid.Shore, fluid.Edge, fluid.ShoreWander, fluid.Seed)
            : FluidBed.ShoreCells(fluid.Points, fluid.Radius, fluid.Form, fluid.Shore, fluid.Edge,
                fluid.ShoreWander, fluid.Seed, fluid.Ends)).ToList();

        var claims = site.Claims(copies);
        var laid = new List<List<(int X, int Z)>>();
        var wet = new List<(int X, int Z, int Line)>();
        var cutWall = (Courses: 0, At: default((int X, int Z)?), Line: 0);
        var heldDry = (Count: 0, At: default((int X, int Z, KeepOut For)?));
        foreach (var (piece, carry) in copies.Pieces.Zip(copies.Carries))
        {
            var covered = new List<(int X, int Z)>();
            laid.Add(covered);
            var cells = new List<(int X, int Z, int SurfaceSolid, int Depth, bool FillOnly, int Station)>(bed.Count);
            var lowest = new double[stationOf.Max() + 1];
            Array.Fill(lowest, double.PositiveInfinity);
            foreach (var (cell, station) in bed.Zip(stationOf))
            {
                var (x, z) = carry.ToMap((cell.X, cell.Z));
                if (!ground.TryGetValue((x, z), out var top) || top < 2) continue;
                var surfaceSolid = top - 1;
                if (DressingPalette.IsStamp(laying.GetBlock(x, surfaceSolid, z).Id)) continue;
                cells.Add((x, z, surfaceSolid, cell.Depth, !context.OpenToFluid(x, z) && context.KeptClearAt(x, z) != KeepOut.Thing, station));
                lowest[station] = Math.Min(lowest[station], surfaceSolid);
            }
            if (cells.Count == 0) continue;

            var lines = Reaches.Floors([.. Reaches.Low(lowest, null).Select((low, station) => ((double)station, low))], below: 0, water: 0, bothWays);
            foreach (var (x, z, surfaceSolid, depth, fillOnly, station) in cells)
            {
                var line = fluid.Level is { } stated ? (int)Math.Floor(stated) : (int)lines[station];
                var bedFloor = Math.Max(0, line - depth);
                var from = fillOnly ? surfaceSolid + 1 : Math.Min(bedFloor, surfaceSolid) + 1;
                var filled = false;
                for (var y = from; y <= Math.Max(surfaceSolid, line); y++)
                {
                    if (y > surfaceSolid && laying.GetBlock(x, y, z).Id != Blocks.Air) continue;
                    laying.Set(piece.Id, x, y, z, y <= line ? fluid.FluidBlock : Blocks.Air);
                    filled |= y <= line;
                }
                if (fillOnly && !filled)
                {
                    heldDry = (heldDry.Count + 1, heldDry.At ?? (x, z, context.KeptClearAt(x, z)!.Value));
                    continue;
                }
                if (!fillOnly && bedFloor >= 1 && bedFloor <= surfaceSolid) Bank(laying, fluid, piece.Id, x, bedFloor, z, context.Symmetry, carry.Turn);
                if (!fillOnly && context.KeptClearAt(x, z) != KeepOut.Thing) claims.Claim(x, z);
                covered.Add((x, z));
                if (line >= 1 && laying.GetBlock(x, line, z).Id == fluid.FluidBlock) wet.Add((x, z, line));
                if (!fillOnly && surfaceSolid - line > cutWall.Courses)
                    cutWall = (surfaceSolid - line, (x, z), line);
            }
        }

        foreach (var ((piece, carry), covered) in copies.Pieces.Zip(copies.Carries).Zip(laid))
            Beach(site, laying, fluid, claims, piece.Id, carry, shore, covered, context.Symmetry);

        DryEdge(laying, ground, wet, fluid, site.Answers);
        SteepBank(cutWall, fluid, site.Answers);
        HeldDry(heldDry, fluid, site.Answers);
        return new PlacedCopies(laid.Sum(cells => cells.Count), laid);
    }

    private static PlacedCopies Basin(DressingSite site, Laying laying, PropCopies<FluidProp> copies)
    {
        var fluid = copies.Prop;
        if (fluid.Points.Count < 3 || fluid.Level is not { } level) return PlacedCopies.None;
        var line = (int)Math.Floor(level);
        return Flood(site, laying, copies, site.Claims(copies), [.. FluidBed.BasinCells(fluid.Points, fluid.Edge, fluid.Seed)],
            (_, _) => line, site.Context.Symmetry);
    }

    private static PlacedCopies Flood(DressingSite site, Laying laying, PropCopies<FluidProp> copies, GroundClaims.LayerClaims claims,
        IReadOnlyList<(int X, int Z)> ring, Func<int, int, int> lineAt, Fold sampled)
    {
        var (context, fluid) = (site.Context, copies.Prop);
        var ground = context.GroundFor(fluid);
        var laid = new List<List<(int X, int Z)>>();
        var flooded = new List<HashSet<(int X, int Z)>>();
        var wet = new List<(int X, int Z, int Line)>();
        foreach (var (piece, carry) in copies.Pieces.Zip(copies.Carries))
        {
            var covered = new List<(int X, int Z)>();
            var drawn = new HashSet<(int X, int Z)>();
            laid.Add(covered);
            flooded.Add(drawn);
            foreach (var cell in ring)
            {
                var (x, z) = carry.ToMap(cell);
                if (!ground.TryGetValue((x, z), out var top) || top < 2) continue;
                var surfaceSolid = top - 1;
                var line = lineAt(cell.X, cell.Z);
                if (surfaceSolid >= line) continue;
                if (DressingPalette.IsStamp(laying.GetBlock(x, surfaceSolid, z).Id)) continue;

                var filled = false;
                for (var y = surfaceSolid + 1; y <= line; y++)
                {
                    if (laying.GetBlock(x, y, z).Id != Blocks.Air) continue;
                    laying.Set(piece.Id, x, y, z, fluid.FluidBlock);
                    filled = true;
                }
                if (!filled) continue;
                if (context.OpenToFluid(x, z))
                {
                    Bank(laying, fluid, piece.Id, x, surfaceSolid, z, sampled, carry.Turn);
                    claims.Claim(x, z);
                }
                covered.Add((x, z));
                drawn.Add(cell);
                if (laying.GetBlock(x, line, z).Id == fluid.FluidBlock) wet.Add((x, z, line));
            }
        }

        foreach (var (at, (piece, carry)) in copies.Pieces.Zip(copies.Carries).Index())
            Beach(site, laying, fluid, claims, piece.Id, carry,
                FluidBed.BasinShoreCells(flooded[at], fluid.Shore, fluid.ShoreWander, fluid.Seed).Select(cell => (cell.X, cell.Z)),
                laid[at], sampled, dryOnly: true);

        DryEdge(laying, ground, wet, fluid, site.Answers);
        return new PlacedCopies(laid.Sum(cells => cells.Count), laid);
    }

    private static void Beach(DressingSite site, Laying laying, FluidProp fluid, GroundClaims.LayerClaims claims, PieceId piece, Frame carry,
        IEnumerable<(int X, int Z)> shore, List<(int X, int Z)> covered, Fold sampled, bool dryOnly = false)
    {
        var ground = site.Context.GroundFor(fluid);
        foreach (var cell in shore)
        {
            var (x, z) = carry.ToMap(cell);
            if (claims.Holds(x, z) || !site.Context.OpenToFluid(x, z)) continue;
            if (!ground.TryGetValue((x, z), out var top) || top < 1) continue;
            if (DressingPalette.IsStamp(laying.GetBlock(x, top - 1, z).Id)) continue;
            if (dryOnly && laying.GetBlock(x, top, z).Id == fluid.FluidBlock) continue;
            Bank(laying, fluid, piece, x, top - 1, z, sampled, carry.Turn);
            claims.Claim(x, z);
            covered.Add((x, z));
        }
    }

    private static void Bank(Laying laying, FluidProp fluid, PieceId piece, int x, int y, int z, Fold sampled, Turn turn)
    {
        var (id, data) = fluid.Bank.Resolve(new BucketContext(x, y, z, TerrainBucket.Surface, 0) { Sample = sampled.Canonical(x, z), Turn = turn });
        laying.Set(piece, x, y, z, id, data);
    }

    private static void PourOffEdges(Laying laying, PieceId piece, DressingContext context, StackedWater water)
    {
        foreach (var (cell, wet) in water.Columns)
        {
            var lip = wet.Surface - 1;
            if (laying.GetBlock(cell.X, lip, cell.Z).Id != Blocks.StationaryWater) continue;
            foreach (var (x, z) in ((Column)cell).Beside())
            {
                if (context.SurfaceTop.ContainsKey((x, z))) continue;
                for (var y = lip; y >= water.FallFloor && laying.GetBlock(x, y, z).Id == Blocks.Air; y--)
                    laying.Set(piece, x, y, z, Blocks.Water, FallingWater);
            }
        }
    }

    private static void HeldDry((int Count, (int X, int Z, KeepOut For)? At) held, FluidProp fluid, List<Finding> answers)
    {
        if (held.At is not { } at) return;
        answers.Add(new Finding(DressingRules.HeldDry,
            $"fluid '{fluid.Id}' is dry across {Wording.Count(held.Count, "column", "columns")} of its bed, "
            + $"first at ({at.X}, {at.Z}), {PropAnswers.KeptFor(at.For)}",
            Severity.Complaint, Subjects: [fluid.Id]));
    }

    private static void SteepBank((int Courses, (int X, int Z)? At, int Line) cut, FluidProp fluid, List<Finding> answers)
    {
        var stated = Math.Max(1, (int)Math.Round(fluid.Depth));
        if (cut.At is not { } at || cut.Courses <= stated) return;
        answers.Add(new Finding(DressingRules.SteepBank,
            $"fluid '{fluid.Id}' cuts the ground away {Wording.Count(cut.Courses, "block", "blocks")} high above its "
            + $"level, from y{cut.Line + 1} to y{cut.Line + cut.Courses} at ({at.X}, {at.Z}), "
            + $"more than its depth of {Wording.Count(stated, "block", "blocks")}",
            Severity.Complaint, Subjects: [fluid.Id]));
    }

    private static void DryEdge(Laying laying, IReadOnlyDictionary<(int X, int Z), int> ground,
        List<(int X, int Z, int Line)> wet, FluidProp fluid, List<Finding> answers)
    {
        var lineAt = wet.GroupBy(cell => (cell.X, cell.Z)).ToDictionary(cells => cells.Key, cells => cells.Min(cell => cell.Line));
        var open = new HashSet<(int X, int Z)>();
        (int X, int Y, int Z)? first = null;
        foreach (var (wetX, wetZ, line) in wet)
            foreach (var (x, z) in new Column(wetX, wetZ).Beside())
            {
                if (!ground.ContainsKey((x, z))) continue;
                if (lineAt.TryGetValue((x, z), out var below) && below < line) continue;
                if (laying.GetBlock(x, line, z).Id != Blocks.Air || !open.Add((x, z))) continue;
                first ??= (x, line, z);
            }
        if (first is not { } at) return;
        answers.Add(new Finding(DressingRules.DryEdge,
            $"fluid '{fluid.Id}' stands against {Wording.Count(open.Count, "open column", "open columns")} of ground, "
            + $"first at ({at.X}, {at.Y}, {at.Z})",
            Severity.Complaint, Subjects: [fluid.Id]));
    }
}
