using PgmStudio.Build.Lay;
using PgmStudio.Build;
using PgmStudio.Measures;
using PgmStudio.World;
using System.Globalization;
using PgmStudio.Minecraft;
using PgmStudio.Build.Dressing;
using PgmStudio.Intent;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Stamping;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Build.Builder;

/// <summary>Builds a map's world from its documents, stage by stage.</summary>
public static class WorldBuilder
{
    /// <summary>The world of a layout and an intent, whole or up to one stage.</summary>
    /// <param name="layoutJson">The sketch layout.</param>
    /// <param name="intent">The game settings.</param>
    /// <param name="stopAfter">The stage or carve to end with, or null.</param>
    /// <param name="placesJson">The places its paint rules name, or null.</param>
    public static BuiltWorld Build(string layoutJson, MapIntent intent, string? stopAfter = null,
                                   string? placesJson = null)
    {
        var woolStyle = BuildOptions.OfSketch(layoutJson, placesJson).Shells.Wool;
        layoutJson = RoomShapes.Project(layoutJson, intent, wool => RoomFraming.ShellClearance(wool, woolStyle));
        return BuildOn(BuildGround.OfSketch(layoutJson), intent,
                       BuildOptions.OfSketch(layoutJson, placesJson) with { StopAfter = stopAfter, DoorsOf = WoolDoors.Over(layoutJson, intent) });
    }

    private static Dictionary<string, BoardThing> ThingOf(BuildGround ground) =>
        ground.Things.SelectMany(thing => thing.Layers.Select(layer => (layer, thing)))
                     .GroupBy(entry => entry.layer, StringComparer.Ordinal)
                     .ToDictionary(group => group.Key, group => group.First().thing, StringComparer.Ordinal);

    private static string GroundLayer(IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> surfaceByLayer,
                                      IReadOnlyDictionary<(int X, int Z), int> ground, int x, int z)
    {
        if (ground.TryGetValue((x, z), out var top))
            foreach (var (layer, tops) in surfaceByLayer)
                if (tops.TryGetValue((x, z), out var at) && at == top) return layer;
        return SketchLayer.GroundId;
    }

