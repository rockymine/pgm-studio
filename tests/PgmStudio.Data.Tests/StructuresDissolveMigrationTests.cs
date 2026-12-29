using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>Migration 163 lifts a stored intent's structures to lists of their own and turns a chest's facing word into degrees.</summary>
[NotInParallel("data-db")]
public sealed class StructuresDissolveMigrationTests
{
    [Test]
    [Arguments("""{"teams":[],"structures":{"walls":[{"topY":9}],"chests":[{"x":1,"z":2,"facing":"east"},{"x":3,"z":4,"facing":""}]}}""",
        """{"teams":[],"walls":[{"topY":9}],"chests":[{"x":1,"z":2,"turn":90},{"x":3,"z":4,"turn":180}]}""")]
    [Arguments("""{"structures":{"chests":[{"x":1,"z":2,"facing":"north"},{"x":3,"z":4}]},"spawns":[]}""",
        """{"chests":[{"x":1,"z":2,"turn":0},{"turn":180,"x":3,"z":4}],"spawns":[]}""")]
    [Arguments("""{"teams":[],"structures":null}""", """{"teams":[]}""")]
    [Arguments("""{"teams":[],"spawns":[{"yaw":90}]}""", """{"teams":[],"spawns":[{"yaw":90}]}""")]
    public async Task A_stored_intent_states_its_lists_and_turns(string stored, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 162);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 163);
            await using (var db = TestDb.Connect()) await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
