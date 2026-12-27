using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A modifier reaches the floor inside a hall only where its mask says <c>parts: floor</c>, and the roof
/// stays over the stated floor.</summary>
public sealed class EnclosureFloorModifierTests
{
    private const int Land = 16, Floor = 8;

    private static string Board(string modifier, string mode = "rot_180") => $$"""
    {
      "symmetry": { "mode": "{{mode}}", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "land", "type": "polygon", "operation": "add", "floor": 0, "height": {{Land}},
            "vertices": [[40, 40], [130, 40], [130, 130], [40, 130]] },
          { "id": "hall", "type": "polygon", "operation": "enclose", "floor": 0, "height": {{Floor}}, "clearance": 6,
            "vertices": [[70, 60], [90, 60], [90, 100], [70, 100]], "entries": [{ "edge": 0, "width": 5 }] }
        ],
        "groups": []
      } }]{{(modifier.Length > 0 ? $", \"modifiers\": [{modifier}]" : "")}}
    }
    """;

    private static string Level(int top, string masks)
    {
        var area = """{ "type": "rectangle", "min_x": 74, "min_z": 70, "max_x": 86, "max_z": 90 }""";
        return $$"""{ "id": "lane", "op": "level", "top": {{top}}, "inner": 1, "outer": 1, "mask": { "areas": [{{area}}] } {{masks}} }""";
    }

    private const string OnFloor = """, "masks": [{ "kind": "blocks", "of": "hall", "parts": ["floor"] }]""";

    private static Enclosure Hall(string board, int image = 0) => SketchRasterizer.Enclosures(board)[image];

    private static Dictionary<(int X, int Z), int> Tops(string board) =>
        SketchRasterizer.RasterizeColumns(board).GroupBy(run => (run.X, run.Z)).ToDictionary(cell => cell.Key, cell => cell.Max(run => run.YTop));

    [Test]
    public async Task The_record_names_the_modifier_for_the_floor_it_raised_and_lowered_on_both_copies()
    {
        var raised = Moved(Board(Level(Floor + 3, OnFloor)));
        var lowered = Moved(Board(Level(Floor - 3, OnFloor)));

        await Assert.That(raised.Courses[(80, 80)].Courses()).IsEquivalentTo([Floor, Floor + 1, Floor + 2]);
        await Assert.That(raised.Courses[(-81, -81)].Courses()).IsEquivalentTo([Floor, Floor + 1, Floor + 2]);
        await Assert.That(raised.Courses.ContainsKey((71, 61))).IsFalse();
        await Assert.That(lowered.Removed[(80, 80)].Courses()).IsEquivalentTo([Floor - 3, Floor - 2, Floor - 1]);
        await Assert.That(lowered.Courses).IsEmpty();
    }

    private static GroundMove Moved(string board) =>
        SketchRasterizer.GroundHistory(board).Single(move => move.Name == GroundMove.NameOf(PieceKinds.Modifier, "lane"));

    [Test]
    public async Task A_floor_mask_shapes_the_floor_and_moves_no_land()
    {
        var (plain, raised) = (Board(""), Board(Level(Floor + 3, OnFloor)));

        await Assert.That(Hall(raised).Floor[(80, 80)]).IsEqualTo(Floor + 3);
        await Assert.That(Hall(raised).Floor[(71, 61)]).IsEqualTo(Floor);
        await Assert.That(Hall(raised).RoofY).IsEqualTo(Hall(plain).RoofY);
        await Assert.That(Tops(raised)[(60, 80)]).IsEqualTo(Tops(plain)[(60, 80)]);
        await Assert.That(Tops(raised)[(80, 80)]).IsEqualTo(Tops(plain)[(80, 80)]);
    }

    [Test]
    public async Task A_modifier_without_the_mask_changes_nothing_inside()
    {
        var board = Board(Level(Land + 4, ""));

        await Assert.That(Hall(board).Floor.Values.Distinct()).IsEquivalentTo([Floor]);
        await Assert.That(Tops(board)[(80, 80)]).IsEqualTo(Land + 4);
    }

    [Test]
    public async Task A_dip_keeps_one_block_of_floor_and_leaves_the_land()
    {
        var board = Board(Level(-20, OnFloor));

        await Assert.That(Hall(board).Floor[(80, 80)]).IsEqualTo(1);
        await Assert.That(Tops(board)[(80, 80)]).IsEqualTo(Tops(Board(""))[(80, 80)]);
    }

    [Test]
    public async Task Both_copies_of_a_shaped_floor_are_the_same()
    {
        var enclosures = SketchRasterizer.Enclosures(Board(Level(Floor + 3, OnFloor)));

        await Assert.That(enclosures.Count).IsEqualTo(2);
        await Assert.That(enclosures[1].Floor.Values.Order()).IsEquivalentTo(enclosures[0].Floor.Values.Order());
        await Assert.That(enclosures[1].Floor[(-81, -81)]).IsEqualTo(enclosures[0].Floor[(80, 80)]);
    }

