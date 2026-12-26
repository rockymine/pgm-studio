using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0133</c> writes how high a stored goal stands as a height, and leaves the rest of the goal.</summary>
[NotInParallel]
public sealed class GoalsStateHeightMigrationTests
{
    private const string Old = """
        {"float":3,"destroyables":[{"id":"a","anchor":{"x":1,"y":9,"z":2},"float":4},{"grounded":true,"anchor":{"x":0,"y":13.5,"z":0},"float":4},{"id":"c","grounded":false,"anchor":{"x":0,"y":0,"z":0},"float":2}],"cores":[{"float":6,"leak":5,"anchor":{"x":0,"y":0,"z":0}},{"anchor":{"x":0,"y":0,"z":0}},{"float":5,"height":4},{"grounded":true,"float":4,"height":4,"anchor":{"x":0,"y":7,"z":0}},{"leak":5,"height":4}]}
        """;

    private const string New = """
        {"float":3,"destroyables":[{"id":"a","anchor":{"x":1,"y":9,"z":2},"height":{"over":4}},{"height":{"at":13},"anchor":{"x":0,"y":13.5,"z":0}},{"id":"c","anchor":{"x":0,"y":0,"z":0},"height":{"over":2}}],"cores":[{"height":{"over":6},"leak":5,"anchor":{"x":0,"y":0,"z":0}},{"anchor":{"x":0,"y":0,"z":0}},{"height":{"over":5}},{"height":{"at":7},"anchor":{"x":0,"y":7,"z":0}},{"leak":5}]}
        """;

    [Test]
    public async Task Goals_state_a_height_and_a_second_run_changes_nothing()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 132);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "intent_json", Old);

            for (var run = 0; run < 2; run++)
            {
                SchemaMigrator.MigrateUp(TestDb.ConnectionString, 133);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(New);
                SchemaMigrator.MigrateDown(TestDb.ConnectionString, 132);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
