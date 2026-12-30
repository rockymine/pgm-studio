using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>Migration 168 renames a stored piece's room to for.</summary>
[NotInParallel("data-db")]
public sealed class PiecesNameWhatTheyStandForMigrationTests
{
    private const string Stored = """{"rooms":{"a":1},"dressing":{"pieces":[{"kind":"house","id":"h","room":"wool-red"},{"kind":"tree","id":"t"}]}}""";

    private const string Carried = """{"rooms":{"a":1},"dressing":{"pieces":[{"kind":"house","id":"h","for":"wool-red"},{"kind":"tree","id":"t"}]}}""";

    [Test]
    public async Task A_stored_piece_names_its_room_as_what_it_stands_for()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 165);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 168);
            await using (var db = TestDb.Connect()) await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(Carried);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
