using PgmStudio.Build;
using PgmStudio.World;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

using PgmStudio.Tests;
namespace PgmStudio.Export.Tests;

/// <summary>The checks of a built world that read the build record and the blocks: a stroke's material lies under
/// no building inside the outer ring of its footprint (<c>DR-INSIDE</c>), every monument has the plate the stamper
/// lays under it (<c>ST6</c>), bedrock lies under ground (<c>EZ6</c>), ground over the void is marked at y 0
/// (<c>EZ7</c>), an approach wall stands in the open (<c>ST12</c>), a building or a boulder stands whole
/// (<c>DR-CUT</c>), and every road ends at a place (<c>DR-END</c>).</summary>
public sealed class WorldChecksTests
{
    private static readonly PieceId House = new(PieceKinds.House, "h", 0);

    // A house claiming x and z 0..4, and one stroke image paving the given courses.
    private static BuiltWorld Built(params (int X, int Z)[] paved)
    {
        var provenance = new WorldProvenance();
        provenance.ClaimRect(-10, -10, 10, 10, 0, 7);
        provenance.ClaimRect(0, 0, 4, 4, 8, 10, House);
        var lane = new PieceId(PieceKinds.Stroke, "lane", 0);
        foreach (var (x, z) in paved) provenance.Claim(x, z, 7, 7, lane);
        return new BuiltWorld(new VoxelWorld(), 0, 8, 0, new MapIntent(), provenance, RoomShells.BuiltIn,
            Dressing: new DressingPlacement(Laid: [new StrokeRoute(lane, true, [(-6, 2), (6, 2)])]));
    }

    [Test]
    public async Task A_course_paved_inside_a_house_is_a_complaint_with_its_coordinates()
    {
        var findings = WorldChecks.StrokesStayOutOfBuildings(Built((2, 2), (3, 1))).ToList();

        await Assert.That(findings.Select(finding => finding.Rule).Distinct()).IsEquivalentTo(new[] { DressingRules.StrokeInBuilding });
        await Assert.That(findings.All(finding => finding.Severity == Severity.Complaint)).IsTrue();
        await Assert.That(findings.Select(finding => finding.Message)).IsEquivalentTo(new[]
        {
            "stroke 'lane' lays its material at (2, 2) inside building 'h'",
            "stroke 'lane' lays its material at (3, 1) inside building 'h'",
        });
        await Assert.That(findings[0].SubjectIds).IsEquivalentTo(new[] { "lane", "h" });
    }

    [Test]
    public async Task A_course_at_the_edge_of_a_house_or_beside_it_is_allowed()
    {
        await Assert.That(WorldChecks.StrokesStayOutOfBuildings(Built((0, 2), (4, 2), (-1, 2), (5, 2), (2, 0))))
            .IsEmpty();
    }

    [Test]
    public async Task The_world_station_runs_the_check()
    {
        var findings = Checks.Run(CheckStation.World, Built((2, 2)));

        await Assert.That(findings.Any(finding => finding.Rule == DressingRules.StrokeInBuilding)).IsTrue();
    }

    // A wall from (0, 0) to (0, 4): two blocks thick along x, so its columns are x -1 and 0, z 0 to 3.
    private static readonly WallStructure Wall = new([[0, 0], [0, 4]], 5, new PieceId("wall", "w", 0));

    private static BuiltWorld Standing(VoxelWorld world, IReadOnlyList<ColumnSegment>? columns = null,
                                     WallStructure? wall = null, IReadOnlySet<string>? made = null) =>
        new(world, 0, 8, 0,
            new MapIntent { Structures = wall is { } stated ? new StructureIntent { Walls = [stated] } : null },
            new WorldProvenance(), RoomShells.BuiltIn, Columns: columns, ThingLayers: made);

    [Test]
    public async Task Bedrock_with_nothing_over_it_is_one_complaint_per_patch()
    {
        var world = new VoxelWorld();
        foreach (var x in new[] { 0, 1, 2, 9 }) world.SetBlock(x, 0, 0, Blocks.Bedrock);
        world.SetBlock(1, 1, 0, Blocks.Bedrock);
        world.SetBlock(2, 1, 0, Blocks.Stone);

        var findings = WorldChecks.BedrockLiesUnderGround(Standing(world)).ToList();

        await Assert.That(findings.Select(finding => finding.Message)).IsEquivalentTo(new[]
        {
            "2 columns from (0, 0) to (1, 0) hold bedrock at y 0 and nothing over it, first at (0, 0, 0)",
            "1 columns from (9, 0) to (9, 0) hold bedrock at y 0 and nothing over it, first at (9, 0, 0)",
        });
        await Assert.That(findings.All(finding => finding.Rule == EditZoneRules.BedrockUnderVoid
                                                  && finding.Severity == Severity.Complaint)).IsTrue();
    }

