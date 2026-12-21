using PgmStudio.Geom;
using System.Text.Json;
using PgmStudio.Domain;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>
/// Where the intent's areas, lanes, walls and doors meet the ground the sketch builds. The fixture is a team
/// island fanned rot_180 across a 30-block strait, with a quay drawn beside it 30 blocks wide and 20 deep: the
/// compiled board breaks what its plan breaks, and each test draws one thing wrong onto it.
/// </summary>
public sealed class SketchSeamCheckTests
{
    // A spawn room 20 by 10 blocks on the north shore with a wool beside the spawn, and a build zone
    // across the 30-block strait to its rot_180 image.
    private static readonly PgmStudio.Tests.TestBoard Banded = new PgmStudio.Tests.TestBoard()
        .Land(-10, -25, 10, -15, 9)
        .Spawn(new Rectangle(-10, -25, 10, -15), new Pt(0, 9, -20), 0, Side.South)
        .Wool(new Rectangle(-10, -25, 10, -15), new Pt(-5, 9, -20))
        .Build(new Rectangle(-10, -15, 10, 15));

    private const string Quay = """
    {"id":"quay","type":"rectangle","operation":"add","min_x":30,"min_z":-10,"max_x":60,"max_z":10,"height":8}
    """;

    private static (string Layout, MapIntent Intent) Compiled(params string[] shapes)
    {
        var (layout, intent) = (Banded.Layout(), Banded.Intent());
        var node = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(layout, SketchLayout.Json))!;
        foreach (var shape in shapes.Prepend(Quay))
            node["layers"]![0]!["layout"]!["shapes"]!.AsArray().Add(System.Text.Json.Nodes.JsonNode.Parse(shape));
        return (node.ToJsonString(), intent);
    }

    // Ground drawn against one side of the room at a height: the room stands at 9.
    private static string Apron(double minZ, double maxZ, int height) =>
        $$"""{"id":"apron-{{minZ}}","type":"rectangle","operation":"add","min_x":-10,"min_z":{{minZ}},"max_x":10,"max_z":{{maxZ}},"height":{{height}}}""";

    private static List<Finding> Check(Func<MapIntent, MapIntent> change, params string[] shapes)
    {
        var (layout, intent) = Compiled(shapes);
        return [.. SketchSeamCheck.Check(layout, change(intent), SketchLayout.Parse(layout)?.Setup?.Board)];
    }

    private static MapIntent WithArea(MapIntent intent, params PieceArea[] areas) =>
        intent with { Build = (intent.Build ?? new BuildIntent()) with { Areas = [.. intent.Build?.Areas ?? [], .. areas] } };

    private static MapIntent WithWall(MapIntent intent, int x1, int z1, int x2, int z2) =>
        intent with { Structures = (intent.Structures ?? new StructureIntent()) with { Walls = [new WallStructure([[x1, z1], [x2, z2]], 12, Id: "wall")] } };

    // The rules the seam check raises, each under the id the plan raises it by.
    private static readonly HashSet<string> Seams =
    [
        LayoutRules.CorridorWidth, LayoutRules.ZoneTouchesSpawn, LayoutRules.StitchedZones,
        LayoutRules.WaterLaneOverGround,
        LayoutRules.ApproachWallEdgeLength, LayoutRules.SpawnDoorGround, LayoutRules.ApproachWallStandoff,
        LayoutRules.SpawnExitStep, LayoutRules.UnwalkableStep,
    ];


    [Test]
    public async Task A_region_narrower_than_a_corridor_is_named_with_its_width()
    {
        var finding = Check(intent => WithArea(intent, PieceArea.Rectangle(30, -40, 35, -20, "narrow")))
            .Single(finding => finding.Rule == LayoutRules.CorridorWidth);

        await Assert.That(finding.Message).Contains("'narrow' is 5 blocks across its shorter side");
    }

    [Test]
    public async Task A_region_against_a_spawns_region_touches_it_and_one_a_corner_away_does_not()
    {
        var against = Check(intent => WithArea(intent, PieceArea.Rectangle(10, -25, 20, -15, "against")));
        var corner = Check(intent => WithArea(intent, PieceArea.Rectangle(10, -40, 20, -25, "corner")));

        await Assert.That(against.Where(finding => finding.Rule == LayoutRules.ZoneTouchesSpawn).SelectMany(finding => finding.Subjects!))
            .Contains("against");
        await Assert.That(corner.Where(finding => finding.Rule == LayoutRules.ZoneTouchesSpawn).SelectMany(finding => finding.Subjects!))
            .DoesNotContain("corner");
    }

    [Test]
    public async Task Two_regions_that_fill_one_rectangle_are_stitched_and_an_l_is_not()
    {
        var stitched = Check(intent => WithArea(intent, PieceArea.Rectangle(30, 20, 40, 30, "left"), PieceArea.Rectangle(40, 20, 50, 30, "right")));
        var ell = Check(intent => WithArea(intent, PieceArea.Rectangle(30, 20, 40, 40, "left"), PieceArea.Rectangle(40, 20, 50, 30, "right")));

        await Assert.That(stitched.Single(finding => finding.Rule == LayoutRules.StitchedZones).Message).Contains("'left' and 'right'");
        await Assert.That(ell.Select(finding => finding.Rule)).DoesNotContain(LayoutRules.StitchedZones);
    }

    [Test]
    public async Task A_lane_over_the_quay_overlaps_ground_and_one_over_the_void_does_not()
    {
        MapIntent Lane(MapIntent intent, double minX) =>
            intent with { WaterLanes = new WaterLaneIntent { Rects = [PieceArea.Rectangle(minX, -5, minX + 10, 5, "lane")] } };

        await Assert.That(Check(intent => Lane(intent, 35)).Select(finding => finding.Rule)).Contains(LayoutRules.WaterLaneOverGround);
        await Assert.That(Check(intent => Lane(intent, 65)).Select(finding => finding.Rule)).DoesNotContain(LayoutRules.WaterLaneOverGround);
    }

    [Test]
    public async Task Ground_beside_the_quay_three_blocks_up_is_an_unwalkable_step_and_one_block_up_is_not()
    {
        string Ledge(int height) =>
            $$"""{"id":"ledge","type":"rectangle","operation":"add","min_x":60,"min_z":-10,"max_x":70,"max_z":10,"height":{{height}}}""";

        var steep = Check(intent => intent, Ledge(11)).Single(finding => finding.Rule == LayoutRules.UnwalkableStep);

        await Assert.That(steep.Message).Contains("'ledge' and 'quay' step up to 3 blocks");
        await Assert.That(Check(intent => intent, Ledge(9)).Select(finding => finding.Rule)).DoesNotContain(LayoutRules.UnwalkableStep);
    }

    [Test]
    public async Task A_wall_across_the_whole_quay_bars_its_depth()
    {
        var rules = Check(intent => WithWall(intent, 40, -15, 40, 15)).Select(finding => finding.Rule).ToList();

        await Assert.That(rules).DoesNotContain(LayoutRules.ApproachWallEdgeLength)
            .Because("the line is longer than the ground it crosses, and the mouth is the ground's depth");
    }

    [Test]
    public async Task A_wall_ending_inside_the_quay_bars_too_short_a_mouth()
    {
        var findings = Check(intent => WithWall(intent, 40, -3, 40, 3));

        await Assert.That(findings.Single(finding => finding.Rule == LayoutRules.ApproachWallEdgeLength).Message)
            .Contains("6 blocks across, less than 10 blocks");
    }

    [Test]
    public async Task A_spawn_whose_door_opens_on_the_void_has_void_at_its_door()
    {
        var findings = Check(intent => intent with
        {
            Spawns = [.. intent.Spawns.Select(spawn => spawn.Stamp.Image == 0 ? spawn with { Doors = [new StatedDoor("north")] } : spawn)],
        });

        await Assert.That(findings.Single(finding => finding.Rule == LayoutRules.SpawnDoorGround).Message)
            .Contains("bare void 0 blocks from its north door");
    }

    [Test]
    public async Task Ground_ahead_of_the_door_stepping_two_blocks_is_a_step_and_one_block_is_not()
    {
        var steep = Check(intent => intent, Apron(-15, -5, 12));
        var gentle = Check(intent => intent, Apron(-15, -5, 10));

        await Assert.That(steep.Single(finding => finding.Rule == LayoutRules.SpawnExitStep).Measured!.Value).IsEqualTo(3);
        await Assert.That(gentle.Select(finding => finding.Rule)).DoesNotContain(LayoutRules.SpawnExitStep);
    }

    [Test]
    public async Task A_step_behind_the_spawn_is_not_its_exit()
    {
        var behind = Check(intent => intent, Apron(-35, -25, 14));

        await Assert.That(behind.Select(finding => finding.Rule)).DoesNotContain(LayoutRules.SpawnExitStep)
            .Because("the ground lies behind the spawn's south door");
    }

    [Test]
    public async Task A_wall_crowding_the_entrance_is_a_standoff_and_one_seated_or_farther_out_is_not()
    {
        var near = Check(intent => WithWall(intent, -10, -10, 10, -10), Apron(-15, 5, 9));
        var seated = Check(intent => WithWall(intent, -10, 0, 10, 0), Apron(-15, 12, 9));
        var farther = Check(intent => WithWall(intent, -10, 10, 10, 10), Apron(-15, 12, 9));

        await Assert.That(near.Single(finding => finding.Rule == LayoutRules.ApproachWallStandoff).Message)
            .Contains("stands 5 blocks from the entrance");
        await Assert.That(seated.Select(finding => finding.Rule)).DoesNotContain(LayoutRules.ApproachWallStandoff);
        await Assert.That(farther.Select(finding => finding.Rule)).DoesNotContain(LayoutRules.ApproachWallStandoff)
            .Because("a wool takes a wall per approach, and one 25 blocks out guards its own");
    }
}
