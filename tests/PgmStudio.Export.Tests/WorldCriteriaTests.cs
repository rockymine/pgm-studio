using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.World;
using PgmStudio.Analysis.Playability;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

using PgmStudio.Tests;
namespace PgmStudio.Export.Tests;

/// <summary>What an export says of the ground a built world stands on: the platform of a monument, bedrock with nothing over
/// it, unmarked ground over the void, and a building or a boulder that lost a block.</summary>
public sealed class WorldCriteriaTests
{
    private static readonly PieceId House = new(PieceKinds.House, "h", 0);

    // A wall from (0, 0) to (0, 4): two blocks thick along x, so its columns are x -1 and 0, z 0 to 3.
    private static readonly WallStructure Wall = new([[0, 0], [0, 4]], 5, new PieceId("wall", "w", 0));

    private static BuiltWorld StandingIn(VoxelWorld world, IReadOnlyList<ColumnSegment>? columns = null,
                                     WallStructure? wall = null, IReadOnlySet<string>? made = null) =>
        new(world, 0, 8, 0,
            Standing.Stated(new MapIntent { Structures = wall is { } stated ? new StructureIntent { Walls = [stated] } : null }),
            Recorded(wall), RoomShells.BuiltIn, Columns: columns, PieceLayers: made);

    private static WorldProvenance Recorded(WallStructure? wall)
    {
        var record = new WorldProvenance();
        if (wall is { } stated) record.AddStep(new BuildStep(BuildStages.GamePieces, BuildOperations.Place, stated.Stamp)
            { Laid = [new StepPart(StampParts.Wall, stated.Cells().ToDictionary(cell => cell, _ => CourseSet.Span(0, 5)))] });
        return record;
    }

    private static List<Finding> Of(BuiltWorld built, params Criterion[] asked) =>
        [.. MapCriteria.Failing(MapWalk.Built(built, null)).Where(finding => asked.Any(criterion => criterion.Name == finding.Name))];

