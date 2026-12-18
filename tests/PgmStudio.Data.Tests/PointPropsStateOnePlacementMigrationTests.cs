using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0113</c> restates each stored chest's facing as its turn and each stated chest or cloud course as its height.</summary>
[NotInParallel]
public sealed class PointPropsStateOnePlacementMigrationTests
{
    private const string Sketch = """
        {"dressing":{"props":[{"id":"a","kind":"chest","x":1,"z":2,"y":18,"facing":"west","items":[]},{"id":"b","kind":"chest","x":3,"z":4,"facing":"north"},{"id":"c","kind":"cloud","x":5,"z":6,"y":90,"form":"heap"},{"id":"t","kind":"tree","x":7,"z":8,"turn":90,"style":"oak"}]},"structures":{"chests":[{"x":0,"z":0,"facing":"east"}]}}
        """;

    private const string SketchCarried = """
        {"dressing":{"props":[{"id":"a","kind":"chest","x":1,"z":2,"height":{"at":18},"turn":270,"items":[]},{"id":"b","kind":"chest","x":3,"z":4,"turn":0},{"id":"c","kind":"cloud","x":5,"z":6,"height":{"at":90},"form":"heap"},{"id":"t","kind":"tree","x":7,"z":8,"turn":90,"style":"oak"}]},"structures":{"chests":[{"x":0,"z":0,"facing":"east"}]}}
        """;

    [Test]
    public async Task Every_chest_and_cloud_states_turn_and_height_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 112);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Sketch);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 113);

            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(SketchCarried)
                    .Because("chest and cloud props restate facing and y; a tree and an intent chest keep theirs");
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