    /// <summary>The world an intent builds on a laid ground.</summary>
    public static BuiltWorld BuildOn(BuildGround ground, MapIntent intent, BuildOptions options)
    {
        var map = PieceReader.Read(intent, options);
        intent = map.Intent;
        var columns = ground.Columns;
        var thingLayers = ground.ThingLayers;
        var terrain = ground.Terrain;
        var world = terrain.World;
        int Surface(int x, int z) => PositionSnap.SurfaceY((x, z), terrain.Ground, 1);
        var provenance = terrain.Record;
        var wools = intent.Wools ?? [];
        var shells = options.Shells;
        var symmetry = options.Symmetry;

        var maxBuildHeight = Math.Min(BuildCeiling.Of(BuildCeiling.Surface(terrain.Ground.Values)),
                                      VoxelWorld.MaxHeight - 1);
        var standing = new Standing(intent, provenance)
        {
            Fold = map.Fold, BuiltHeight = maxBuildHeight, DoorsOf = options.DoorsOf ?? (wool => wool.Doors), MaterialOf = MaterialOf,
        };
        var site = new BuildSite(map, terrain, standing)
        {
            Enclosures = ground.Enclosures ?? [],
            MarkerFloor = Math.Clamp(maxBuildHeight + BuildCeiling.MarkerOver, 0, VoxelWorld.MaxHeight - GoalMarkerStamper.Size),
        };
        var built = site.Answers;
        built.AddRange(ground.Raised ?? []);

        BuiltWorld Stopped()
        {
            var (x, y, z) = SpawnOnGround();
            return new BuiltWorld(world, x, y, z, standing, provenance, shells,
                                  built.Count > 0 ? built : null, columns, default, terrain.Ground, thingLayers,
                                  ground.Enclosures, site.WoolDoors, terrain.SurfaceByLayer, ground.Moves);
        }

        (int X, int Y, int Z) SpawnOnGround()
        {
            var (x, z) = terrain.Ground.Count > 0
                ? terrain.Ground.Keys.OrderBy(k => (long)k.X * k.X + (long)k.Z * k.Z).ThenBy(k => k.X).ThenBy(k => k.Z).First()
                : (0, 0);
            return (x, Surface(x, z) + 1, z);
        }

        bool StopsAfter(string name) => options.StopAfter == name;

        void Run(Func<Piece, bool> among)
        {
            foreach (var piece in map.Pieces.Where(among)) OperationTable.Of(piece.Id.Kind).Run(site, piece);
        }

        if (StopsAfter(BuildStages.Ground)) return Stopped();
        provenance.Stage = BuildStages.GamePieces;

        foreach (var enclosure in ground.Enclosures ?? [])
        {
            var runs = enclosure.BedrockRuns(columns).ToList();
            if (runs.Count == 0) continue;
            var frame = new Frame(ColumnRect.Around(runs.Select(run => (run.X, run.Z))).Centre);
            var foot = Math.Max(runs.Min(run => run.YFloor), 0);
            Placer.Place(world, provenance, new Stamp([StampPart.Of("rim", runs.Select(run => (run, Local: frame.ToLocal((run.X, run.Z)))).SelectMany(at =>
                    Enumerable.Range(Math.Max(at.run.YFloor, 0), Math.Max(0, Math.Min(at.run.YTop, VoxelWorld.MaxHeight) - Math.Max(at.run.YFloor, 0)))
                        .Select(y => (at.Local.X, y - foot, at.Local.Z))), Blocks.Bedrock)]),
                new Placement(frame, new Height.Absolute(foot)), new PieceId(PieceKinds.Enclosure, enclosure.Id, 0));
        }

        Run(piece => OperationTable.Of(piece.Id.Kind).Stage == BuildStages.GamePieces);

        var themeAt = options.ThemeAt;
        built.AddRange(StageAnswers.OfGamePieces(site));
        if (StopsAfter(BuildStages.GamePieces)) return Stopped();
        provenance.Stage = BuildStages.Paint;
        TerrainPainter.Paint(world, provenance, PaintSurface(terrain.SurfaceByLayer, site.Plinths),
                             themeAt,
                             TeamTerritory.DamageAt(terrain.SurfaceTop.Keys, intent, thingLayers, ground.ThingImages),
                             symmetry.Canonical,
                             terrain.FloorByLayer, thingLayers);
        if (StopsAfter(BuildStages.Paint)) return Stopped();

        provenance.Stage = BuildStages.Caves;
        var carveGround = terrain.Ground;
        var heldCourse = HeldBy(provenance, columns, thingLayers);
        var protectedColumn = ProtectedColumns([.. wools.SelectMany(standing.ProtectionOf), .. intent.Spawns.SelectMany(standing.ProtectionOf)]);
        foreach (var carve in options.Carves)
        {
            CaveCarver.Carve(world, provenance, carve.Piece, carve.Cut,
                             (x, z) => carveGround.TryGetValue((x, z), out var top) ? top : null,
                             (x, y, z) => protectedColumn.Contains((x, z)) || heldCourse(x, y, z),
                             symmetry.Canonical);
            if (StopsAfter(carve.Name)) return Stopped();
        }
        if (StopsAfter(BuildStages.Caves)) return Stopped();

        var toTheFluids = StopsAfter(BuildStages.Fluids);
        provenance.Stage = BuildStages.Populate;
        if (!toTheFluids) Run(piece => piece.Id.Kind == PieceKinds.Spawner);

        var groundTop = terrain.Ground;
        var thingSpans = TerrainBuilder.SpansOf(columns, thingLayers);
        var thingOf = ThingOf(ground);
        var thingOwners = ground.Things.Select(thing => new PieceId(thing.Kind, thing.Id, 0)).ToHashSet();
        var regions = DressingScope.Regions(standing, shells, options.KeepClear);
        var dressed = Decorator.Decorate(world, new DressingContext(
            groundTop,
            toTheFluids ? [.. options.Props.OfType<FluidProp>()] : options.Props,
            DressingScope.KeptClearAt(provenance, groundTop, intent, regions),
            symmetry,
            DressingScope.GoalGroundAt(regions),
            DressingScope.GoalClearanceAt(regions),
            terrain.SurfaceByLayer,
            DressingScope.WaypointsOf(intent),
            (layer, x, z) => Materials.CliffAngle(
                themeAt(layer is { Length: > 0 } named ? named : SketchLayer.GroundId, x, z).Theme.Surface.Material),
            options.StackWater,
            HeldBy(provenance, columns, thingLayers),
            thingOwners, regions), provenance);
        if (toTheFluids) return Stopped();

        var shared = new Dictionary<(string Thing, string Built, string Unit), (int Cells, int X, int Z)>();
        var clearOfGround = HeightDifference.AtLeast(provenance, 1);
        foreach (var layer in thingLayers)
            if (thingOf.TryGetValue(layer, out var thing) && terrain.SurfaceByLayer.TryGetValue(layer, out var thingCells))
                foreach (var (cell, _) in thingCells)
                    if (StampAt(provenance, clearOfGround, thingOwners, cell) is { } stamp && SharesACourse(world, cell, layer, thingSpans, groundTop))
                    {
                        var key = (thing.Id, Built: $"{stamp.Kind} '{stamp.Unit}'", stamp.Unit);
                        shared[key] = shared.TryGetValue(key, out var seen)
                            ? (seen.Cells + 1, seen.X, seen.Z)
                            : (1, cell.X, cell.Z);
                    }

        foreach (var (key, seen) in shared.OrderByDescending(entry => entry.Value.Cells))
            built.Add(new Finding(SketchRules.ThingInBuilt,
                $"thing '{key.Thing}' and {key.Built} share the courses of {seen.Cells} "
                + $"column{(seen.Cells == 1 ? "" : "s")}, first at ({seen.X}, {seen.Z})",
                Severity.Complaint, Subjects: [key.Thing, key.Unit]));

        var snowTop = SnowGround(terrain, groundTop, ground.Enclosures ?? []);
        SnowCover.Lay(world, provenance, snowTop,
                      (x, z) => themeAt(GroundLayer(terrain.SurfaceByLayer, snowTop, x, z), x, z),
                      (x, z) => snowTop.TryGetValue((x, z), out var top) && provenance.BlockAt(x, top, z) is null
                                && provenance.BlockAt(x, top - 1, z) is { Piece: { OfTheGround: true } or { Kind: PieceKinds.Enclosure } });

        Run(piece => piece.Id.Kind == PieceKinds.ScoreBox);

        BiomeScope.Paint(world, options.Biome, symmetry.Canonical);

        Run(piece => piece.Id.Kind == PieceKinds.Observer);
        var (spawnX, spawnY, spawnZ) = standing.Observer is { } observer
            ? ((int)observer.Point.X, (int)observer.Point.Y, (int)observer.Point.Z)
            : SpawnOnGround();
        foreach (var (piece, at) in provenance.OutsideTheWorld)
            built.Add(new Finding(ExportRules.OutsideTheWorld,
                $"{piece.Kind} '{piece.Unit}' reaches y{at.Y} at ({at.X}, {at.Z}), outside the world, and none of it is built",
                Severity.Complaint, Subjects: [piece.Unit]));

        var colourless = StageAnswers.CapturePointsShowColour(world, standing).ToList();
        List<Finding>? complaints = built.Count > 0 || dressed.Declines.Count > 0 || colourless.Count > 0
            ? [.. built, .. dressed.Declines, .. colourless]
            : null;
        return new BuiltWorld(world, spawnX, spawnY, spawnZ, standing, provenance, shells, complaints, columns,
                              dressed, groundTop, thingLayers, ground.Enclosures, site.WoolDoors, terrain.SurfaceByLayer, ground.Moves, regions);
    }

