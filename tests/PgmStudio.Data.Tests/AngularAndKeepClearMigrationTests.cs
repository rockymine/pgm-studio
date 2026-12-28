using System.Text.Json.Nodes;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0154</c> rewrites a stored angular rock and a paint rule's <c>keepClear</c>.</summary>
[NotInParallel]
public sealed class AngularAndKeepClearMigrationTests
{
    [Test]
    public async Task An_angular_rock_becomes_a_round_one_as_rough()
    {
        var carried = JsonNode.Parse(await Carried("""
            {"dressing":{"styles":{"a":{"kind":"boulder","form":"angular"},"b":{"kind":"boulder","form":"angular","rough":{"share":0.7}}},
                         "props":[{"kind":"boulder","id":"c","form":"angular"}]}}
            """))!["dressing"]!;

        await Assert.That((string)carried["styles"]!["a"]!["form"]!).IsEqualTo("round");
        await Assert.That((double)carried["styles"]!["a"]!["rough"]!["share"]!).IsEqualTo(0.5);
        await Assert.That((double)carried["styles"]!["b"]!["rough"]!["share"]!).IsEqualTo(0.7);
        await Assert.That((string)carried["props"]![0]!["form"]!).IsEqualTo("round");
    }

    [Test]
    public async Task A_rule_that_kept_ground_open_is_named_by_a_placement_line()
    {
        var carried = JsonNode.Parse(await Carried("""
            {"layers":[],"paint":[{"id":"plaza","keepClear":true,"outline":{}},{"keepClear":true,"outline":{}},
                                  {"id":"lawn","keepClear":false,"outline":{}},{"id":"road","label":"path","keepClear":true,"outline":{}}]}
            """))!;

        await Assert.That(carried["paint"]!.AsArray().Any(rule => rule!.AsObject().ContainsKey("keepClear"))).IsFalse();
        var line = carried["dressing"]!["placement"]![0]!;
        await Assert.That(line["for"]!.AsArray().Select(word => (string)word!)).Contains("boulder");
        await Assert.That(line["masks"]!.AsArray().Select(mask => (string)mask!["of"]!))
            .IsEquivalentTo(["plaza", (string)carried["paint"]![1]!["id"]!, "road"]);
        await Assert.That(line["for"]!.AsArray().Select(word => (string)word!)).DoesNotContain("house").And.DoesNotContain("fluid").And.DoesNotContain("flora");
        await Assert.That(line["masks"]!.AsArray().All(mask => (bool)mask!["not"]!)).IsTrue();
    }

    [Test]
    [Arguments("""{"layers":[{"layout":{"shapes":[{"id":"a","keepClear":true}]}}]}""")]
    [Arguments("""{"paint":[{"id":"a"}],"dressing":null}""")]
    public async Task Any_other_document_is_left_as_it_is(string stored) =>
        await Assert.That(await Carried(stored)).IsEqualTo(stored);

    private static async Task<string> Carried(string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 153);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 154);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