    [Test]
    public async Task An_approach_wall_is_its_own_bedrock()
    {
        var world = new VoxelWorld();
        foreach (var cell in Wall.Cells())
            for (var y = 0; y <= 5; y++) world.SetBlock(cell.X, y, cell.Z, Blocks.Bedrock);

        await Assert.That(WorldChecks.BedrockLiesUnderGround(Standing(world, wall: Wall))).IsEmpty();
        await Assert.That(WorldChecks.BedrockLiesUnderGround(Standing(world))).IsNotEmpty();
    }

    [Test]
    public async Task Ground_over_the_void_is_a_complaint_per_layer_until_y_0_is_marked()
    {
        var world = new VoxelWorld();
        world.SetBlock(3, 0, 0, Blocks.Bedrock);
        world.SetBlock(5, 0, 0, Blocks.PistonMoving);
        ColumnSegment[] columns =
        [
            new(2, 0, 10, 14, "isle"), new(3, 0, 10, 14, "isle"), new(4, 0, 10, 14, "isle"), new(5, 0, 10, 14, "isle"),
            new(3, 0, 0, 6, "field"), new(8, 0, 20, 22, "deck"),
        ];

        var findings = WorldChecks.GroundOverTheVoidIsMarked(Standing(world, columns, made: new HashSet<string> { "deck" })).ToList();

        await Assert.That(findings.Select(finding => finding.Message)).IsEquivalentTo(new[]
        {
            "layer 'isle' has 2 columns of ground with nothing at y 0 under them, first at (2, 0, 0) under ground from y 10",
        });
        await Assert.That(findings[0].Rule).IsEqualTo(EditZoneRules.UnmarkedIsland);
        await Assert.That(findings[0].Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(findings[0].SubjectIds).IsEquivalentTo(new[] { "isle" });
    }

    [Test]
    public async Task A_wall_under_a_run_lying_over_air_is_a_complaint()
    {
        ColumnSegment[] columns =
        [
            new(0, 1, 0, 6, "lane"), new(0, 1, 20, 24, "roof"),
            new(-1, 1, 0, 6, "lane"), new(-1, 1, 20, 24, "roof"),
            new(0, 2, 0, 6, "lane"), new(0, 2, 6, 9, "hill"),
        ];

        var findings = WorldChecks.ApproachWallsStandInTheOpen(
            Standing(new VoxelWorld(), columns, Wall with { Layer = "lane" })).ToList();

        await Assert.That(findings.Select(finding => finding.Message)).IsEquivalentTo(new[]
        {
            "approach wall 'w' from (0, 0) to (0, 4) has layer 'roof' over it at 2 of its 8 columns, first at (-1, 20, 1)",
        });
        await Assert.That(findings[0].Rule).IsEqualTo(LayoutRules.WallUnderRoof);
        await Assert.That(findings[0].Severity).IsEqualTo(Severity.Complaint);
    }

    [Test]
    public async Task A_wall_naming_no_layer_stands_on_the_roof_and_is_in_the_open()
    {
        ColumnSegment[] columns = [new(0, 1, 0, 6, "lane"), new(0, 1, 20, 24, "roof")];

        await Assert.That(WorldChecks.ApproachWallsStandInTheOpen(Standing(new VoxelWorld(), columns, Wall))).IsEmpty();
    }

    [Test]
    public async Task A_made_thing_over_a_wall_naming_no_layer_is_its_roof()
    {
        ColumnSegment[] columns = [new(0, 1, 0, 6, "lane"), new(0, 1, 20, 24, "balloon")];

        var finding = WorldChecks.ApproachWallsStandInTheOpen(
            Standing(new VoxelWorld(), columns, Wall, made: new HashSet<string> { "balloon" })).Single();

        await Assert.That(finding.Message).Contains("has layer 'balloon' over it at 1 of its 8 columns");
    }

    [Test]
    public async Task A_wall_with_ground_resting_on_ground_stands_in_the_open()
    {
        ColumnSegment[] columns = [new(0, 2, 0, 6, "lane"), new(0, 2, 6, 9, "hill")];

        await Assert.That(WorldChecks.ApproachWallsStandInTheOpen(Standing(new VoxelWorld(), columns, Wall))).IsEmpty();
    }

    [Test]
    public async Task The_world_station_runs_the_bedrock_and_wall_checks()
    {
        var world = new VoxelWorld();
        world.SetBlock(9, 0, 9, Blocks.Bedrock);
        ColumnSegment[] columns = [new(0, 1, 0, 6, "lane"), new(0, 1, 20, 24, "roof"), new(30, 30, 10, 12, "isle")];

        var rules = Checks.Run(CheckStation.World, Standing(world, columns, Wall with { Layer = "lane" }))
            .Select(finding => finding.Rule).ToHashSet();

        await Assert.That(rules).Contains(EditZoneRules.BedrockUnderVoid);
        await Assert.That(rules).Contains(EditZoneRules.UnmarkedIsland);
        await Assert.That(rules).Contains(LayoutRules.WallUnderRoof);
    }

    // A monument anchored on column (0, 0), its box floating 2 over ground whose first air is y 20, with the plate
    // laid under it unless told not to.
    private static BuiltWorld WithMonument(bool plated, params (int X, int Z)[] dug)
    {
        var goal = new DestroyableIntent
        {
            Id = "red-monument", Owner = "red", Anchor = new Pt(0, 20, 0), Float = 2,
            Box = BlockCuboid.FromLast(-1, 22, -1, 1, 24, 1),
        };
        var world = new VoxelWorld();
        var plate = StructureStamper.Platform(0, 0, groundTop: 20);
        if (plated) Placer.Place(world, null, StructureStamper.PlatformStamp(), new Placement(null, new Frame((0, 0)), new Height.Absolute(plate.MinY)));
        for (var x = -2; x <= 2; x++)
            for (var z = -2; z <= 2; z++)
                for (var y = plate.MinY + 1; y < 20; y++) world.SetBlock(x, y, z, PgmStudio.Minecraft.Palette.Blocks.Stone);
        foreach (var (x, z) in dug) world.SetBlock(x, plate.MinY, z, PgmStudio.Minecraft.Palette.Blocks.Air);
        return new BuiltWorld(world, 0, 21, 0, new MapIntent { Destroyables = [goal] }, new WorldProvenance(),
            RoomShells.BuiltIn);
    }

    [Test]
    public async Task A_monument_over_its_whole_plate_raises_nothing()
    {
        await Assert.That(WorldChecks.MonumentsHavePlatforms(WithMonument(plated: true))).IsEmpty();
    }

    [Test]
    public async Task A_monument_with_no_plate_is_a_complaint_naming_where_the_plate_belongs()
    {
        var finding = WorldChecks.MonumentsHavePlatforms(WithMonument(plated: false)).Single();

        await Assert.That(finding.Rule).IsEqualTo(LayoutRules.MonumentPlatform);
        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Message)
            .IsEqualTo("monument 'red-monument' has 25 of the 25 blocks of its plate at y 16 without bedrock, first at (-2, 16, -2)");
        await Assert.That(finding.SubjectIds).IsEquivalentTo(new[] { "red-monument" });
    }

