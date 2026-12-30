using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0171</c> renames the outline type of all ground in every stored mask area and leaves every other
/// word as it was.</summary>
[NotInParallel]
public sealed class MapOutlinesMigrationTests
{
    private const string Layout = """
        {"modifiers":[{"id":"board","op":"noise","mask":{"areas":[{"type":"board"},{"type":"ellipse","radius":4}]}}]}
        """;

    private const string Carried = """
        {"modifiers":[{"id":"board","op":"noise","mask":{"areas":[{"type":"map"},{"type":"ellipse","radius":4}]}}]}
        """;

    [Test]
    public async Task Each_mask_area_of_all_ground_is_renamed_in_kept_and_recorded_documents()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 170);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
            {
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Layout);
                StoredDocumentRows.Record(db, "board", "sketch_layout_json", Layout);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 171);
            await using (var db = TestDb.Connect())
            {
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(Carried);
                var kept = db.Execute<string>("SELECT blob_hash FROM map_change_document");
                await Assert.That(StoredDocumentRows.Blob(db, kept)).IsEqualTo(Carried);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
