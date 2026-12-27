using System.Text.Json.Nodes;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0151</c> writes the bare verge line into a stored map with plants or water.</summary>
[NotInParallel]
public sealed class MapsStateTheirBareVergeMigrationTests
{
    [Test]
    [Arguments("flora")]
    [Arguments("fluid")]
    public async Task A_map_with_plants_or_water_states_the_line(string kind)
    {
        var carried = await Carried("sketch_layout_json", $$$"""{"dressing":{"props":[{"kind":"{{{kind}}}","id":"a"}]}}""");

        var line = JsonNode.Parse(carried)!["dressing"]!["placement"]![0]!;
        await Assert.That((string)line["id"]!).IsEqualTo("bare verge");
        await Assert.That(line["masks"]!.AsArray().Select(mask => (string)mask!["of"]!))
            .IsEquivalentTo(["spawn ground", "wool ground", "wall", "chest", "ironCube", "redstoneLine"]);
        await Assert.That(line["masks"]!.AsArray().All(mask => (int)mask!["within"]! == 2 && (bool)mask["not"]!)).IsTrue();
    }

    [Test]
    [Arguments("""{"dressing":{"props":[{"kind":"tree","id":"a"}]}}""")]
    [Arguments("""{"dressing":{"props":[{"kind":"flora","id":"a"}],"placement":[{"id":"bare verge","for":["flora"]}]}}""")]
    [Arguments("""{"dressing":{"props":[{"kind":"flora","id":"a"}],"placement":"none"}}""")]
    [Arguments("""{"dressing":null,"layers":[]}""")]
    public async Task Any_other_document_is_left_as_it_is(string stored) =>
        await Assert.That(await Carried("refinement_json", stored)).IsEqualTo(stored);

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 150);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 151);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