    [Test]
    public async Task A_plate_a_later_pass_cut_into_is_heard_block_by_block()
    {
        var finding = WorldChecks.MonumentsHavePlatforms(WithMonument(plated: true, (1, 2), (2, 2))).Single();

        await Assert.That(finding.Message).StartsWith("monument 'red-monument' has 2 of the 25 blocks");
        await Assert.That(finding.Message).EndsWith("first at (1, 16, 2)");
    }

    [Test]
    public async Task A_monument_on_a_deck_one_course_thick_over_air_stands_on_ground_too_thin()
    {
        var built = WithMonument(plated: true);
        built.World.SetBlock(0, 17, 0, PgmStudio.Minecraft.Palette.Blocks.Air);
        built.World.SetBlock(0, 18, 0, PgmStudio.Minecraft.Palette.Blocks.Air);

        var finding = WorldChecks.MonumentsHavePlatforms(built).Single();

        await Assert.That(finding.Rule).IsEqualTo(LayoutRules.MonumentPlatform);
        await Assert.That(finding.Message)
            .IsEqualTo("monument 'red-monument' stands on ground thinner than 4 courses over its plate: 2 blocks of air or fluid under it, first at (0, 17, 0)");
    }

    [Test]
    public async Task The_world_station_asks_every_monument_for_its_plate()
    {
        var asked = Checks.Each(CheckStation.World, WithMonument(plated: false));

        var platform = asked.Single(entry => entry.Gate == "a monument has its platform").Findings;
        await Assert.That(platform.Single().Rule).IsEqualTo(LayoutRules.MonumentPlatform);
        await Assert.That(platform.Refuses).IsFalse();
    }