    [Test]
    public async Task Bedrock_with_nothing_over_it_is_one_complaint_per_patch()
    {
        var world = new VoxelWorld();
        foreach (var x in new[] { 0, 1, 2, 9 }) world.SetBlock(x, 0, 0, Blocks.Bedrock);
        world.SetBlock(1, 1, 0, Blocks.Bedrock);
        world.SetBlock(2, 1, 0, Blocks.Stone);

        var findings = Of(StandingIn(world), GroundCriteria.BedrockUnderGround);

        await Assert.That(findings.Select(finding => finding.Message)).IsEquivalentTo(new[]
        {
            "bedrock under ground fails map: 2 columns from (0, 0) to (1, 0) hold bedrock at y 0 and nothing over it, at most 0. 2 blocks round (1, 0). No cause found. No suggestion.",
            "bedrock under ground fails map: 1 column from (9, 0) to (9, 0) hold bedrock at y 0 and nothing over it, at most 0. 1 block round (9, 0). No cause found. No suggestion.",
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

        await Assert.That(Of(StandingIn(world, wall: Wall), GroundCriteria.BedrockUnderGround)).IsEmpty();
        await Assert.That(Of(StandingIn(world), GroundCriteria.BedrockUnderGround)).IsNotEmpty();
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

        var findings = Of(StandingIn(world, columns, made: new HashSet<string> { "deck" }), GroundCriteria.GroundMarkedOverVoid);

        await Assert.That(findings.Select(finding => finding.Message)).IsEquivalentTo(new[]
        {
            "ground marked over void fails isle: 2 columns of its ground have nothing at y 0 under them, first at (2, 0, 0) under ground from y 10, at most 0. 2 blocks in 2 places: 1 at (2, 0), 1 at (4, 0). No cause found. No suggestion.",
        });
        await Assert.That(findings[0].Rule).IsEqualTo(EditZoneRules.UnmarkedIsland);
        await Assert.That(findings[0].Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(findings[0].SubjectIds).IsEquivalentTo(new[] { "isle" });
    }

    // A monument anchored on column (0, 0), its box floating 2 over ground whose first air is y 20, with the plate
    // laid under it unless told not to.
    private static BuiltWorld WithMonument(bool plated, params Column[] dug)
    {
        var goal = new DestroyableIntent
        {
            Id = "red-monument", Owner = "red", Anchor = new Pt(0, 20, 0), Height = new Height.Area(2),
            Box = BlockCuboid.FromLast(-1, 22, -1, 1, 24, 1),
        };
        var world = new VoxelWorld();
        var plate = ObjectiveFootprint.PlateUnder((0, 0), groundTop: 20);
        if (plated) Placer.Place(world, new WorldProvenance(), new Stamp([DestroyableRecipe.Plate(0)]),
            new Placement(new Frame((0, 0)), new Height.Absolute(plate.MinY)), new PieceId(PieceKinds.Destroyable, "red-monument", 0));
        for (var x = -2; x <= 2; x++)
            for (var z = -2; z <= 2; z++)
                for (var y = plate.MinY + 1; y < 20; y++) world.SetBlock(x, y, z, PgmStudio.Minecraft.Palette.Blocks.Stone);
        foreach (var (x, z) in dug) world.SetBlock(x, plate.MinY, z, PgmStudio.Minecraft.Palette.Blocks.Air);
        return new BuiltWorld(world, 0, 21, 0, Standing.Stated(new MapIntent { Destroyables = [goal] }), new WorldProvenance(),
            RoomShells.BuiltIn);
    }

    private static List<Finding> Platform(BuiltWorld built) => Of(built, GoalGroundCriteria.MonumentOverPlate, GoalGroundCriteria.MonumentOnSolidGround);

    [Test]
    public async Task A_monument_over_its_whole_plate_raises_nothing()
    {
        await Assert.That(Platform(WithMonument(plated: true))).IsEmpty();
    }

    [Test]
    public async Task A_monument_with_no_plate_is_a_report_naming_where_the_plate_belongs()
    {
        var finding = Platform(WithMonument(plated: false)).Single();

        await Assert.That(finding.Rule).IsEqualTo(LayoutRules.MonumentPlatform);
        await Assert.That(finding.Severity).IsNull();
        await Assert.That(finding.Message)
            .IsEqualTo("monument over plate fails red-monument: 25 of the 25 blocks of its plate at y 16 are no bedrock, at most 0. Cause: the position of red-monument at (0, 0). No suggestion.");
        await Assert.That(finding.SubjectIds).IsEquivalentTo(new[] { "red-monument" });
    }

    [Test]
    public async Task A_plate_a_later_pass_cut_into_is_heard_block_by_block()
    {
        var finding = Platform(WithMonument(plated: true, (1, 2), (2, 2))).Single();

        await Assert.That(finding.Message).IsEqualTo("monument over plate fails red-monument: 2 of the 25 blocks of its plate at y 16 are no bedrock, at most 0. Cause: the position of red-monument at (2, 2). No suggestion.");
    }

    [Test]
    public async Task A_monument_on_a_deck_one_course_thick_over_air_stands_on_ground_too_thin()
    {
        var built = WithMonument(plated: true);
        built.World.SetBlock(0, 17, 0, PgmStudio.Minecraft.Palette.Blocks.Air);
        built.World.SetBlock(0, 18, 0, PgmStudio.Minecraft.Palette.Blocks.Air);

        var finding = Platform(built).Single();

        await Assert.That(finding.Rule).IsEqualTo(LayoutRules.MonumentPlatform);
        await Assert.That(finding.Message)
            .IsEqualTo("monument on solid ground fails red-monument: 2 blocks of air or fluid in the ground over its plate, at most 0. Cause: the position of red-monument at (0, 0). No suggestion.");
    }

    // A world holding the two blocks of a building's stamp but the given ones, and a boulder whose stamp it holds whole.
    private static BuiltWorld Stamped(params BlockPlace[] taken)
    {
        var world = new VoxelWorld();
        LaidBlock[] house = [new(1, 8, 1, 5, 0), new(1, 9, 1, 5, 0)];
        LaidBlock[] rock = [new(9, 8, 9, 4, 0)];
        foreach (var block in house.Concat(rock)) world.SetBlock(block.X, block.Y, block.Z, block.Id, block.Data);
        foreach (var (x, y, z) in taken) world.SetBlock(x, y, z, 0);
        var dressing = new DressingPlacement(Stamped:
            [new StatedPiece(House, house), new StatedPiece(new PieceId(PieceKinds.Boulder, "r", 0), rock)]);
        return new BuiltWorld(world, 0, 8, 0, Standing.Stated(new MapIntent()), new WorldProvenance(), RoomShells.BuiltIn, Dressing: dressing);
    }

    [Test]
    public async Task A_building_lacking_a_block_of_its_recipe_is_a_report_with_where()
    {
        var finding = Of(Stamped((1, 9, 1)), LossCriteria.PieceStandsWhole).Single();

        await Assert.That(finding.Severity).IsNull();
        await Assert.That(finding.Message).IsEqualTo("piece stands whole fails house:h: 1 of its 2 blocks missing: 1 left as air, at most 0. 1 block round (1, 1). No cause found. No suggestion.");
        await Assert.That(finding.SubjectIds).IsEquivalentTo(new[] { "house:h#0" });
    }

    [Test]
    public async Task A_boulder_lacking_a_block_is_named_and_pieces_standing_whole_say_nothing()
    {
        await Assert.That(Of(Stamped(), LossCriteria.PieceStandsWhole)).IsEmpty();
        await Assert.That(Of(Stamped((9, 8, 9)), LossCriteria.PieceStandsWhole).Single().SubjectIds).IsEquivalentTo(new[] { "boulder:r#0" });
    }

    [Test]
    public async Task An_object_lacking_one_block_is_a_complaint_that_names_who_holds_it()
    {
        var built = Object(new PieceId(PieceKinds.Object, "cart", 0), new PieceId(PieceKinds.Boulder, "rock", 0));

        var finding = Of(built, LossCriteria.ObjectStandsWhole).Single();

        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Message).Contains("1 of its 2 blocks missing: 1 held by boulder:rock");
        await Assert.That(finding.SubjectIds).IsEquivalentTo(new[] { "object:cart#0" });
    }

    [Test]
    public async Task What_the_platform_of_the_observer_takes_from_an_object_is_not_counted()
    {
        var built = Object(new PieceId(PieceKinds.Object, "cart", 0), new PieceId(PieceKinds.Observer, "observer", 0));

        await Assert.That(Of(built, LossCriteria.ObjectStandsWhole)).IsEmpty();
    }

    [Test]
    [Arguments(5, false)]
    [Arguments(4, true)]
    public async Task The_mirror_image_of_an_object_costs_it_a_block_only_where_it_lays_another(int id, bool lost)
    {
        var built = Object(new PieceId(PieceKinds.Object, "cart", 1), new PieceId(PieceKinds.Object, "cart", 0), id);

        await Assert.That(Of(built, LossCriteria.ObjectStandsWhole).Count() == 1).IsEqualTo(lost);
    }

    // A world where a second piece holds the upper of the two blocks a thing states.
    private static BuiltWorld Object(PieceId piece, PieceId holder, int id = 4)
    {
        var world = new VoxelWorld();
        LaidBlock[] stated = [new(1, 8, 1, 5, 0), new(1, 9, 1, 5, 0)];
        foreach (var block in stated) world.SetBlock(block.X, block.Y, block.Z, block.Id, block.Data);
        world.SetBlock(1, 9, 1, id);
        var record = new WorldProvenance();
        Commit.Write(world, record, BuildOperations.Place, holder, [(null, [new LaidBlock(1, 9, 1, id, 0)])]);
        var dressing = new DressingPlacement(Stamped: [new StatedPiece(piece, stated, [PieceKinds.Observer])]);
        return new BuiltWorld(world, 0, 8, 0, Standing.Stated(new MapIntent()), record, RoomShells.BuiltIn, Dressing: dressing);
    }
}
