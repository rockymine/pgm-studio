using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0129</c> writes a stored place's shape and points as its outline, whatever stands between them, and no other shape or points of a document.</summary>
[NotInParallel]
public sealed class PlacesHoldOutlinesMigrationTests
{
    private const string Places = """
        {"area":[0,0,9,9],"places":[{"id":"yard","name":"Yard","shape":"rectangle","points":[[9.5,0],[0,12]],"holds":"spawn-red"},{"id":"road","points":[[0,0,30],[6,12,31.5]],"kind":"road","shape":"polyline"},{"id":"flat","shape":"polygon","kind":"flat","floor":4,"points":[[0,0],[4,0],[4,4]]},{"id":"mark","name":"Mark","shape":"point","points":[[0.5,30.5,2]]}],"verdict":"approved"}
        """;

    private const string Carried = """
        {"area":[0,0,9,9],"places":[{"id":"yard","name":"Yard","outline":{"type":"rectangle","min_x":0,"min_z":0,"max_x":9.5,"max_z":12},"holds":"spawn-red"},{"id":"road","outline":{"type":"polyline","vertices":[[0,0,30],[6,12,31.5]],"radius":2},"kind":"road"},{"id":"flat","kind":"flat","floor":4,"outline":{"type":"polygon","vertices":[[0,0],[4,0],[4,4]]}},{"id":"mark","name":"Mark","outline":{"type":"point","vertices":[[0.5,30.5,2]]},"reach":2}],"verdict":"approved"}
        """;

    private const string Layout = """
        {"dressing":{"props":[{"id":"pond","kind":"fluid","shape":"basin","points":[[0,0],[4,0],[4,4]]}]},"note":"places","paint":[{"near":{"place":"yard"}}]}
        """;

    [Test]
    [Arguments("map_places_json", Places, Carried)]
    [Arguments("sketch_layout_json", Layout, Layout)]
    public async Task Places_state_outlines_and_a_second_run_changes_nothing(string kind, string stored, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 128);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);

            for (var run = 0; run < 2; run++)
            {
                SchemaMigrator.MigrateUp(TestDb.ConnectionString, 129);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
                SchemaMigrator.MigrateDown(TestDb.ConnectionString, 128);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