    // A board whose build ceiling is y40, with a cloud floating at the given course and a marker over it.
    private static BuiltWorld Floating(int cloudFloor, int markerFloor)
    {
        var provenance = new WorldProvenance();
        var field = Enumerable.Range(0, 25).SelectMany(x => Enumerable.Range(0, 25).Select(z => (x, z))).ToList();
        provenance.Claim(field, 0, 9);
        provenance.AddStep(new BuildStep("ground", BuildStepKinds.Ground, (field.ToDictionary(cell => cell, _ => (0, 9))).Sets()));
        var cloud = new Dictionary<(int X, int Z), CourseSet> { [(3, 3)] = CourseSet.Span(cloudFloor, cloudFloor + 2), [(4, 3)] = CourseSet.Span(cloudFloor + 1, cloudFloor + 2) };
        var puff = new PieceId(PieceKinds.Cloud, "puff", 0);
        provenance.Claim(cloud.Keys, cloud, puff);
        Placer.Place(new VoxelWorld(), provenance, GoalMarkerStamper.Marker(0),
            new Placement(GoalMarkerStamper.OwnerOf(new PieceId(PieceKinds.WoolRoom, "w", 0)), new Frame((20, 20)), new Height.Absolute(markerFloor)));
        var dressing = new DressingPlacement(Owners: [puff], Record: provenance);
        var intent = new MapIntent { Build = new BuildIntent { MaxHeight = 40 } };
        return new BuiltWorld(new VoxelWorld(), 0, 8, 0, intent, provenance, RoomShells.BuiltIn, Dressing: dressing);
    }

    [Test]
    public async Task A_cloud_and_a_marker_over_the_build_ceiling_raise_nothing()
    {
        await Assert.That(WorldChecks.OverCeiling(Floating(cloudFloor: 41, markerFloor: 45)).ToList()).IsEmpty();
    }

