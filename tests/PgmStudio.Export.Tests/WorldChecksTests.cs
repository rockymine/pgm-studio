using PgmStudio.Build.Reading;
using PgmStudio.Build.Builder;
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

/// <summary>The checks of a built world that read the build record and the blocks: every monument has the plate the stamper
/// lays under it (<c>ST6</c>), bedrock lies under ground (<c>EZ6</c>), ground over the void is marked at y 0
/// (<c>EZ7</c>), and a building or a boulder stands whole (<c>DR-CUT</c>).</summary>
public sealed class WorldChecksTests
{
    private static readonly PieceId House = new(PieceKinds.House, "h", 0);

    // A wall from (0, 0) to (0, 4): two blocks thick along x, so its columns are x -1 and 0, z 0 to 3.
    private static readonly WallStructure Wall = new([[0, 0], [0, 4]], 5, new PieceId("wall", "w", 0));

    private static BuiltWorld StandingIn(VoxelWorld world, IReadOnlyList<ColumnSegment>? columns = null,
                                     WallStructure? wall = null, IReadOnlySet<string>? made = null) =>
        new(world, 0, 8, 0,
            Standing.Stated(new MapIntent { Structures = wall is { } stated ? new StructureIntent { Walls = [stated] } : null }),
            new WorldProvenance(), RoomShells.BuiltIn, Columns: columns, ThingLayers: made);

    [Test]
    public async Task Bedrock_with_nothing_over_it_is_one_complaint_per_patch()
    {
        var world = new VoxelWorld();
        foreach (var x in new[] { 0, 1, 2, 9 }) world.SetBlock(x, 0, 0, Blocks.Bedrock);
        world.SetBlock(1, 1, 0, Blocks.Bedrock);
        world.SetBlock(2, 1, 0, Blocks.Stone);

        var findings = WorldChecks.BedrockLiesUnderGround(StandingIn(world)).ToList();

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

        await Assert.That(WorldChecks.BedrockLiesUnderGround(StandingIn(world, wall: Wall))).IsEmpty();
        await Assert.That(WorldChecks.BedrockLiesUnderGround(StandingIn(world))).IsNotEmpty();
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

        var findings = WorldChecks.GroundOverTheVoidIsMarked(StandingIn(world, columns, made: new HashSet<string> { "deck" })).ToList();

        await Assert.That(findings.Select(finding => finding.Message)).IsEquivalentTo(new[]
        {
            "layer 'isle' has 2 columns of ground with nothing at y 0 under them, first at (2, 0, 0) under ground from y 10",
        });
        await Assert.That(findings[0].Rule).IsEqualTo(EditZoneRules.UnmarkedIsland);
        await Assert.That(findings[0].Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(findings[0].SubjectIds).IsEquivalentTo(new[] { "isle" });
    }

    [Test]
    public async Task The_world_station_runs_the_bedrock_checks()
    {
        var world = new VoxelWorld();
        world.SetBlock(9, 0, 9, Blocks.Bedrock);
        ColumnSegment[] columns = [new(30, 30, 10, 12, "isle")];

        var rules = Checks.Run(CheckStation.World, StandingIn(world, columns))
            .Select(finding => finding.Rule).ToHashSet();

        await Assert.That(rules).Contains(EditZoneRules.BedrockUnderVoid);
        await Assert.That(rules).Contains(EditZoneRules.UnmarkedIsland);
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
        var plate = GoalRecipes.PlateUnder((0, 0), groundTop: 20);
        if (plated) Placer.Place(world, new WorldProvenance(), new Stamp([GoalRecipes.Plate(0)]),
            new Placement(new Frame((0, 0)), new Height.Absolute(plate.MinY)), new PieceId(PieceKinds.Destroyable, "red-monument", 0));
        for (var x = -2; x <= 2; x++)
            for (var z = -2; z <= 2; z++)
                for (var y = plate.MinY + 1; y < 20; y++) world.SetBlock(x, y, z, PgmStudio.Minecraft.Palette.Blocks.Stone);
        foreach (var (x, z) in dug) world.SetBlock(x, plate.MinY, z, PgmStudio.Minecraft.Palette.Blocks.Air);
        return new BuiltWorld(world, 0, 21, 0, Standing.Stated(new MapIntent { Destroyables = [goal] }), new WorldProvenance(),
            RoomShells.BuiltIn);
    }

    [Test]
    public async Task A_monument_over_its_whole_plate_raises_nothing()
    {
        await Assert.That(WorldChecks.MonumentsHavePlatforms(WithMonument(plated: true))).IsEmpty();
    }

    [Test]
    public async Task A_monument_with_no_plate_is_a_report_naming_where_the_plate_belongs()
    {
        var finding = WorldChecks.MonumentsHavePlatforms(WithMonument(plated: false)).Single();

        await Assert.That(finding.Rule).IsEqualTo(LayoutRules.MonumentPlatform);
        await Assert.That(finding.Severity).IsNull();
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
        return new BuiltWorld(world, 0, 8, 0, Standing.Stated(new MapIntent()), new WorldProvenance(), RoomShells.BuiltIn, Dressing: dressing);
    }

    [Test]
    public async Task A_building_lacking_a_block_of_its_stamp_is_a_report_with_where()
    {
        var findings = WorldChecks.PropsStandWhole(Stamped((1, 9, 1))).ToList();

        await Assert.That(findings.Count).IsEqualTo(1);
        await Assert.That(findings[0].Rule).IsEqualTo(DressingRules.PropCut);
        await Assert.That(findings[0].Severity).IsNull();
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
}
