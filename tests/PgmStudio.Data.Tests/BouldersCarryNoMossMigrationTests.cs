using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0120</c> takes the moss off every stored boulder and leaves a member of the same name elsewhere.</summary>
[NotInParallel]
public sealed class BouldersCarryNoMossMigrationTests
{
    private const string Layout = """
        {"dressing":{"props":[{"kind":"boulder","id":"b","x":1,"z":2,"style":"round-4"}],"styles":{"round-4":{"kind":"boulder","form":"round","size":4,"mossy":true},"cairn-3":{"kind":"boulder","mossy":false,"form":"cairn"},"oak":{"kind":"tree","mossy":true}}}}
        """;

    private const string LayoutCarried = """
        {"dressing":{"props":[{"kind":"boulder","id":"b","x":1,"z":2,"style":"round-4"}],"styles":{"round-4":{"kind":"boulder","form":"round","size":4},"cairn-3":{"kind":"boulder","form":"cairn"},"oak":{"kind":"tree","mossy":true}}}}
        """;

    [Test]
    public async Task Every_boulder_loses_its_moss_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 119);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Layout);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 120);

            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(LayoutCarried);
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
