using System.Text.Json.Nodes;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0140</c> writes the shapes a modifier leaves alone as masks.</summary>
[NotInParallel]
public sealed class ModifiersLeaveShapesByMaskMigrationTests
{
    [Test]
    [Arguments("refinement_json")]
    [Arguments("sketch_layout_json")]
    public async Task Each_left_shape_is_a_mask_with_not_and_back_again(string kind)
    {
        const string stored = """{"modifiers":[{"id":"a","op":"mound","mask":{"areas":[],"leaves":["pad","deck"]},"rise":3}],"recipe":{"leaves":[1]}}""";
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 138);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 140);
            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(
                    """{"modifiers":[{"id":"a","op":"mound","mask":{"areas":[]},"rise":3,"masks":[{"kind":"blocks","of":"pad","not":true},{"kind":"blocks","of":"deck","not":true}]}],"recipe":{"leaves":[1]}}""");
            SchemaMigrator.MigrateDown(TestDb.ConnectionString, 138);
            await using (var db = TestDb.Connect())
                await Assert.That(JsonNode.Parse(StoredDocumentRows.Data(db, artifactId))!["modifiers"]![0]!["mask"]!["leaves"]!.ToJsonString())
                    .IsEqualTo("""["pad","deck"]""");
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    [Test]
    [Arguments("""{"layers":[{"id":"deck","shapes":[{"id":"plank"}]}],""", """["plank"]""")]
    [Arguments("""{"addLayers":[{"id":"deck","shapes":[{"id":"plank"}]}],""", """["pad","plank"]""")]
    public async Task A_name_no_shape_has_is_dropped_from_a_layout_alone(string head, string kept)
    {
        var stored = head + """ "modifiers":[{"id":"a","op":"mound","mask":{"areas":[],"leaves":["pad","plank"]}}]} """;
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 138);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 140);
            await using (var db = TestDb.Connect())
            {
                var masks = JsonNode.Parse(StoredDocumentRows.Data(db, artifactId))!["modifiers"]![0]!["masks"]!.AsArray();
                await Assert.That(new JsonArray([.. masks.Select(mask => (JsonNode)mask!["of"]!.GetValue<string>())]).ToJsonString())
                    .IsEqualTo(kept);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
