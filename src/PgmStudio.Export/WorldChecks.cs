using PgmStudio.Analysis.Playability;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Stamping;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>Checks of a built world (<see cref="CheckStation.World"/>): what the world the export writes holds,
/// asked of the world and its resolved intent rather than of the documents it was built from.</summary>
public static class WorldChecks
{
    /// <summary><b><c>OB17</c>, <c>OB24</c>, <c>OB30</c>, <c>OB31</c> — every objective stands on the ground the build laid</b>,
    /// as <see cref="MapExportComposer.CheckGoalPlacement"/> answers it. First, because nothing after it means
    /// anything about a goal over the void.</summary>
    [Check(CheckStation.World, Gate = "objective placement", Order = 0)]
    public static IEnumerable<Finding> ObjectivesStandOnGround(BuiltWorld built) =>
        built.Columns is { } columns ? MapExportComposer.CheckGoalPlacement(columns, built.ResolvedIntent, built.Shells) : Findings.None;

    /// <summary><b><c>OB37</c>, <c>OB38</c> — every monument and core floats over the world as built</b>, as
    /// <see cref="MapExportComposer.CheckGoalsFloat"/> answers it.</summary>
    [Check(CheckStation.World, Gate = "objectives do not float", Order = 1)]
    public static IEnumerable<Finding> ObjectivesFloat(BuiltWorld built) =>
        MapExportComposer.CheckGoalsFloat(built.World, built.ResolvedIntent);

    /// <summary><b><c>ST6</c> — every monument has its plate</b>: the bedrock square the stamper lays under each
    /// destroyable (<see cref="StructureStamper.Platform"/>), read back off the world as built, so a carve cutting it
    /// or ground too shallow to bury it under is heard. A core takes no plate and is not asked.</summary>
    [Check(CheckStation.World, Gate = "a monument has its platform", Order = 2)]
    public static IEnumerable<Finding> MonumentsHavePlatforms(BuiltWorld built)
    {
        foreach (var goal in built.ResolvedIntent.Destroyables ?? [])
        {
            if (goal.Box is not { } box) continue;
            var (anchorX, anchorZ) = ObjectiveFootprint.AnchorCell(goal.Anchor.X, goal.Anchor.Z);
            var plate = StructureStamper.Platform(anchorX, anchorZ, box.MinY - goal.Float);
            var bare = new List<(int X, int Z)>();
            for (var x = plate.MinX; x <= plate.MaxX; x++)
            for (var z = plate.MinZ; z <= plate.MaxZ; z++)
                if (plate.MinY < 0 || built.World.GetBlock(x, plate.MinY, z).Id != Blocks.Bedrock) bare.Add((x, z));
            if (bare.Count == 0) continue;

            var name = goal.GoalName;
            yield return new Finding(LayoutRules.MonumentPlatform,
                $"monument '{name}' has {bare.Count} of the {plate.Width * plate.Depth} blocks of its plate at y "
                + $"{plate.MinY} without bedrock, first at ({bare[0].X}, {plate.MinY}, {bare[0].Z})",
                Severity.Complaint, Field: "destroyables", Subjects: [name],
                Measured: new Measurement(bare.Count, High: 0));
        }
    }

    /// <summary><b><c>DR-TOUCH</c> — no two standing trees share a block or touch by a face</b>, asked of every
    /// tree the dressing pass landed.</summary>
    [Check(CheckStation.World, Gate = "trees stand apart", Order = 3)]
    public static IEnumerable<Finding> TreesStandApart(BuiltWorld built) =>
        TreeClaims.Meetings(built.Dressing.TreeOutlines).Select(meeting => new Finding(DressingRules.TreesTouch,
            $"tree '{meeting.First.Owner.Unit}' at ({meeting.First.Anchor.X}, {meeting.First.Anchor.Z}) and tree "
            + $"'{meeting.Second.Owner.Unit}' at ({meeting.Second.Anchor.X}, {meeting.Second.Anchor.Z}) meet at "
            + $"({meeting.At.X}, {meeting.At.Y}, {meeting.At.Z}), a shared block or one beside the other by a face",
            Severity.Complaint, Field: "dressing.props",
            Subjects: [.. new[] { meeting.First.Owner.Unit, meeting.Second.Owner.Unit }.Distinct()]));

