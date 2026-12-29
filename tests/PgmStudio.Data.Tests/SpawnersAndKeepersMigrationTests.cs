using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0162</c> writes a stored spawner and shop keeper in <c>x</c>, <c>z</c>, <c>height</c> and <c>turn</c>.</summary>
[NotInParallel]
public sealed class SpawnersAndKeepersMigrationTests
{
    [Test]
    [Arguments("""{"spawners":[{"id":"mid","at":{"x":16.5,"y":12,"z":9},"delay":"5s"}]}""",
        """{"spawners":[{"id":"mid","x":16.5,"z":9,"height":{"at":12},"delay":"5s"}]}""")]
    [Arguments("""{"shops":[{"id":"m","keeper":{"name":"K","at":{"x":8,"y":15,"z":80},"yaw":90}}]}""",
        """{"shops":[{"id":"m","keeper":{"name":"K","x":8,"z":80,"height":{"at":15},"turn":90}}]}""")]
    [Arguments("""{"spawners":[{"id":"mid","at":{"x":4,"y":12.5,"z":4}}]}""", """{"spawners":[{"id":"mid","x":4,"z":4,"height":{"at":12}}]}""")]
    [Arguments("""{"shops":[{"id":"m","keeper":{"at":null,"yaw":45}}]}""", """{"shops":[{"id":"m","keeper":{"turn":45}}]}""")]
    [Arguments("""{"teams":[],"spawns":[{"yaw":90}]}""", """{"teams":[],"spawns":[{"yaw":90}]}""")]
    public async Task A_stored_intent_states_its_place_in_the_shared_words(string stored, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 161);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 162);
            await using (var db = TestDb.Connect()) await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