    [Test]
    public async Task A_cloud_at_the_build_ceiling_is_named_at_its_lowest_block()
    {
        var findings = WorldChecks.OverCeiling(Floating(cloudFloor: 40, markerFloor: 45)).ToList();

        await Assert.That(findings.Count).IsEqualTo(1);
        await Assert.That(findings[0].Rule).IsEqualTo(DressingRules.UnderCeiling);
        await Assert.That(findings[0].Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(findings[0].Message).Contains("cloud 'puff' holds (3, 40, 3)");
    }

    [Test]
    public async Task A_marker_under_the_build_ceiling_is_named_by_where_it_floats()
    {
        var findings = WorldChecks.OverCeiling(Floating(cloudFloor: 41, markerFloor: 38)).ToList();

        await Assert.That(findings.Count).IsEqualTo(1);
        await Assert.That(findings[0].Message).Contains("the lowest at (19, 38, 19)");
    }

    // A world holding the two blocks of a building's stamp but the given ones, and a boulder whose stamp it holds whole.
    private static BuiltWorld Stamped(params (int X, int Y, int Z)[] taken)
    {
        var world = new VoxelWorld();
        LaidBlock[] house = [new(1, 8, 1, 5, 0), new(1, 9, 1, 5, 0)];
        LaidBlock[] rock = [new(9, 8, 9, 4, 0)];
        foreach (var block in house.Concat(rock)) world.SetBlock(block.X, block.Y, block.Z, block.Id, block.Data);
        foreach (var (x, y, z) in taken) world.SetBlock(x, y, z, 0);
        var dressing = new DressingPlacement(Stamped:
            [new PropStamp(House, house), new PropStamp(new PieceId(PieceKinds.Boulder, "r", 0), rock)]);
        return new BuiltWorld(world, 0, 8, 0, new MapIntent(), new WorldProvenance(), RoomShells.BuiltIn, Dressing: dressing);
    }

    [Test]
    public async Task A_building_lacking_a_block_of_its_stamp_is_a_complaint_with_where()
    {
        var findings = WorldChecks.PropsStandWhole(Stamped((1, 9, 1))).ToList();

        await Assert.That(findings.Count).IsEqualTo(1);
        await Assert.That(findings[0].Rule).IsEqualTo(DressingRules.PropCut);
        await Assert.That(findings[0].Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(findings[0].Message).IsEqualTo("building 'h' has 1 block of its 2 missing against its stamp, first at (1, 9, 1)");
        await Assert.That(findings[0].SubjectIds).IsEquivalentTo(new[] { "h" });
    }

    [Test]
    public async Task A_boulder_lacking_a_block_is_named_and_props_standing_whole_say_nothing()
    {
        await Assert.That(WorldChecks.PropsStandWhole(Stamped())).IsEmpty();
        await Assert.That(WorldChecks.PropsStandWhole(Stamped((9, 8, 9))).Single().Message)
            .IsEqualTo("boulder 'r' has 1 block of its 1 missing against its stamp, first at (9, 8, 9)");
        await Assert.That(Checks.Run(CheckStation.World, Stamped((9, 8, 9))).Any(finding => finding.Rule == DressingRules.PropCut))
            .IsTrue();
    }

    // A house over x and z 0..4, a wool room's column at (20, 0), a cave mouth at (0, 20) over ground whose first air
    // course is 8, cut by the first of two carves, and a tunnel under (10, 20) that stays covered, cut by the second, and one road image per line given, each claiming
    // the columns of its line after the structures as the dressing does.
    private static BuiltWorld Roads(params (int X, int Z)[][] lines)
    {
        var provenance = new WorldProvenance();
        var board = Enumerable.Range(-30, 61).SelectMany(x => Enumerable.Range(-30, 61).Select(z => (x, z))).ToList();
        provenance.ClaimRect(-30, -30, 30, 30, 0, 7);
        provenance.AddStep(new BuildStep("ground", BuildStepKinds.Ground, (board.ToDictionary(cell => cell, _ => (0, 7))).Sets()));
        provenance.ClaimRect(0, 0, 4, 4, 8, 10, House);
        provenance.Claim(20, 0, 8, 10, new PieceId(PieceKinds.WoolRoom, "red", 0));
        provenance.Claim(-20, 0, 8, 10, new PieceId("wall", "w", 0));
        provenance.AddStep(new BuildStep("structures", BuildStepKinds.Structures, (board.ToDictionary(cell => cell, _ => (8, 10))).Sets()));
        provenance.AddStep(new BuildStep("carve mouth", BuildStepKinds.Carve, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(0, 20)] = (4, 7) }).Sets()));
        provenance.AddStep(new BuildStep("carve tunnel", BuildStepKinds.Carve, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(10, 20)] = (2, 4) }).Sets()));
        var routes = new List<StrokeRoute>();
        for (var at = 0; at < lines.Length; at++)
        {
            var road = new PieceId(PieceKinds.Stroke, $"road{at}", 0);
            routes.Add(new StrokeRoute(road, true, lines[at]));
            provenance.Claim(lines[at], 7, 7, road);
        }
        routes.Add(new StrokeRoute(new PieceId(PieceKinds.Stroke, "paint", 0), false, [(-9, -9), (-9, 9)]));
        var ground = new Dictionary<(int X, int Z), int>();
        for (var x = -30; x <= 30; x++)
            for (var z = -30; z <= 30; z++) ground[(x, z)] = 8;
        return new BuiltWorld(new VoxelWorld(), 0, 8, 0, new MapIntent(), provenance, RoomShells.BuiltIn,
            Dressing: new DressingPlacement(Laid: routes), Ground: ground);
    }

    [Test]
    public async Task A_road_from_a_building_to_a_wool_room_and_one_joining_it_from_a_cave_mouth_end_at_places()
    {
        var findings = WorldChecks.RoadsEndAtPlaces(Roads([(2, 2), (12, 0), (20, 0)], [(0, 20), (12, 0)])).ToList();

        await Assert.That(findings).IsEmpty();
    }

    [Test]
    public async Task A_road_ending_at_the_edge_of_the_ground_beside_the_void_ends_at_a_place()
    {
        var findings = WorldChecks.RoadsEndAtPlaces(Roads([(2, 2), (30, 5)])).ToList();

        await Assert.That(findings).IsEmpty();
    }

    [Test]
    public async Task A_road_ending_on_open_ground_a_covered_tunnel_or_a_wall_is_a_complaint_at_its_end()
    {
        var findings = WorldChecks.RoadsEndAtPlaces(Roads([(2, 2), (12, 12)], [(10, 20), (-20, 0)])).ToList();

        await Assert.That(findings.All(finding => finding.Rule == DressingRules.RoadEnd
                                                  && finding.Severity == Severity.Complaint)).IsTrue();
        await Assert.That(findings.Select(finding => finding.Message)).IsEquivalentTo(new[]
        {
            "road 'road0' ends at (12, 12), on no objective, spawn, building, cave mouth, other road or void",
            "road 'road1' ends at (10, 20), on no objective, spawn, building, cave mouth, other road or void",
            "road 'road1' ends at (-20, 0), on no objective, spawn, building, cave mouth, other road or void",
        });
        await Assert.That(Checks.Run(CheckStation.World, Roads([(12, 12), (13, 12)]))
            .Count(finding => finding.Rule == DressingRules.RoadEnd)).IsEqualTo(2);
    }
}
