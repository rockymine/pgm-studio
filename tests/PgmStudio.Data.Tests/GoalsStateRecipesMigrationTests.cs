using System.Text.Json.Nodes;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>Migrations 169 and 170 carry each monument's and core's shape to a recipe of blocks, written into the layout.</summary>
[NotInParallel("data-db")]
public sealed class GoalsStateRecipesMigrationTests
{
    private const string Layout = """{"layers":[]}""";

    [Test]
    [Arguments("\"style\":\"pillar-2\"", "pillar-2", "obsidian", 2, 49, 0)]
    [Arguments("\"style\":\"cube-3\",\"materials\":\"gold block\"", "monument-3x3x3-gold-block", "gold block", 26, 41, 1)]
    [Arguments("\"style\":\"cube-4\",\"materials\":\"obsidian\"", "cube-4", "ender stone", 56, 121, 8)]
    [Arguments("\"style\":\"block\",\"size\":{\"width\":2,\"height\":3,\"depth\":4},\"materials\":\"end stone\"", "monument-2x3x4-end-stone", "end stone", 24, 121, 0)]
    [Arguments("\"style\":\"cube-3\",\"core\":{\"width\":0,\"height\":0,\"depth\":0},\"materials\":\"emerald block\"", "monument-3x3x3-emerald-block-solid", "emerald block", 27, 133, 0)]
    public async Task A_monument_names_the_recipe_it_was_built_as(string stated, string recipe, string material, int counted, int id, int bedrock)
    {
        var (intent, layout) = await Carried($$"""{"destroyables":[{"owner":"red","x":10,"z":4,{{stated}}}]}""");

        var goal = intent["destroyables"]![0]!.AsObject();
        await Assert.That(goal["recipe"]!.GetValue<string>()).IsEqualTo(recipe);
        await Assert.That(goal["materials"]!.GetValue<string>()).IsEqualTo(material);
        await Assert.That(goal.ContainsKey("style") || goal.ContainsKey("size") || goal.ContainsKey("core")).IsFalse();
        var ids = layout["dressing"]!["recipes"]![recipe]!["parts"]!.AsArray()
            .SelectMany(part => part!["blocks"]!.AsArray()).Select(row => row![3]!.GetValue<int>()).ToList();
        await Assert.That(ids.Count(block => block == id)).IsEqualTo(counted);
        await Assert.That(ids.Count(block => block == 7)).IsEqualTo(bedrock);
    }

    /// <summary>A recipe stands on the image of its authored column, so a copy of an even side states the column it
    /// stands on now.</summary>
    [Test]
    public async Task A_copy_of_an_even_side_states_the_image_of_the_authored_column()
    {
        var (intent, _) = await Carried("""
            {"symmetry":{"mode":"mirror_x","centerX":0,"centerZ":0},"destroyables":[
              {"owner":"red","x":10,"z":4,"style":"cube-4","stamp":{"unit":"m","image":0}},
              {"owner":"blue","x":-12,"z":4,"style":"cube-4","stamp":{"unit":"m","image":1}}]}
            """);

        var goals = intent["destroyables"]!.AsArray();
        await Assert.That(goals[0]!["x"]!.GetValue<int>()).IsEqualTo(10);
        await Assert.That(goals[1]!["x"]!.GetValue<int>()).IsEqualTo(-11);
    }

    [Test]
    public async Task A_monument_no_style_the_studio_knows_names_no_recipe()
    {
        var (intent, _) = await Carried("""{"destroyables":[{"owner":"red","x":1,"z":1,"style":"column-plus"}]}""");

        var goal = intent["destroyables"]![0]!.AsObject();
        await Assert.That(goal.ContainsKey("recipe")).IsFalse();
        await Assert.That(goal.ContainsKey("style")).IsFalse();
    }

    [Test]
    public async Task A_recipe_of_the_maps_own_keeps_its_name_and_the_monument_takes_a_free_one()
    {
        const string own = """{"layers":[],"dressing":{"recipes":{"pillar-2":{"kind":"blocks","parts":[{"name":"body","blocks":[[0,0,0,41,0]]}]}}}}""";
        var (intent, layout) = await Carried("""{"destroyables":[{"owner":"red","x":1,"z":1,"style":"pillar-2"}]}""", own);

        await Assert.That(intent["destroyables"]![0]!["recipe"]!.GetValue<string>()).IsEqualTo("pillar-2-2");
        var recipes = layout["dressing"]!["recipes"]!;
        await Assert.That(recipes["pillar-2"]!["parts"]![0]!["blocks"]!.AsArray().Count).IsEqualTo(1);
        await Assert.That(recipes["pillar-2-2"]!["parts"]![0]!["blocks"]!.AsArray().Count).IsEqualTo(2);
    }

    [Test]
    [Arguments("\"lava\":3,\"lavaHeight\":3", "core-5", 125, 27)]
    [Arguments("\"lava\":3,\"lavaHeight\":3,\"openTop\":true", "core-5-open", 100, 27)]
    [Arguments("\"lava\":2,\"lavaHeight\":4", "core-4x6x4", 96, 16)]
    [Arguments("\"lava\":1,\"lavaHeight\":1,\"openTop\":false", "core-3x3x3", 27, 1)]
    public async Task A_core_names_the_recipe_it_was_built_as(string stated, string recipe, int blocks, int lava)
    {
        var (intent, layout) = await Carried($$"""{"cores":[{"owner":"red","x":10,"z":4,"leak":5,{{stated}}}]}""", from: 169);

        var core = intent["cores"]![0]!.AsObject();
        await Assert.That(core["recipe"]!.GetValue<string>()).IsEqualTo(recipe);
        await Assert.That(core.ContainsKey("lava") || core.ContainsKey("lavaHeight") || core.ContainsKey("openTop")).IsFalse();
        var ids = layout["dressing"]!["recipes"]![recipe]!["parts"]!.AsArray()
            .SelectMany(part => part!["blocks"]!.AsArray()).Select(row => row![3]!.GetValue<int>()).ToList();
        await Assert.That((ids.Count, ids.Count(id => id == 11))).IsEqualTo((blocks, lava));
    }

    private static async Task<(JsonNode Intent, JsonNode Layout)> Carried(string intent, string drawn = Layout, int from = 168)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, from);
        try
        {
            long intentId, layoutId;
            await using (var db = TestDb.Connect())
            {
                intentId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", intent);
                layoutId = StoredDocumentRows.Beside(db, intentId, "sketch_layout_json", drawn);
            }
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, from + 1);
            await using (var db = TestDb.Connect())
                return (JsonNode.Parse(StoredDocumentRows.Data(db, intentId))!, JsonNode.Parse(StoredDocumentRows.Data(db, layoutId))!);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