    private static Func<int, int, int, bool> HeldBy(
        WorldProvenance provenance, IReadOnlyList<ColumnSegment> columns, IReadOnlySet<string> thingLayers)
    {
        var held = new Dictionary<(int X, int Z), List<(int Floor, int Top)>>();
        void Hold((int X, int Z) cell, int floor, int top)
        {
            if (!held.TryGetValue(cell, out var spans)) held[cell] = spans = [];
            spans.Add((floor, top));
        }
        foreach (var step in provenance.Steps.Where(DressingScope.Stamps))
            foreach (var cell in step.Columns)
                Hold(cell, step.CoursesAt(cell).Lowest, step.CoursesAt(cell).Highest + 1);
        foreach (var ((_, x, z), spans) in TerrainBuilder.SpansOf(columns, thingLayers))
            foreach (var (floor, top) in spans) Hold((x, z), floor, top);
        return (x, y, z) => held.TryGetValue((x, z), out var spans) && spans.Any(span => y >= span.Floor && y < span.Top);
    }

    private static PieceId? StampAt(WorldProvenance provenance, IReadOnlySet<PieceId> clear, IReadOnlySet<PieceId> things,
                                    (int X, int Z) cell) =>
        provenance.StackAt(cell.X, cell.Z).Select(held => (PieceId?)held.Piece)
            .LastOrDefault(piece => piece is { Built: true } owner && !things.Contains(owner) && !clear.Contains(owner));

