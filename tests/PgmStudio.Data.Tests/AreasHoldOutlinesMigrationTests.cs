using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0130</c> writes the points of every stored ground cover, pool and basin as its outline, and leaves a channel's and a stroke's.</summary>
[NotInParallel]
public sealed class AreasHoldOutlinesMigrationTests
{
    private const string Old = """
        {"styles":{},"props":[{"kind":"flora","id":"d1","points":[[0,0],[4.5,0],[4,4]],"spec":{"coverage":0.4}},{"points":[[1,1],[9,1],[9,9]],"id":"pond","shape":"Pool","kind":"fluid","radius":3},{"kind":"fluid","id":"wash","shape":"basin","level":9,"points":[[0,0],[8,0],[8,8]]},{"kind":"fluid","id":"beck","shape":"channel","points":[[0,0],[8,0]]},{"kind":"fluid","id":"burn","points":[[0,0],[8,0]]},{"kind":"stroke","id":"road","points":[[0,0],[8,0]]},{"kind":"flora","id":"later"}]}
        """;

    private const string New = """
        {"styles":{},"props":[{"kind":"flora","id":"d1","outline":{"type":"polygon","vertices":[[0,0],[4.5,0],[4,4]]},"spec":{"coverage":0.4}},{"outline":{"type":"polygon","vertices":[[1,1],[9,1],[9,9]]},"id":"pond","shape":"Pool","kind":"fluid","radius":3},{"kind":"fluid","id":"wash","shape":"basin","level":9,"outline":{"type":"polygon","vertices":[[0,0],[8,0],[8,8]]}},{"kind":"fluid","id":"beck","shape":"channel","points":[[0,0],[8,0]]},{"kind":"fluid","id":"burn","points":[[0,0],[8,0]]},{"kind":"stroke","id":"road","points":[[0,0],[8,0]]},{"kind":"flora","id":"later"}]}
        """;

    private const string Refined = "{\"dressing\":" + Old + ",\"outlines\":{\"later\":{\"at\":[0,0],\"radius\":3}}}";

    private const string RefinedNew = "{\"dressing\":" + New + ",\"outlines\":{\"later\":{\"at\":[0,0],\"radius\":3}}}";

    [Test]
    [Arguments("refinement_json", Refined, RefinedNew)]
    [Arguments("sketch_layout_json", Refined, RefinedNew)]
    public async Task Areas_state_outlines_and_a_second_run_changes_nothing(string kind, string stored, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 129);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);

            for (var run = 0; run < 2; run++)
            {
                SchemaMigrator.MigrateUp(TestDb.ConnectionString, 130);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
                SchemaMigrator.MigrateDown(TestDb.ConnectionString, 129);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
