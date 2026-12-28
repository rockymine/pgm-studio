using System.Text.Json.Nodes;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0155</c> turns every stored <c>flora</c> prop into paint rules that lay its plants into the air.</summary>
[NotInParallel]
public sealed class PlantsBecomeRulesMigrationTests
{
    private const string Outline = """{"type":"polygon","vertices":[[0,0],[60,0],[60,60],[0,60]]}""";

    [Test]
    public async Task Every_kind_of_a_cover_is_a_rule_in_the_order_the_cover_tried_them()
    {
        var layout = await Carried("""
            {"paint":[{"id":"soil"}],"dressing":{"props":[{"kind":"tree","id":"oak"},{"kind":"flora","id":"meadow","seed":5,"outline":OUTLINE,
              "spec":{"coverage":0.5,"fernShare":0.2,"tallShare":0.1,"flowerShare":0.3,"deadBushShare":0.1,"cactusShare":0.05,"lilyShare":0.2,"mushroomShare":0.1,"cropShare":0.6}}]}}
            """);

        await Assert.That(Ids(layout)).IsEquivalentTo(
            ["soil", "meadow-lilies", "meadow-wheat", "meadow-mushrooms", "meadow-cacti", "meadow-cacti-2", "meadow-cacti-3", "meadow-cacti-4", "meadow-bushes-on-sand",
                "meadow-bushes-on-clay", "meadow-large-ferns", "meadow-tall-grass", "meadow-flowers", "meadow-bushes", "meadow-ferns", "meadow-grass"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(layout["dressing"]!["props"]!.AsArray().Select(prop => (string)prop!["id"]!)).IsEquivalentTo(["oak"]);
        await Assert.That(Rules(layout).Skip(1).All(rule => rule["outline"]!.ToJsonString() == Outline && Masks(rule)[0] == """{"kind":"blocks","blocks":["air"]}""")).IsTrue();
    }

    [Test]
    public async Task A_cover_that_states_no_shares_is_grass_ferns_and_flowers()
    {
        var layout = await Carried("""{"dressing":{"props":[{"kind":"flora","id":"meadow","outline":OUTLINE}]}}""");

        await Assert.That(Ids(layout)).IsEquivalentTo(["meadow-flowers", "meadow-ferns", "meadow-grass"]);
    }

    [Test]
    public async Task Cacti_grow_on_red_sand_as_well()
    {
        var layout = await Carried("""{"dressing":{"props":[{"kind":"flora","id":"m","outline":OUTLINE,"spec":{"cactusShare":0.1}}]}}""");

        await Assert.That(Masks(Rules(layout).Single(rule => (string)rule["id"]! == "m-cacti"))[1]).IsEqualTo("""{"kind":"blocks","blocks":["sand","red sand"],"side":"below"}""");
    }

    [Test]
    public async Task A_cover_at_a_point_is_a_rectangle_of_its_one_block()
    {
        var layout = await Carried("""{"dressing":{"props":[{"kind":"flora","id":"m","outline":{"type":"point","vertices":[[-3.5,7]]}}]}}""");

        await Assert.That(Rules(layout).Select(rule => rule["outline"]!.ToJsonString()).Distinct())
            .IsEquivalentTo(["""{"type":"rectangle","min_x":-4,"min_z":7,"max_x":-3,"max_z":8}"""]);
    }

    [Test]
    public async Task A_rule_keeps_off_the_houses_and_paths_the_map_has_and_off_goals_where_it_is_tall()
    {
        const string cover = """{"kind":"flora","id":"m","outline":OUTLINE,"spec":{"tallShare":0.2,"flowerShare":0}}""";
        var bare = await Carried("""{"dressing":{"props":[COVER]}}""".Replace("COVER", cover));
        var built = await Carried("""{"paint":[{"id":"road","label":"path"}],"dressing":{"props":[{"kind":"house","id":"mill"},COVER]}}""".Replace("COVER", cover));

        await Assert.That(Off(bare, "m-grass")).IsEquivalentTo(["tree"]);
        await Assert.That(Off(built, "m-grass")).IsEquivalentTo(["tree", "house", "path"]);
        await Assert.That(Off(bare, "m-tall-grass")).IsEquivalentTo(["goal", "tree"]);
    }

    [Test]
    public async Task Two_covers_of_one_name_and_a_rule_of_that_name_get_ids_of_their_own()
    {
        const string cover = """{"kind":"flora","id":"m","outline":OUTLINE,"spec":{"fernShare":0,"flowerShare":0}}""";
        var layout = await Carried("""{"paint":[{"id":"m-grass"}],"dressing":{"props":[COVER,COVER]}}""".Replace("COVER", cover));

        await Assert.That(Ids(layout)).IsEquivalentTo(["m-grass", "m-grass-2", "m-grass-3"]);
    }

    [Test]
    [Arguments("""{"dressing":{"props":[{"kind":"tree","id":"flora"}]}}""")]
    [Arguments("""{"dressing":{"props":null},"note":"flora"}""")]
    [Arguments("""{"dressing":null,"note":"flora"}""")]
    public async Task A_layout_without_a_cover_stays(string stored) => await Assert.That((await Carried(stored)).ToJsonString()).IsEqualTo(stored);

    [Test]
    [Arguments("""{"kind":"flora","id":"m"}""")]
    [Arguments("""{"kind":"flora","outline":null}""")]
    [Arguments("""{"kind":"flora","outline":{"type":"polygon","vertices":[null,[1],["a","b"],[1,2],[3,"c"]]},"spec":{"coverage":"much","flowerShare":null,"scale":0,"crops":[null]},"seed":-3}""")]
    public async Task A_cover_stated_wrongly_is_taken_out_and_the_rest_of_the_map_stays(string cover)
    {
        var layout = await Carried("""{"dressing":{"props":[null,COVER,{"kind":"tree","id":"oak"}]}}""".Replace("COVER", cover));

        await Assert.That(layout["dressing"]!["props"]!.AsArray().OfType<JsonObject>().Select(prop => (string)prop["kind"]!)).IsEquivalentTo(["tree"]);
    }

    private static IEnumerable<JsonObject> Rules(JsonNode layout) => layout["paint"]!.AsArray().OfType<JsonObject>();

    private static IEnumerable<string> Ids(JsonNode layout) => Rules(layout).Select(rule => (string)rule["id"]!);

    private static List<string> Masks(JsonObject rule) => [.. rule["masks"]!.AsArray().Select(mask => mask!.ToJsonString())];

    private static IEnumerable<string> Off(JsonNode layout, string id) =>
        Rules(layout).Single(rule => (string)rule["id"]! == id)["masks"]!.AsArray().Where(mask => mask!["of"] is not null && (bool?)mask["not"] == true).Select(mask => (string)mask!["of"]!);

    private static async Task<JsonNode> Carried(string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 153);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", stored.Replace("OUTLINE", Outline));
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 155);
            await using (var db = TestDb.Connect()) return JsonNode.Parse(StoredDocumentRows.Data(db, artifactId))!;
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