    /// <summary><b><c>DR-CUT</c> — a building or a boulder stands whole</b>: every block its stamp sets is in the
    /// finished world as stated, at every image, whatever came after it. One finding per image that lacks a block,
    /// with how many and the first.</summary>
    [Check(CheckStation.World, Gate = "a building or a boulder stands whole", Order = 9)]
    public static IEnumerable<Finding> PropsStandWhole(BuiltWorld built)
    {
        foreach (var stamp in built.Dressing.WholeStamps)
        {
            var missing = stamp.Missing(built.World).ToList();
            if (missing.Count == 0) continue;
            var kind = stamp.Owner.Kind == PropKinds.House ? "building" : stamp.Owner.Kind;
            yield return new Finding(DressingRules.PropCut,
                $"{kind} '{stamp.Owner.Unit}' has {Wording.Count(missing.Count, "block", "blocks")} of its "
                + $"{stamp.Blocks.Count} missing against its stamp, first at ({missing[0].X}, {missing[0].Y}, {missing[0].Z})",
                Severity.Complaint, Field: "dressing.props", Subjects: [stamp.Owner.Unit]);
        }
    }

    /// <summary><b><c>DR-INSIDE</c> — no stroke's material lies inside a building</b>: every course the build
    /// record's routes still pave, under a house the record says owns the column and inside the outer ring of that
    /// house's footprint. The outer ring is the edge, where a stroke may meet the house.</summary>
    [Check(CheckStation.World, Gate = "a stroke stays out of a building", Order = 4)]
    public static IEnumerable<Finding> StrokesStayOutOfBuildings(BuiltWorld built)
    {
        var provenance = built.Provenance;
        foreach (var route in provenance.Routes)
            foreach (var (x, _, z) in route.Paved)
            {
                if (provenance.PassAt(x, z) != ProvenancePass.Structure
                    || provenance.OwnerAt(x, z) is not { Kind: PropKinds.House } house) continue;
                if (Cells.N4((x, z)).Any(side => provenance.OwnerAt(side.Item1, side.Item2) != house)) continue;
                yield return new Finding(DressingRules.StrokeInBuilding,
                    $"stroke '{route.Owner.Unit}' lays its material at ({x}, {z}) inside building '{house.Unit}'",
                    Severity.Complaint, Field: "dressing.props", Subjects: [route.Owner.Unit, house.Unit]);
            }
    }

    /// <summary><b><c>PT6</c> — snow lies on the ground</b>: no snow rests on a block of a standing tree, and no column
    /// of snow over the board's ground is more than <see cref="TerrainThemeRules.SnowColumnMost"/> blocks high.</summary>
    [Check(CheckStation.World, Gate = "snow lies on the ground", Order = 5)]
    public static IEnumerable<Finding> SnowLiesOnGround(BuiltWorld built)
    {
        var world = built.World;
        foreach (var tree in built.Dressing.TreeOutlines)
        {
            var own = tree.Blocks.ToHashSet();
            foreach (var (x, y, z) in tree.Blocks)
                if (!own.Contains((x, y + 1, z)) && IsSnow(world.GetBlock(x, y + 1, z).Id))
                {
                    yield return new Finding(TerrainThemeRules.SnowOffGround,
                        $"snow at ({x}, {y + 1}, {z}) rests on tree '{tree.Owner.Unit}'",
                        Severity.Complaint, Field: "dressing.props", Subjects: [tree.Owner.Unit]);
                    break;
                }
        }

        var columns = 0;
        (int X, int Y, int Z, int Run) first = default;
        foreach (var (x, z) in built.Surface.Keys.OrderBy(cell => cell.X).ThenBy(cell => cell.Z))
        {
            var run = 0;
            var tallest = (Low: 0, Run: 0);
            for (var y = 0; y < VoxelWorld.MaxHeight; y++)
            {
                run = IsSnow(world.GetBlock(x, y, z).Id) ? run + 1 : 0;
                if (run > tallest.Run) tallest = (y - run + 1, run);
            }
            if (tallest.Run <= TerrainThemeRules.SnowColumnMost) continue;
            if (columns++ == 0) first = (x, tallest.Low, z, tallest.Run);
        }
        if (columns > 0)
            yield return new Finding(TerrainThemeRules.SnowOffGround,
                $"snow stands more than {TerrainThemeRules.SnowColumnMost} blocks high on {columns} "
                + $"column{(columns == 1 ? "" : "s")}, first at ({first.X}, {first.Y}, {first.Z}) where it is {first.Run} blocks high",
                Severity.Complaint);
    }