    private static bool SharesACourse(
        VoxelWorld world, (int X, int Z) cell, string layer,
        IReadOnlyDictionary<(string Layer, int X, int Z), List<(int Floor, int Top)>> thingSpans,
        IReadOnlyDictionary<(int X, int Z), int> groundTop)
    {
        if (!thingSpans.TryGetValue((layer, cell.X, cell.Z), out var spans) || spans.Count == 0) return false;
        if (!groundTop.TryGetValue(cell, out var ground)) return false;

        var standingTop = ground;
        while (standingTop < VoxelWorld.MaxHeight && world.GetBlock(cell.X, standingTop, cell.Z).Id != 0)
            standingTop++;

        return spans.Any(span => span.Floor <= standingTop && ground < span.Top);
    }

    private static IEnumerable<ColumnRect> BlockRects(IEnumerable<Rectangle> rects)
        => rects.Select(RegionSpan.Blocks).Select(blocks => new ColumnRect(blocks.MinX, blocks.MinZ, blocks.MaxX, blocks.MaxZ));

    private static string? MaterialOf(DestroyableIntent goal) => DestroyableStyles.TryParse(goal.Style, out var style)
        ? DestroyableBlocks.Resolve(style, goal.Materials, goal.Size, goal.Core).Materials : goal.Materials;

    private static HashSet<(int X, int Z)> ProtectedColumns(IEnumerable<Rectangle> grounds)
    {
        var columns = new HashSet<(int X, int Z)>();
        foreach (var (minX, minZ, maxX, maxZ) in BlockRects(grounds))
            for (var x = minX; x < maxX; x++)
                for (var z = minZ; z < maxZ; z++) columns.Add((x, z));
        return columns;
    }

    private static IReadOnlyDictionary<(int X, int Z), int> SnowGround(
        BuiltTerrain terrain, IReadOnlyDictionary<(int X, int Z), int> groundTop, IReadOnlyList<Enclosure> enclosures)
    {
        if (enclosures.Count == 0) return groundTop;
        var snowTop = new Dictionary<(int X, int Z), int>(groundTop);
        foreach (var layer in enclosures.SelectMany(enclosure => enclosure.Layers).Distinct(StringComparer.Ordinal))
            if (terrain.SurfaceByLayer.TryGetValue(layer, out var tops))
                foreach (var (cell, top) in tops)
                    if (terrain.SurfaceTop.TryGetValue(cell, out var highest) && highest == top) snowTop[cell] = top;
        return snowTop;
    }

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> PaintSurface(
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> byLayer,
        Dictionary<(int X, int Z), int> plinths)
    {
        if (plinths.Count == 0) return byLayer;
        var painted = new Dictionary<string, IReadOnlyDictionary<(int X, int Z), int>>(byLayer.Count);
        foreach (var (layer, tops) in byLayer)
        {
            Dictionary<(int X, int Z), int>? raised = null;
            foreach (var (cell, top) in plinths)
                if (tops.TryGetValue(cell, out var held) && held < top)
                    (raised ??= new Dictionary<(int X, int Z), int>(tops))[cell] = top;
            painted[layer] = raised ?? tops;
        }
        return painted;
    }
}
