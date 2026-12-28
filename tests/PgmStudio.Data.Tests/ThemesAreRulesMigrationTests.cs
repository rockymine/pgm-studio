using System.Text.Json.Nodes;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>What migration 159 makes of the themes of a stored document and of the library.</summary>
[NotInParallel]
public sealed class ThemesAreRulesMigrationTests
{
    private const string Near = """{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}""";

    [Test]
    public async Task The_four_parts_become_four_rules_in_the_order_they_cover_each_other()
    {
        var paint = (await Carried("""{"themes":{"a":{"fill":{"kind":"solid","id":3},"wall":{"kind":"solid","id":24},"surface":{"material":{"kind":"solid","id":2},"depth":2},"rim":{"material":{"kind":"solid","id":98},"depth":1}}}}"""))["themes"]!["a"]!["paint"]!.AsArray();

        await Assert.That(string.Join(" ", paint.Select(rule => $"{rule!["id"]}:{rule["material"]!["id"]}"))).IsEqualTo("fill:3 wall:24 surface:2 rim:98");
        await Assert.That(paint[0]!["masks"]).IsNull();
        await Assert.That(paint[1]!["masks"]!.ToJsonString()).IsEqualTo("""[{"kind":"blocks","blocks":["air"],"side":"beside"}]""");
        await Assert.That(paint[2]!["masks"]!.ToJsonString()).IsEqualTo($$"""[{"kind":"depth","to":2},{{Near[..^1]}},"not":true}]""");
        await Assert.That(paint[3]!["masks"]!.ToJsonString()).IsEqualTo($$"""[{"kind":"depth","to":1},{{Near}}]""");
    }

    [Test]
    [Arguments("""{"wallEnabled":false}""", "fill surface rim")]
    [Arguments("""{"rim":{"enabled":false},"surface":{"enabled":false}}""", "fill wall")]
    [Arguments("""{"surface":{"soil":[{"below":25,"depth":3},{"below":40,"depth":2},{"below":60,"depth":0}]}}""", "fill wall surface surface-2 rim")]
    [Arguments("""{"bedrock":{"relative":true,"value":12}}""", "fill wall surface rim bedrock")]
    [Arguments("""{"bedrock":{"relative":false,"value":1}}""", "fill wall surface rim")]
    [Arguments("{}", "fill wall surface rim")]
    public async Task Settings_of_a_theme_decide_which_rules_it_has(string theme, string rules) =>
        await Assert.That(Ids((await Carried($$$"""{"themes":{"a":{{{theme}}} } }"""))["themes"]!["a"])).IsEqualTo(rules);

    [Test]
    public async Task The_edges_that_only_the_void_makes_ask_for_the_void()
    {
        var paint = (await Carried("""{"themes":{"a":{"rimEdges":"void","wallOnTerrainFaces":false}}}"""))["themes"]!["a"]!["paint"]!;

        foreach (var (rule, mask) in new[] { (1, 0), (2, 1), (3, 1) })
            await Assert.That((string?)paint[rule]!["masks"]![mask]!["of"]).IsEqualTo("void");
    }

    [Test]
    public async Task A_theme_that_left_the_edges_to_its_ground_holds_the_rules_of_the_ground_there()
    {
        var themes = (await Carried("""{"mapTheme":"land","themes":{"road":{"edgesFromGround":true,"fill":{"kind":"solid","id":5},"wallEnabled":false},"land":{"wall":{"kind":"solid","id":24},"bedrock":{"relative":false,"value":4}}}}"""))["themes"]!;

        await Assert.That(Ids(themes["road"])).IsEqualTo("fill wall surface rim bedrock");
        await Assert.That((int)themes["road"]!["paint"]![0]!["material"]!["id"]!).IsEqualTo(5);
        await Assert.That((int)themes["road"]!["paint"]![1]!["material"]!["id"]!).IsEqualTo(24);
    }

