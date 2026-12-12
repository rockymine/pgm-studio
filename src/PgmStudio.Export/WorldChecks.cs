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
using PgmStudio.Pgm.Sketch;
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

    /// <summary><b><c>OB45</c> — every laid monument's box holds its material</b>: the blocks the ground lays for
    /// a <see cref="DestroyableStyles.Laid"/> monument, read off the world as built. A box holding none is a goal
    /// PGM loads at zero health, so it is refused.</summary>
    [Check(CheckStation.World, Gate = "a laid monument holds its material", Order = 2)]
    public static IEnumerable<Finding> LaidMonumentsHoldTheirMaterial(BuiltWorld built)
    {
        foreach (var goal in built.ResolvedIntent.Destroyables ?? [])
        {
            if (!goal.Laid || goal.Box is not { } box) continue;
            var material = MaterialIds.Resolve(goal.Materials);
            var held = 0;
            for (var x = box.MinX; x <= box.MaxX; x++)
            for (var y = box.MinY; y <= box.MaxY; y++)
            for (var z = box.MinZ; z <= box.MaxZ; z++)
                if (material.Contains(built.World.GetBlock(x, y, z).Id)) held++;
            if (held > 0) continue;

            var name = goal.GoalName;
            yield return new Finding(ObjectiveRules.LaidBoxEmpty,
                $"monument '{name}' is laid from ({box.MinX}, {box.MinY}, {box.MinZ}) to ({box.MaxX}, {box.MaxY}, "
                + $"{box.MaxZ}) and the world holds no block of '{goal.Materials}' there",
                Field: "destroyables", Subjects: [name], Measured: new Measurement(0, Low: 1));
        }
    }

    /// <summary><b><c>ST6</c> — every monument has its plate</b>: the bedrock square the stamper lays under each
    /// destroyable (<see cref="StructureStamper.Platform"/>), read back off the world as built, so a carve cutting it
    /// or ground too shallow to bury it under is heard. A core and a laid monument take no plate and are not
    /// asked.</summary>
    [Check(CheckStation.World, Gate = "a monument has its platform", Order = 2)]
    public static IEnumerable<Finding> MonumentsHavePlatforms(BuiltWorld built)
    {
        foreach (var goal in built.ResolvedIntent.Destroyables ?? [])
        {
            if (goal.Laid || goal.Box is not { } box) continue;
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
        var made = built.ThingLayers ?? new HashSet<string>();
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

    /// <summary><b><c>ST12</c> — an approach wall stands on an open-air approach</b>: no column of a wall holds a
    /// run of ground or of a thing lying over air over the ground the wall stands on — the roof of an encased
    /// lane or a deck over the approach. The wall stands on the top run of the layer it names, or with none named
    /// on the highest run that is not a thing's, as it is stamped.</summary>
    [Check(CheckStation.World, Gate = "an approach wall stands in the open", Order = 8)]
    public static IEnumerable<Finding> ApproachWallsStandInTheOpen(BuiltWorld built)
    {
        if (built.Columns is not { Count: > 0 } columns) yield break;
        var runs = columns.ToLookup(run => run.Cell);
        var made = built.ThingLayers ?? new HashSet<string>();
        foreach (var wall in built.ResolvedIntent.Structures?.Walls ?? [])
        {
            var cells = wall.Cells().ToList();
            var roofed = cells.Select(cell => (Cell: cell, Roof: Roof(runs[cell], wall.Layer, made)))
                .Where(entry => entry.Roof is not null).ToList();
            if (roofed.Count == 0) continue;
            var (at, roof) = (roofed[0].Cell, roofed[0].Roof!.Value);
            yield return new Finding(LayoutRules.WallUnderRoof,
                $"approach wall '{wall.Stamp.Unit}' from ({wall.Start.X}, {wall.Start.Z}) to ({wall.End.X}, {wall.End.Z}) "
                + $"has layer '{roof.Layer}' over it at {roofed.Count} of its {cells.Count} columns, first at "
                + $"({at.X}, {roof.YFloor}, {at.Z})",
                Severity.Complaint, Field: "walls", Subjects: [wall.Stamp.Unit]);
        }

        static ColumnSegment? Roof(IEnumerable<ColumnSegment> cell, string? layer, IReadOnlySet<string> made)
        {
            var stacked = cell.ToList();
            var standing = Standing(stacked, run => run.Layer == layer && layer is { Length: > 0 })
                           ?? Standing(stacked, run => !made.Contains(run.Layer));
            if (standing is not { } ground) return null;
            return stacked.Where(run => run.YFloor > ground.YTop).OrderBy(run => run.YFloor)
                .Select(run => (ColumnSegment?)run).FirstOrDefault();
        }

        static ColumnSegment? Standing(List<ColumnSegment> cell, Func<ColumnSegment, bool> of) =>
            cell.Where(of).OrderByDescending(run => run.YTop).Select(run => (ColumnSegment?)run).FirstOrDefault();
    }

    /// <summary>The four steps from a cell to the cells sharing a side with it.</summary>
    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary><b><c>ST13</c> — an underground section is enclosed in bedrock</b>: every block of each
    /// enclosure's bedrock ring over the height of its hall and every block of its roof's slab is bedrock, and
    /// no block of its fill over that height is air, read off the world as built. An entry's passage is the one
    /// way through.</summary>
    [Check(CheckStation.World, Gate = "an underground section is enclosed in bedrock", Order = 11)]
    public static IEnumerable<Finding> EnclosuresStandInBedrock(BuiltWorld built)
    {
        foreach (var enclosure in (built.Enclosures ?? []).Where(enclosure => enclosure.Through is null))
        {
            var lowest = enclosure.Floor.Values.Min();
            var bare = new List<(int X, int Y, int Z)>();
            var open = new List<(int X, int Y, int Z)>();
            foreach (var cell in enclosure.Bedrock)
                for (var y = lowest; y < enclosure.RoofY; y++)
                    if (built.World.GetBlock(cell.X, y, cell.Z).Id != Blocks.Bedrock) bare.Add((cell.X, y, cell.Z));
            foreach (var cell in enclosure.Roofed)
                if (built.World.GetBlock(cell.X, enclosure.RoofYAt(cell), cell.Z).Id != Blocks.Bedrock) bare.Add((cell.X, enclosure.RoofYAt(cell), cell.Z));
            foreach (var cell in enclosure.Fill)
                for (var y = lowest; y < enclosure.RoofY; y++)
                    if (built.World.GetBlock(cell.X, y, cell.Z).Id == Blocks.Air) open.Add((cell.X, y, cell.Z));
            if (bare.Count == 0 && open.Count == 0) continue;

            var first = bare.Concat(open).OrderBy(block => block.X).ThenBy(block => block.Z).ThenBy(block => block.Y).First();
            yield return new Finding(LayoutRules.EnclosureNotBedrock,
                $"enclosure '{enclosure.Id}' has {bare.Count} blocks of its bedrock ring and roof slab without bedrock and "
                + $"{open.Count} blocks of its fill open between y {lowest} and y {enclosure.RoofY}, first at "
                + $"({first.X}, {first.Y}, {first.Z})",
                Severity.Complaint, Subjects: [enclosure.Id], Measured: new Measurement(bare.Count + open.Count, High: 0));
        }
    }

    /// <summary><b><c>ST14</c> — the bedrock of an underground section carries 1 to 2 blocks of other material</b>:
    /// at the course under the roof, no block of the surround sharing a side with the hall or a passage is
    /// bedrock, every block of it further than 2 from them is, and over every block of the roof's slab lies a
    /// block that is neither air nor bedrock.</summary>
    [Check(CheckStation.World, Gate = "the bedrock of an underground section is lined and covered", Order = 12)]
    public static IEnumerable<Finding> EnclosuresAreLinedAndCovered(BuiltWorld built)
    {
        foreach (var enclosure in (built.Enclosures ?? []).Where(enclosure => enclosure.Through is null))
        {
            var course = enclosure.RoofY - 1;
            var inside = enclosure.Hall.Concat(enclosure.Entries.SelectMany(entry => entry.Passage.Keys)).ToHashSet();
            bool Within((int X, int Z) cell, int reach)
            {
                for (var dx = -reach; dx <= reach; dx++)
                for (var dz = -reach; dz <= reach; dz++)
                    if (inside.Contains((cell.X + dx, cell.Z + dz))) return true;
                return false;
            }

            var wrong = new List<(int X, int Z, bool Bare)>();
            foreach (var cell in enclosure.Fill.Concat(enclosure.Bedrock))
            {
                var bedrock = built.World.GetBlock(cell.X, course, cell.Z).Id == Blocks.Bedrock;
                if (bedrock && Sides.Any(step => inside.Contains((cell.X + step.X, cell.Z + step.Z)))) wrong.Add((cell.X, cell.Z, true));
                else if (!bedrock && !Within(cell, Enclosure.FillWidth)) wrong.Add((cell.X, cell.Z, false));
            }
            var uncovered = enclosure.Roofed
                .Where(cell => built.World.GetBlock(cell.X, enclosure.RoofYAt(cell) + 1, cell.Z).Id is Blocks.Air or Blocks.Bedrock)
                .OrderBy(cell => cell.X).ThenBy(cell => cell.Z).ToList();
            if (wrong.Count == 0 && uncovered.Count == 0) continue;

            var where = wrong.Count > 0
                ? wrong.OrderBy(block => block.X).ThenBy(block => block.Z).Select(block =>
                    $"({block.X}, {course}, {block.Z}) with {(block.Bare ? "none" : $"more than {Enclosure.FillWidth}")}").First()
                : $"({uncovered[0].X}, {enclosure.RoofYAt(uncovered[0]) + 1}, {uncovered[0].Z}) with nothing over the slab";
            yield return new Finding(LayoutRules.EnclosureLining,
                $"enclosure '{enclosure.Id}' has {wrong.Count} places where its bedrock does not stand behind 1 or "
                + $"{Enclosure.FillWidth} blocks of other material and {uncovered.Count} blocks of its roof slab with no "
                + $"block of other material over them, first at {where}",
                Severity.Complaint, Subjects: [enclosure.Id], Measured: new Measurement(wrong.Count + uncovered.Count, High: 0));
        }
    }

    /// <summary><b><c>LN7</c> — a lane under the ground has void beside it</b>: each enclosure has void beside
    /// its floor, and no column of that void holds a block under the roof, or under the lip where one hangs over
    /// it.</summary>
    [Check(CheckStation.World, Gate = "a lane under the ground has void beside it", Order = 13)]
    public static IEnumerable<Finding> EnclosedLanesHaveVoidBeside(BuiltWorld built)
    {
        foreach (var enclosure in (built.Enclosures ?? []).Where(enclosure => enclosure.Through is null))
        {
            if (enclosure.Void.Count == 0)
            {
                var at = enclosure.Floor.Keys.OrderBy(cell => cell.X).ThenBy(cell => cell.Z).First();
                yield return new Finding(LayoutRules.LaneVoidClosed,
                    $"enclosure '{enclosure.Id}' has no void beside its floor, whose first cell is ({at.X}, {at.Z})",
                    Severity.Complaint, Subjects: [enclosure.Id]);
                continue;
            }
            var lipped = enclosure.Entries.SelectMany(entry => entry.Lip.Select(cell => (cell, entry.LipFloorY)))
                .GroupBy(lip => lip.cell).ToDictionary(lip => lip.Key, lip => lip.Min(entry => entry.LipFloorY));
            var closed = new List<(int X, int Y, int Z)>();
            foreach (var cell in enclosure.Void.OrderBy(cell => cell.X).ThenBy(cell => cell.Z))
                for (var y = 0; y < lipped.GetValueOrDefault(cell, enclosure.RoofY); y++)
                    if (built.World.GetBlock(cell.X, y, cell.Z).Id != Blocks.Air) { closed.Add((cell.X, y, cell.Z)); break; }
            if (closed.Count == 0) continue;
            yield return new Finding(LayoutRules.LaneVoidClosed,
                $"enclosure '{enclosure.Id}' has {closed.Count} of the {enclosure.Void.Count} columns of its void holding a "
                + $"block under the roof at y {enclosure.RoofY}, first at ({closed[0].X}, {closed[0].Y}, {closed[0].Z})",
                Severity.Complaint, Subjects: [enclosure.Id], Measured: new Measurement(closed.Count, High: 0));
        }
    }

    /// <summary>The kinds of stamp a road may end on: an objective, a spawn or a wool room, and a building.</summary>
    private static readonly HashSet<string> Destinations =
        ["wool", "spawn", "destroyable", "core", "controlpoint", "flagpost", PropKinds.House];

    /// <summary><b><c>DR-END</c> — every road ends at a place</b>: each end of the line of every route that claims
    /// its ground lies on a column the record has claimed for an objective, a spawn, a wool room or a building
    /// (<see cref="WorldProvenance.HeldAt"/>, since the road's own paving claims the column over it), on a cave
    /// mouth the carves cut open to the sky, on the line of another road, or at the void: a column beside it with no
    /// ground, the edge a player crosses to the board's other side. A road meeting its own image across a board
    /// joined in the middle ends on that image's line.</summary>
    [Check(CheckStation.World, Gate = "a road ends at a place", Order = 10)]
    public static IEnumerable<Finding> RoadsEndAtPlaces(BuiltWorld built)
    {
        var provenance = built.Provenance;
        var roads = provenance.Routes.Where(route => route.ClaimsGround).ToList();
        var carved = provenance.Steps.Where(step => step.Stage.StartsWith(StagedCarve.Prefix, StringComparison.Ordinal))
            .Select(step => step.Spans).ToList();
        bool Mouth((int X, int Z) cell) => built.Surface.TryGetValue(cell, out var top)
                                           && carved.Any(spans => spans.TryGetValue(cell, out var span) && span.TopCourse >= top - 1);
        bool Place((int X, int Z) cell, ProvenanceRoute from) =>
            provenance.HeldAt(cell.X, cell.Z).Any(claim => claim.Pass == ProvenancePass.Structure
                                                           && Destinations.Contains(claim.Owner.Kind))
            || Mouth(cell)
            || Void(cell)
            || roads.Any(other => !ReferenceEquals(other, from) && other.Line.Contains(cell));
        bool Void((int X, int Z) cell) =>
            built.Surface.ContainsKey(cell)
            && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(step => !built.Surface.ContainsKey((cell.X + step.Item1, cell.Z + step.Item2)));

        foreach (var road in roads)
            foreach (var end in new[] { road.From, road.To }.Distinct())
                if (!Place(end, road))
                    yield return new Finding(DressingRules.RoadEnd,
                        $"road '{road.Owner.Unit}' ends at ({end.X}, {end.Z}), on no objective, spawn, building, "
                        + "cave mouth, other road or void",
                        Severity.Complaint, Field: "dressing.props", Subjects: [road.Owner.Unit]);
    }

    /// <summary><b><c>DR-SKY</c> — what floats stands above the build ceiling</b>: every course a floating thing holds
    /// (<see cref="WorldProvenance.Aloft"/>: a cloud, a goal marker) lies over the map's max build height, so no
    /// player builds up to it or stands on it. One finding per cloud naming its lowest block, and one for whatever
    /// else floats under the ceiling.</summary>
    [Check(CheckStation.World, Gate = "what floats stands above the build ceiling", Order = 14)]
    public static IEnumerable<Finding> AloftOverCeiling(BuiltWorld built)
    {
        if (built.ResolvedIntent.Build?.MaxHeight is not { } ceiling) yield break;
        var under = built.Provenance.Aloft.Where(entry => entry.Value.Floor <= ceiling)
            .ToDictionary(entry => entry.Key, entry => entry.Value.Floor);
        if (under.Count == 0) yield break;

        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var claim in built.Dressing.Placements)
        {
            if (claim.Aloft is not { } aloft) continue;
            var low = aloft.Where(entry => entry.Value.Floor <= ceiling)
                .OrderBy(entry => entry.Value.Floor).ThenBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z).ToList();
            foreach (var cell in aloft.Keys) under.Remove(cell);
            if (low.Count == 0 || !named.Add(claim.Owner.Unit)) continue;
            var ((x, z), (floor, _)) = (low[0].Key, low[0].Value);
            yield return new Finding(DressingRules.AloftUnderCeiling,
                $"{claim.Owner.Kind} '{claim.Owner.Unit}' holds ({x}, {floor}, {z}), at or under the build ceiling at y{ceiling}",
                Severity.Complaint, Field: "dressing.props", Subjects: [claim.Owner.Unit]);
        }
        if (under.Count == 0) yield break;
        var lowest = under.OrderBy(entry => entry.Value).ThenBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z).First();
        yield return new Finding(DressingRules.AloftUnderCeiling,
            $"something floating holds {Wording.Count(under.Count, "column", "columns")} at or under the build ceiling at "
            + $"y{ceiling}, the lowest at ({lowest.Key.X}, {lowest.Value}, {lowest.Key.Z})",
            Severity.Complaint);
    }
}