    private static bool IsSnow(int blockId) => blockId is Blocks.SnowLayer or Blocks.SnowBlock;
    /// <summary>Whether PGM reads the column at (<paramref name="x"/>, <paramref name="z"/>) as void: nothing
    /// stands at y 0. Block 36 there counts as standing, since PGM remembers it after taking it out on
    /// load.</summary>
    public static bool OverTheVoid(VoxelWorld world, int x, int z) => world.GetBlock(x, 0, z).Id == Blocks.Air;

    /// <summary><b><c>EZ6</c> — bedrock lies under ground, never under void</b>: every column of the world whose
    /// blocks are bedrock from y 0 up and air over them, one finding per patch of such columns. A column an
    /// approach wall stands in is the wall's own bedrock and is not asked.</summary>
    [Check(CheckStation.World, Gate = "bedrock lies under ground", Order = 6)]
    public static IEnumerable<Finding> BedrockLiesUnderGround(BuiltWorld built)
    {
        var world = built.World;
        var walls = (built.ResolvedIntent.Structures?.Walls ?? []).SelectMany(wall => wall.Cells()).ToHashSet();
        var bare = new List<(int X, int Z)>();
        foreach (var (chunkX, chunkZ) in world.ChunkCoords)
            for (var x = chunkX * 16; x < chunkX * 16 + 16; x++)
                for (var z = chunkZ * 16; z < chunkZ * 16 + 16; z++)
                    if (world.GetBlock(x, 0, z).Id == Blocks.Bedrock && OnlyBedrock(world, x, z) && !walls.Contains((x, z)))
                        bare.Add((x, z));
        foreach (var patch in GridComponents.Label(bare))
        {
            var box = Cells.BoundingBox(patch);
            yield return new Finding(EditZoneRules.BedrockUnderVoid,
                $"{patch.Count} columns from ({box.X}, {box.Z}) to ({box.MaxX - 1}, {box.MaxZ - 1}) hold bedrock at y 0 "
                + $"and nothing over it, first at ({patch[0].X}, 0, {patch[0].Z})",
                Severity.Complaint);
        }

        static bool OnlyBedrock(VoxelWorld world, int x, int z)
        {
            for (var y = 1; y < VoxelWorld.MaxHeight; y++)
                if (world.GetBlock(x, y, z).Id is not (Blocks.Air or Blocks.Bedrock)) return false;
            return true;
        }
    }

