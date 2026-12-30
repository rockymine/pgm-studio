using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>Migration 165 carries goals, wool spawns, monuments and spawn iron to x, z and height.</summary>
[NotInParallel("data-db")]
public sealed class GoalsStatePlaceMigrationTests
{
    private const string Stored = """{"spawns":[{"team":"a","x":1,"z":2,"iron":[{"x":10.5,"y":9,"z":4.5}]}],"destroyables":[{"owner":"a","anchor":{"x":3,"y":40,"z":4},"height":{"over":2}}],"wools":[{"owner":"a","spawn":{"x":5,"y":9,"z":6},"protection":[{"points":[[0,0],[1,0],[1,1]]}],"monuments":[{"team":"b","location":{"x":7,"y":10,"z":8}},{"team":"c","location":{"x":0,"y":0,"z":0}}]},{"owner":"b","spawn":{"x":1,"y":12,"z":1},"protection":[]}]}""";

    [Test]
    [Arguments(true, """{"spawns":[{"team":"a","x":1,"z":2,"iron":[{"minX":9,"minZ":3,"renew":true}]}],"destroyables":[{"owner":"a","x":3,"z":4,"height":{"over":2}}],"wools":[{"owner":"a","spawn":{"x":5,"z":6},"protection":[{"points":[[0,0],[1,0],[1,1]]}],"monuments":[{"team":"b","x":7,"z":8},{"team":"c"}]},{"owner":"b","spawn":{"x":1,"z":1,"height":{"at":12}},"protection":[]}]}""")]
    [Arguments(false, """{"spawns":[{"team":"a","x":1,"z":2,"iron":[{"minX":9,"minZ":3,"renew":true}]}],"destroyables":[{"owner":"a","x":3,"z":4,"height":{"over":2}}],"wools":[{"owner":"a","spawn":{"x":5,"z":6,"height":{"at":9}},"protection":[{"points":[[0,0],[1,0],[1,1]]}],"monuments":[{"team":"b","x":7,"z":8,"height":{"at":10}},{"team":"c"}]},{"owner":"b","spawn":{"x":1,"z":1,"height":{"at":12}},"protection":[]}]}""")]
    public async Task A_stored_intent_keeps_a_course_only_where_no_room_sets_it(bool sketched, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 164);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
            {
                artifactId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", Stored);
                if (sketched) StoredDocumentRows.Beside(db, artifactId, "sketch_layout_json", """{"layers":[]}""");
            }
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 165);
            await using (var db = TestDb.Connect()) await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