    [Test]
    [Arguments("""{"layers":[],""", 1)]
    [Arguments("{", 24)]
    public async Task Without_a_map_theme_a_layout_lies_on_the_default_ground_and_a_refinement_on_its_first_theme(string opening, int wall)
    {
        var themes = (await Carried(opening + "\"themes\"" + """:{"land":{"wall":{"kind":"solid","id":24}},"road":{"edgesFromGround":true,"wall":{"kind":"solid","id":5}}}}"""))["themes"]!;

        await Assert.That((int)themes["road"]!["paint"]![1]!["material"]!["id"]!).IsEqualTo(wall);
    }

    [Test]
    [Arguments("""{"themes":null}""")]
    [Arguments("""{"themes":{"a":null,"b":"grass","c":{"paint":[]}}}""")]
    [Arguments("""{"themes":{"a":{"library":"meadow"}}}""")]
    [Arguments("""{"paint":[]}""")]
    [Arguments("\"themes\"")]
    [Arguments("not json \"themes\"")]
    public async Task A_document_without_a_theme_of_four_parts_is_left_as_it_was(string stored) =>
        await Assert.That(await Said("sketch_layout_json", stored)).IsEqualTo(stored);

    [Test]
    public async Task A_theme_of_the_library_becomes_rules_and_a_changed_copy_of_it_is_stated_whole()
    {
        var refinement = JsonNode.Parse(await Said("refinement_json", """{"mapTheme":"b","themes":{"c":{"edgesFromGround":true},"a":{"library":"DUNES","row":7,"hash":"x","wall":{"kind":"solid","id":24}},"b":{"library":"dunes"}}}""",
            db => db.Execute("INSERT INTO style (id, name, kind, params_json, created_at) VALUES (4, 'sand', 'noise', '{\"kind\":\"noise\",\"seed\":1}', NOW()); "
                + "INSERT INTO theme (id, name, bedrock_relative, bedrock_value, rim_edges, wall_on_terrain_faces, created_at) VALUES (7, 'dunes', 0, 1, 'drop', 1, NOW()); "
                + "INSERT INTO theme_bucket (theme_id, bucket, style_id, depth, enabled) VALUES (7, 'surface', 4, 2, 1); "
                + "INSERT INTO theme_bucket (theme_id, bucket, block_id, depth, enabled) VALUES (7, 'fill', 12, 0, 1), (7, 'rim', 1, 1, 0)"),
            async db =>
            {
                var rules = JsonNode.Parse(db.Execute<string>("SELECT rules FROM theme WHERE id = 7"))!.AsArray();
                await Assert.That(string.Join(" ", rules.Select(rule => rule!["id"]))).IsEqualTo("fill wall surface");
                await Assert.That((string?)rules[2]!["material"]!["kind"]).IsEqualTo("noise");
                await Assert.That((int)rules[0]!["material"]!["id"]!).IsEqualTo(12);
            }))!["themes"]!;

        await Assert.That(Ids(refinement["a"])).IsEqualTo("fill wall surface");
        await Assert.That(Ids(refinement["c"])).IsEqualTo("fill wall surface");
        await Assert.That((int)refinement["a"]!["paint"]![1]!["material"]!["id"]!).IsEqualTo(24);
        await Assert.That(refinement["b"]!.ToJsonString()).IsEqualTo("""{"library":"dunes"}""");
    }

    private static string Ids(JsonNode? theme) => string.Join(" ", theme!["paint"]!.AsArray().Select(rule => rule!["id"]));

    private static async Task<JsonNode> Carried(string stored) => JsonNode.Parse(await Said("sketch_layout_json", stored))!;

    private static async Task<string> Said(string kind, string stored, Action<DataConnection>? before = null, Func<DataConnection, Task>? after = null)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 158);
        try
        {
            long artifact;
            await using (var db = TestDb.Connect())
            {
                before?.Invoke(db);
                artifact = StoredDocumentRows.Artifact(db, "board", kind, stored);
            }
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 159);
            await using (var db = TestDb.Connect())
            {
                if (after is not null) await after(db);
                return StoredDocumentRows.Data(db, artifact);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
