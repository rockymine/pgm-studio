using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0108</c> moves the three maxima of every stored block volume up by one, so a volume ends one past its last
/// block, and leaves every other byte as it was: an object under the same name that does not state six whole
/// bounds is not a volume. Rolls the schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class BlockVolumesEndOnePastMigrationTests
{
    private const string Intent = """
        {"cores":[{"owner":"red","box":{"minX":8,"minY":18,"minZ":18,"maxX":14,"maxY":21,"maxZ":24}}],"controlPoints":[{"id":"a","padBox":{"minX":0,"minY":5,"minZ":0,"maxX":4,"maxY":5,"maxZ":4},"captureBox":null}],"zone":{"box":{"minX":1,"maxX":2}}}
        """;

    private const string IntentCarried = """
        {"cores":[{"owner":"red","box":{"minX":8,"minY":18,"minZ":18,"maxX":15,"maxY":22,"maxZ":25}}],"controlPoints":[{"id":"a","padBox":{"minX":0,"minY":5,"minZ":0,"maxX":5,"maxY":6,"maxZ":5},"captureBox":null}],"zone":{"box":{"minX":1,"maxX":2}}}
        """;

    [Test]
    public async Task Every_stored_volume_ends_one_past_its_last_block_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 107);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "intent_json", Intent);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 108);

            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(IntentCarried)
                    .Because("a document holding two volumes moves each once");
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
