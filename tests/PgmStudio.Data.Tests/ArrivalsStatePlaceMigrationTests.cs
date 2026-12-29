using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>Migration 164 carries spawns, observers, sign holders and flag posts to x, z, height and turn.</summary>
[NotInParallel("data-db")]
public sealed class ArrivalsStatePlaceMigrationTests
{
    [Test]
    public async Task A_holder_under_a_stated_stand_is_carried_as_a_height_over_the_pad()
    {
        const string stored = """{"observer":{"point":{"x":3,"y":24,"z":4},"height":{"over":2},"signHolders":[{"point":{"x":5,"y":25,"z":6}},{"point":{"x":5,"y":27,"z":8}}]}}""";
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 163);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 164);
            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(
                    """{"observer":{"x":3,"z":4,"height":{"over":2},"signHolders":[{"x":5,"z":6},{"x":5,"z":8,"height":{"over":2}}]}}""");
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    private const string Stored = """{"spawns":[{"team":"a","point":{"x":1,"y":9,"z":2},"yaw":90}],"observer":{"point":{"x":3,"y":24.5,"z":4},"yaw":0,"signHolders":[{"point":{"x":5,"y":25,"z":6},"facing":"west"}]},"flags":[{"posts":[{"name":"p","at":{"x":7,"y":8,"z":9}}]}]}""";

    [Test]
    public async Task A_stand_the_build_lifted_is_carried_stating_no_height()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 163);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "delverdale", "map_intent_json", """{"observer":{"point":{"x":3,"y":56,"z":4}}}""");
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 164);
            await using (var db = TestDb.Connect()) await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo("""{"observer":{"x":3,"z":4}}""");
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    [Test]
    [Arguments(true, """{"spawns":[{"team":"a","x":1,"z":2,"turn":90}],"observer":{"x":3,"z":4,"height":{"at":25},"turn":0,"signHolders":[{"x":5,"z":6,"height":{"at":25},"turn":270}]},"flags":[{"posts":[{"name":"p","x":7,"z":9}]}]}""")]
    [Arguments(false, """{"spawns":[{"team":"a","x":1,"z":2,"height":{"at":9},"turn":90}],"observer":{"x":3,"z":4,"height":{"at":25},"turn":0,"signHolders":[{"x":5,"z":6,"height":{"at":25},"turn":270}]},"flags":[{"posts":[{"name":"p","x":7,"z":9,"height":{"at":8}}]}]}""")]
    public async Task A_stored_intent_keeps_a_course_only_where_no_ground_sets_it(bool sketched, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 163);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
            {
                artifactId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", Stored);
                if (sketched) StoredDocumentRows.Beside(db, artifactId, "sketch_layout_json", """{"layers":[]}""");
            }
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 164);
            await using (var db = TestDb.Connect()) await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
