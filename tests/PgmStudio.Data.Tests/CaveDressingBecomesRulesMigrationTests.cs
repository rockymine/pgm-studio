using System.Text.Json.Nodes;
using PgmStudio.Migrations;
using TUnit.Assertions.Enums;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0157</c> writes the dressing of every dressed cave as paint rules before the stated ones.</summary>
[NotInParallel]
public sealed class CaveDressingBecomesRulesMigrationTests
{
    private const string Chamber = """{"id":"den","op":"chamber","mask":{"areas":[]}}""";

    [Test]
    public async Task A_dressed_cave_gets_the_six_rules_of_every_cave_before_the_stated_ones()
    {
        var layout = await Carried($$"""{"paint":[{"id":"soil"}],"modifiers":[{{Chamber}},{"id":"way","op":"tunnel","dress":true}]}""");

        await Assert.That(Ids(layout)).IsEquivalentTo(
            ["cave-ore", "cave-floor", "cave-mushrooms", "cave-stones", "cave-tips", "cave-short-tips", "soil"], CollectionOrdering.Matching);
        await Assert.That(layout["modifiers"]!.ToJsonString()).IsEqualTo($$"""[{{Chamber}},{"id":"way","op":"tunnel"}]""");
        await Assert.That(Named(layout, "cave-floor")).IsEquivalentTo(["carve"]);
        await Assert.That(Named(layout, "cave-tips")).IsEquivalentTo(["carve", "cave-stones"]);
    }

    [Test]
    public async Task A_bare_cave_loses_the_field_and_gets_no_rule()
    {
        var layout = await Carried("""{"modifiers":[{"id":"den","op":"shaft","dress":false}]}""");

        await Assert.That(layout["paint"]).IsNull();
        await Assert.That(layout["modifiers"]!.ToJsonString()).IsEqualTo("""[{"id":"den","op":"shaft"}]""");
    }

    [Test]
    public async Task Where_one_cave_is_bare_the_rules_name_the_dressed_ones()
    {
        var layout = await Carried($$"""
            {"paint":[{"id":"den-floor"}],"modifiers":[{{Chamber}},{"id":"pit","op":"shaft","dress":false},{"op":"tunnel"}]}
            """);

        await Assert.That(Ids(layout).Count()).IsEqualTo(13);
        await Assert.That(Ids(layout).Distinct().Count()).IsEqualTo(13);
        await Assert.That(Named(layout, "den-floor-2")).IsEquivalentTo(["den"]);
        await Assert.That(Named(layout, "cave-1-floor")).IsEquivalentTo(["cave-1"]);
        await Assert.That((string?)layout["modifiers"]![2]!["id"]).IsEqualTo("cave-1");
    }

    [Test]
    [Arguments("\"grass\"")]
    [Arguments("7")]
    [Arguments("null")]
    public async Task A_dressing_that_is_no_object_does_not_stop_the_step(string dressing)
    {
        var layout = await Carried($$"""{"dressing":{{dressing}},"modifiers":[{{Chamber}}]}""");

        await Assert.That(Ids(layout).Count()).IsEqualTo(6);
    }

    [Test]
    public async Task A_map_without_a_cave_is_left_as_it_is()
    {
        const string stored = """{"modifiers":[{"id":"hill","op":"level"}]}""";
        var layout = await Carried(stored);

        await Assert.That(layout.ToJsonString()).IsEqualTo(stored);
    }

    private static IEnumerable<string> Ids(JsonNode layout) => layout["paint"]!.AsArray().Select(rule => (string)rule!["id"]!);

    private static List<string> Named(JsonNode layout, string id) =>
        [.. layout["paint"]!.AsArray().Single(rule => (string)rule!["id"]! == id)!["masks"]!.AsArray()
            .Select(mask => (string?)mask!["of"]).OfType<string>().Where(of => of != "ground").Distinct()];

    private static async Task<JsonNode> Carried(string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 156);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 157);
            await using (var db = TestDb.Connect()) return JsonNode.Parse(StoredDocumentRows.Data(db, artifactId))!;
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