    [Test]
    public async Task A_shape_named_with_not_is_left_alone()
    {
        var left = Board(Level(Land + 4, """, "masks": [{ "kind": "blocks", "of": "hall", "not": true }]"""));

        await Assert.That(Tops(left)[(80, 80)]).IsEqualTo(Tops(Board(""))[(80, 80)]);
    }

    [Test]
    public async Task A_floor_leaving_less_than_3_blocks_under_the_roof_is_refused()
    {
        var kept = NearRoofs(Board(Level(Floor + 3, OnFloor)));
        var lifted = NearRoofs(Board(Level(Floor + 4, OnFloor)));

        await Assert.That(kept).IsEmpty();
        await Assert.That(lifted.Single().Subjects!).Contains("lane");
    }

    [Test]
    [Arguments("""{ "kind": "blocks", "of": "hall", "parts": ["roof"] }""", "parts")]
    [Arguments("""{ "kind": "blocks", "of": "land", "parts": ["floor"] }""", "of")]
    [Arguments("""{ "kind": "blocks", "of": "nobody" }""", "of")]
    [Arguments("""{ "kind": "height", "from": 3 }""", "kind")]
    [Arguments("""{ "kind": "blocks", "of": "hall", "within": 2 }""", "masks[0]")]
    public async Task A_mask_a_modifier_cannot_read_is_refused(string mask, string field)
    {
        var findings = SketchLayoutCheck.Check(Board(Level(Floor, $$""", "masks": [{{mask}}]""")));

        await Assert.That(findings.Any(finding => finding.Severity == Severity.Refusal && finding.Field?.EndsWith(field) == true)).IsTrue();
    }

    [Test]
    public async Task A_floor_dug_up_to_a_mouth_moves_nothing_outside_it()
    {
        var dug = Level(Floor - 4, OnFloor).Replace("\"min_z\": 70", "\"min_z\": 56");

        await Assert.That(Tops(Board(dug))[(80, 55)]).IsEqualTo(Tops(Board(""))[(80, 55)]);
        await Assert.That(Hall(Board(dug)).Floor[(80, 60)]).IsEqualTo(Floor);
        await Assert.That(Hall(Board(dug)).Floor[(80, 66)]).IsEqualTo(Floor - 4);
    }

    [Test]
    [Arguments("")]
    [Arguments("\"id\": \"twin\",")]
    public async Task Two_halls_without_ids_of_their_own_still_build(string id)
    {
        var second = $$"""{ {{id}} "type": "polygon", "operation": "enclose", "floor": 0, "height": 8, "clearance": 6, "vertices": [[100, 60], [110, 60], [110, 100], [100, 100]] },""";
        var twice = Board("").Replace("\"id\": \"hall\",", id).Replace("\"shapes\": [", "\"shapes\": [" + second);

        await Assert.That(SketchRasterizer.Enclosures(twice)).IsNotEmpty();
    }

    [Test]
    public async Task A_floor_near_the_roof_is_named_with_the_modifier_that_raised_it()
    {
        var dip = Level(Floor - 3, OnFloor).Replace("\"lane\"", "\"dip\"");
        var rise = Level(Floor + 5, OnFloor).Replace("\"min_z\": 70", "\"min_z\": 82").Replace("\"lane\"", "\"rise\"");

        var near = NearRoofs(Board($"{dip}, {rise}")).Single();

        await Assert.That(near.Message).Contains("modifier 'rise'");
        await Assert.That(near.Message).Contains("1 block of headroom");
    }

    [Test]
    [Arguments("""[null]""")]
    [Arguments("""[{ "kind": "blocks", "of": "hall", "parts": [null] }]""")]
    public async Task A_mask_or_a_part_that_is_null_is_refused(string masks)
    {
        var findings = SketchLayoutCheck.Check(Board(Level(Floor, $$""", "masks": {{masks}}""")));

        await Assert.That(findings.Any(finding => finding.Severity == Severity.Refusal && finding.Field?.Contains("masks[0]") == true)).IsTrue();
    }

    [Test]
    public async Task A_coast_shapes_no_floor()
    {
        var coast = Level(Floor, OnFloor).Replace("\"level\"", "\"coast\"");

        await Assert.That(SketchLayoutCheck.Check(Board(coast)).Any(finding => finding.Severity == Severity.Refusal)).IsTrue();
    }

    [Test]
    public async Task A_wool_room_on_a_hall_keeps_its_level_when_the_floor_rises()
    {
        const string room = """{ "id": "room", "type": "rectangle", "role": "woolRoom", "operation": "add", "floor": 0, "height": 8, "clearance": 5, "min_x": 90, "min_z": 76, "max_x": 96, "max_z": 84 },""";
        var board = Board(Level(Floor + 3, OnFloor).Replace("\"max_x\": 86", "\"max_x\": 90")).Replace("\"shapes\": [", "\"shapes\": [" + room);

        await Assert.That(Hall(board).Floor[(92, 80)]).IsEqualTo(Floor);
    }

    private static List<Finding> NearRoofs(string layoutJson) =>
        [.. SketchLayoutCheck.Check(layoutJson).Where(finding => finding.Rule == SketchRules.FloorNearsRoof)];
}