    /// <summary><b><c>EZ7</c> — ground over the void is marked at y 0</b>: every column of ground the build laid
    /// that PGM reads as void, one finding per layer, named by the lowest run of ground in the column. A column
    /// under the roof of an enclosure is not asked: its void is the section's own.</summary>
    [Check(CheckStation.World, Gate = "ground over the void is marked", Order = 7)]
    public static IEnumerable<Finding> GroundOverTheVoidIsMarked(BuiltWorld built)
    {
        var made = built.MadeLayers ?? new HashSet<string>();
        var enclosed = (built.Enclosures ?? []).SelectMany(enclosure => enclosure.Roofed).ToHashSet();
        var floating = (built.Columns ?? [])
            .Where(run => !made.Contains(run.Layer) && !enclosed.Contains(run.Cell))
            .GroupBy(run => run.Cell)
            .Where(cell => OverTheVoid(built.World, cell.Key.X, cell.Key.Z))
            .Select(cell => (cell.Key, cell.MinBy(run => run.YFloor)))
            .GroupBy(entry => entry.Item2.Layer, StringComparer.Ordinal)
            .OrderBy(layer => layer.Key, StringComparer.Ordinal);
        foreach (var layer in floating)
        {
            var first = layer.OrderBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z).First();
            yield return new Finding(EditZoneRules.UnmarkedIsland,
                $"layer '{layer.Key}' has {layer.Count()} columns of ground with nothing at y 0 under them, first at "
                + $"({first.Key.X}, 0, {first.Key.Z}) under ground from y {first.Item2.YFloor}",
                Severity.Complaint, Subjects: [layer.Key]);
        }
    }

    /// <summary><b><c>ST12</c> — an approach wall stands on an open-air approach</b>: no column of a wall holds
    /// a run of ground or of a made thing lying over air over another run, the roof of an encased lane or a
    /// deck over the approach.</summary>
    [Check(CheckStation.World, Gate = "an approach wall stands in the open", Order = 8)]
    public static IEnumerable<Finding> ApproachWallsStandInTheOpen(BuiltWorld built)
    {
        if (built.Columns is not { Count: > 0 } columns) yield break;
        var runs = columns.ToLookup(run => run.Cell);
        foreach (var wall in built.ResolvedIntent.Structures?.Walls ?? [])
        {
            var cells = wall.Cells().ToList();
            var roofed = cells.Select(cell => (Cell: cell, Roof: Roof(runs[cell])))
                .Where(entry => entry.Roof is not null).ToList();
            if (roofed.Count == 0) continue;
            var (at, roof) = (roofed[0].Cell, roofed[0].Roof!.Value);
            yield return new Finding(LayoutRules.WallUnderRoof,
                $"approach wall '{wall.Stamp.Unit}' from ({wall.Start.X}, {wall.Start.Z}) to ({wall.End.X}, {wall.End.Z}) "
                + $"has layer '{roof.Layer}' over it at {roofed.Count} of its {cells.Count} columns, first at "
                + $"({at.X}, {roof.YFloor}, {at.Z})",
                Severity.Complaint, Field: "walls", Subjects: [wall.Stamp.Unit]);
        }

        static ColumnSegment? Roof(IEnumerable<ColumnSegment> cell)
        {
            var stacked = cell.OrderBy(run => run.YFloor).ToList();
            for (var i = 1; i < stacked.Count; i++)
                if (stacked[i].YFloor > stacked[..i].Max(run => run.YTop)) return stacked[i];
            return null;
        }
    }

    /// <summary>The kinds of stamp a road may end on: an objective, a spawn or a wool room, and a building.</summary>
    private static readonly HashSet<string> Destinations =
        ["wool", "spawn", "destroyable", "core", "controlpoint", "flagpost", PropKinds.House];

    /// <summary><b><c>DR-END</c> — every road ends at a place</b>: each end of the line of every route that claims
    /// its ground lies on a column the record has claimed for an objective, a spawn, a wool room or a building
    /// (<see cref="WorldProvenance.HeldAt"/>, since the road's own paving claims the column over it), on a cave
    /// mouth the carves cut open to the sky, or on the line of another road.</summary>
    [Check(CheckStation.World, Gate = "a road ends at a place", Order = 10)]
    public static IEnumerable<Finding> RoadsEndAtPlaces(BuiltWorld built)
    {
        var provenance = built.Provenance;
        var roads = provenance.Routes.Where(route => route.ClaimsGround).ToList();
        var carved = provenance.Steps.LastOrDefault(step => step.Stage == StagedWorld.Carves)?.Spans;
        bool Mouth((int X, int Z) cell) => carved is not null && carved.TryGetValue(cell, out var span)
                                           && built.Surface.TryGetValue(cell, out var top) && span.TopCourse >= top - 1;
        bool Place((int X, int Z) cell, ProvenanceRoute from) =>
            provenance.HeldAt(cell.X, cell.Z).Any(claim => claim.Pass == ProvenancePass.Structure
                                                           && Destinations.Contains(claim.Owner.Kind))
            || Mouth(cell)
            || roads.Any(other => !ReferenceEquals(other, from) && other.Line.Contains(cell));

        foreach (var road in roads)
            foreach (var end in new[] { road.From, road.To }.Distinct())
                if (!Place(end, road))
                    yield return new Finding(DressingRules.RoadEnd,
                        $"road '{road.Owner.Unit}' ends at ({end.X}, {end.Z}), on no objective, spawn, building, "
                        + "cave mouth or other road",
                        Severity.Complaint, Field: "dressing.props", Subjects: [road.Owner.Unit]);
    }
}
