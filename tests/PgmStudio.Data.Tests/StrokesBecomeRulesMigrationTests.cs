using System.Text.Json.Nodes;
using PgmStudio.Geom;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0136</c> writes each stored stroke as a paint rule after the stated ones, and leaves the other props.</summary>
[NotInParallel]
public sealed class StrokesBecomeRulesMigrationTests
{
    private const string Ground = """
        "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10},
           {"id":"plaza","type":"rectangle","operation":"add","keepClear":true,"min_x":10,"min_z":-3,"max_x":16,"max_z":3,"height":10}],"groups":[]}},
         {"id":"deck","base_y":20,"layout":{"shapes":[
           {"id":"bridge","type":"rectangle","operation":"add","min_x":-20,"min_z":17,"max_x":-10,"max_z":23,"height":2}],"groups":[]}}]
        """;

    [Test]
    [Arguments("refinement_json")]
    [Arguments("sketch_layout_json")]
    public async Task Each_stroke_is_a_rule_after_the_stated_ones_and_the_other_props_stay(string kind)
    {
        var carried = await Carried(kind, """
            {"paint":[{"id":"sand","material":{"kind":"solid","id":12}},{"id":"path-1","material":{"kind":"solid","id":12}}],"dressing":{"props":[
              {"kind":"stroke","id":"road","points":[[0,0],[10,0]],"radius":2.5,"style":"solid","coverage":0.4,"claimsGround":true,"pave":{"kind":"solid","id":4},"seed":3},
              {"kind":"tree","id":"oak","x":4,"z":9,"style":"oak"},
              {"kind":"stroke","id":"track","points":[[0,20],[10,20]],"style":"Worn","coverage":0.6,"seed":5,"material":{"kind":"solid","id":1}},
              {"kind":"stroke","id":"trail","points":[[0,30],[10,30]],"style":"tapered","ends":"round","radius":1},
              {"kind":"stroke","points":[[0,35],[10,35]],"style":"stones","radius":1,"ends":"round","seed":8}]}}
            """);

        await Assert.That(carried["dressing"]!["props"]!.ToJsonString()).IsEqualTo("""[{"kind":"tree","id":"oak","x":4,"z":9,"style":"oak"}]""");
        await Assert.That(carried["paint"]!.AsArray().Skip(2).Select(rule => rule!.ToJsonString())).IsEquivalentTo([
            """{"id":"road","label":"path","material":{"kind":"solid","id":4},"outline":{"type":"polyline","vertices":[[0,0],[10,0]],"radius":2.5}}""",
            """{"id":"track","material":{"kind":"solid","id":13},"outline":{"type":"polyline","vertices":[[0,20],[10,20]],"radius":3},"masks":[{"kind":"cell","seed":16,"cellSize":1,"jitter":0,"to":0.6}]}""",
            """{"id":"trail","material":{"kind":"solid","id":13},"outline":{"type":"polyline","vertices":[[0,30],[10,30]],"radius":1,"ends":"tapered"}}""",
            """{"id":"path-2","material":{"kind":"solid","id":13},"outline":{"type":"polyline","vertices":[[0,35],[10,35]],"radius":1,"ends":"round"},"masks":[{"kind":"voronoi","seed":8,"cellSize":3,"from":0.9}]}""",
        ], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_stroke_that_wandered_is_drawn_with_the_points_it_took_and_a_rough_one_with_its_edge()
    {
        var carried = await Carried("sketch_layout_json", """
            {"dressing":{"props":[
              {"kind":"stroke","id":"lane","points":[[0,0],[40,0]],"radius":2,"wander":4,"wanderLength":12,"seed":3},
              {"kind":"stroke","id":"ledge","points":[[0,20],[20,24],[40,20]],"radius":3,"style":"rough","seed":3}]}}
            """);

        var (lane, ledge) = (Vertices(carried, 0), Vertices(carried, 1));
        await Assert.That(lane.Max(point => Math.Abs(point[1]))).IsBetween(1.5, 4.5);
        await Assert.That(lane.Count).IsBetween(4, 30);
        await Assert.That((string)carried["paint"]![1]!["outline"]!["type"]!).IsEqualTo("polygon");
        var cells = Shape.Polygon(ledge).Cells().ToList();
        await Assert.That(cells.Min(cell => cell.X)).IsBetween(-1, 1);
        await Assert.That(cells.GroupBy(cell => cell.X).Select(row => row.Count()).Distinct().Count()).IsGreaterThan(2).Because("its edge runs in and out");
    }

    [Test]
    public async Task A_stroke_leaves_out_water_and_kept_ground_and_runs_under_a_deck()
    {
        var carried = await Carried("sketch_layout_json", $$$"""
            { {{{Ground}}},"dressing":{"props":[{"kind":"fluid","id":"canal"},
              {"kind":"stroke","id":"road","points":[[0,0],[30,0]],"radius":2},
              {"kind":"stroke","id":"under","layer":"ground","points":[[-30,20],[0,20]],"radius":2},
              {"kind":"stroke","id":"over","points":[[-30,20],[0,20]],"radius":2}]}}
            """);

        const string dry = """{"kind":"blocks","groups":["water","lava"],"side":"above","not":true}""";
        string Masks(int rule) => carried["paint"]![rule]!["masks"]!.ToJsonString();
        await Assert.That(Masks(0)).IsEqualTo($$"""[{{dry}},{"kind":"blocks","of":"plaza","not":true}]""");
        await Assert.That(Masks(1)).IsEqualTo($$"""[{{dry}},{"kind":"blocks","blocks":["air"],"side":"above"},{"kind":"height","to":20}]""");
        await Assert.That(Masks(2)).IsEqualTo($"[{dry}]");
    }

    [Test]
    public async Task A_stroke_stops_at_dug_water_alone_where_a_map_has_a_basin_or_a_river_too()
    {
        var carried = await Carried("sketch_layout_json", """
            {"modifiers":[{"id":"beck","op":"river"}],"dressing":{"props":[
              {"kind":"fluid","id":"pond","shape":"pool"},
              {"kind":"stroke","id":"ford","points":[[0,0],[30,0]],"radius":2},
              {"kind":"fluid","id":"canal"},
              {"kind":"fluid","id":"bog","shape":"basin","level":9}]}}
            """);

        await Assert.That(carried["paint"]![0]!["masks"]!.AsArray().Select(mask => (string)mask!["of"]!)).IsEquivalentTo(["pond", "canal"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_stroke_of_a_refinement_minds_the_river_of_its_map()
    {
        var carried = await Carried("refinement_json", """
            {"dressing":{"props":[
              {"kind":"fluid","id":"canal"},
              {"kind":"stroke","id":"ford","points":[[0,0],[30,0]],"radius":2}]}}
            """, "{}", """{"modifiers":[{"id":"beck","op":"river"}]}""");

        await Assert.That((string)carried["paint"]![0]!["masks"]![0]!["of"]!).IsEqualTo("canal");
    }

    [Test]
    public async Task A_stroke_between_two_storeys_is_held_from_both_as_far_from_its_own_ground_as_they_leave()
    {
        var carried = await Carried("sketch_layout_json", """
            {"layers":[{"id":"hall","base_y":0,"layout":{"shapes":[{"id":"floor","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":3}],"groups":[]}},
              {"id":"ground","base_y":10,"layout":{"shapes":[{"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":4}],"groups":[]}},
              {"id":"deck","base_y":30,"layout":{"shapes":[{"id":"bridge","type":"rectangle","operation":"add","min_x":-5,"min_z":-5,"max_x":5,"max_z":5,"height":2}],"groups":[]}}],
             "dressing":{"props":[{"kind":"stroke","id":"way","layer":"ground","points":[[-10,0],[10,0]],"radius":2}]}}
            """);

        await Assert.That(carried["paint"]![0]!["masks"]![1]!.ToJsonString()).IsEqualTo("""{"kind":"height","from":3,"to":30}""");
    }

    [Test]
    [Arguments("sketch_layout_json")]
    [Arguments("refinement_json")]
    public async Task Kept_ground_on_the_other_side_of_the_map_is_left_out_by_the_symmetry_of_its_intent(string kind)
    {
        const string props = """
            "dressing":{"props":[{"kind":"stroke","id":"road","points":[[-30,0],[0,0]],"radius":2}]}
            """;
        var stored = kind == "refinement_json" ? $"{{{props}}}" : $"{{{Ground},{props}}}";

        var carried = await Carried(kind, stored, """{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0}}""", $"{{{Ground}}}");

        await Assert.That(carried["paint"]![0]!["masks"]!.ToJsonString()).IsEqualTo("""[{"kind":"blocks","of":"plaza","not":true}]""");
    }

    private static List<double[]> Vertices(JsonNode layout, int rule) =>
        [.. layout["paint"]![rule]!["outline"]!["vertices"]!.AsArray().Select(point => new[] { (double)point![0]!, (double)point[1]! })];

    private static async Task<JsonNode> Carried(string kind, string stored, string intent = "{}", string? layout = null)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 135);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
            {
                artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
                StoredDocumentRows.Beside(db, artifactId, "map_intent_json", intent);
                if (kind != "sketch_layout_json" && layout is not null) StoredDocumentRows.Beside(db, artifactId, "sketch_layout_json", layout);
            }
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 136);
            await using (var db = TestDb.Connect())
                return JsonNode.Parse(StoredDocumentRows.Data(db, artifactId))!;
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
