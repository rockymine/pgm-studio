using System.Text;
using System.Text.Json.Nodes;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0124</c> states every block list of a stored layout as a recipe with the same blocks, takes the form
/// off a grown tree and leaves every other document byte for byte. Rolls the schema back and forward, so it runs apart from every other database test.</summary>
[NotInParallel]
public sealed class BlockListsAreRecipesMigrationTests
{
    private const string Oak = """{"kind":"tree","species":"oak","height":12}""";

    private const string Layout = """
        {"things":[{"id":"hulk","kind":"schematic"},{"id":"pine","kind":"tree"}],
         "dressing":{"styles":{
          "cart":{"kind":"schematic","body":[[0,0,0,5,0],[1,2,0,85,0]],"builder":"carpenter"},
          "made":{"kind":"tree","form":"copied","species":"oak","height":9,"body":[[0,0,0,4,0]]},
          "cut":{"kind":"tree","form":"copied","height":4,"body":[[0,0,0,17,0],[0,1,0,17,4],[0,2,0,18,0],[0,3,0,17,0],[2,2,0,17,0]],"cut":{"world":"w","x":8,"y":1,"z":-493},"builder":"rockymine"},
          "oak":{"kind":"tree","form":"template","species":"oak","height":12}},
         "props":[
          {"kind":"schematic","id":"a","x":1,"z":1,"seed":1,"style":"cart","turn":90},
          {"kind":"tree","id":"b","x":5,"z":5,"seed":1,"style":"made"},
          {"kind":"tree","id":"c","x":9,"z":9,"seed":1,"style":"cut"},
          {"kind":"tree","id":"d","x":13,"z":9,"seed":1,"style":"oak"},
          {"kind":"schematic","id":"e","x":17,"z":9,"seed":1,"body":[[0,0,0,5,0]]},
          {"kind":"tree","id":"f","x":21,"z":9,"seed":1,"form":"Template","species":"birch"}]}}
        """;

    private const string Plain = """{"dressing":{"styles":{"oak":{"kind":"tree","species":"oak","height":12}},"props":[{"kind":"tree","id":"d","x":13,"z":9,"style":"oak"}]}}""";

    // A source naming two trees of the library, one of them cut out of a world.
    private const string Source = """{"dressing":{"styles":{"a":{"library":"Willow-1","kind":"tree","form":"copied"},"b":{"library":"oak"}},"props":[{"kind":"tree","id":"d","x":1,"z":1,"style":"a"},{"kind":"tree","id":"e","x":9,"z":1,"style":"b"}]}}""";

    [Test]
    public async Task Every_block_list_becomes_a_recipe_with_the_same_blocks()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 123);
        try
        {
            long board, plain, source;
            await using (var db = TestDb.Connect())
            {
                db.Execute("INSERT INTO tree_style (name, form, height, species, body, created_at) VALUES ('willow-1', 'copied', 1, NULL, '[[0,0,0,17,0]]', NOW()), ('oak', 'template', 9, 'oak', '[]', NOW())");
                (board, plain, source) = (Artifact(db, "board", Layout), Artifact(db, "plain", Plain), Artifact(db, "source", Source));
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 124);

            await using (var db = TestDb.Connect())
            {
                var layout = JsonNode.Parse(Read(db, board))!;
                foreach (var (style, expected) in new[]
                {
                    ("cart", """{"kind":"recipe","label":"object","builder":"carpenter","parts":[{"name":"body","blocks":[[0,0,0,5,0],[1,2,0,85,0]]}]}"""),
                    ("made", """{"kind":"recipe","label":"object","parts":[{"name":"body","blocks":[[0,0,0,4,0]]}]}"""),
                    ("cut", """{"kind":"recipe","label":"tree","builder":"rockymine","cut":{"world":"w","x":8,"y":1,"z":-493},"parts":[{"name":"foot","blocks":[[0,0,0,17,0]]},{"name":"trunk","blocks":[[0,1,0,17,4]]},{"name":"crown","blocks":[[0,2,0,18,0],[0,3,0,17,0],[2,2,0,17,0]]}]}"""),
                    ("oak", Oak),
                })
                    await Assert.That(layout["dressing"]!["styles"]![style]!.ToJsonString()).IsEqualTo(expected);

                var props = layout["dressing"]!["props"]!.AsArray();
                await Assert.That(props.Select(prop => $"{prop!["id"]} {prop["kind"]}")).IsEquivalentTo(["a recipe", "b recipe", "c recipe", "d tree", "e recipe", "f tree"]);
                await Assert.That(props[5]!.ToJsonString()).IsEqualTo("""{"kind":"tree","id":"f","x":21,"z":9,"seed":1,"species":"birch"}""");
                await Assert.That(props[0]!["turn"]!.GetValue<int>()).IsEqualTo(90);
                await Assert.That(props[4]!["parts"]!.ToJsonString()).IsEqualTo("""[{"name":"body","blocks":[[0,0,0,5,0]]}]""");
                await Assert.That(layout["things"]!.AsArray().Select(piece => $"{piece!["id"]} {piece["kind"]}")).IsEquivalentTo(["hulk object", "pine tree"]);
                await Assert.That(Read(db, plain)).IsEqualTo(Plain);
                await Assert.That(Read(db, source)).IsEqualTo(Source.Replace(",\"form\":\"copied\"", "").Replace("\"kind\":\"tree\",\"id\":\"d\"", "\"kind\":\"recipe\",\"id\":\"d\""));
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    private static long Artifact(DataConnection db, string slug, string json)
    {
        db.Execute("INSERT INTO map (slug) VALUES (@slug)", new DataParameter("slug", slug));
        db.Execute("INSERT INTO map_artifact (map_id, kind, data) VALUES (LAST_INSERT_ID(), 'sketch_layout_json', @data)",
            new DataParameter("data", Encoding.UTF8.GetBytes(json)));
        return db.Execute<long>("SELECT LAST_INSERT_ID()");
    }

    private static string Read(DataConnection db, long artifact) =>
        Encoding.UTF8.GetString(db.Execute<byte[]>($"SELECT data FROM map_artifact WHERE id = {artifact}"));
}
