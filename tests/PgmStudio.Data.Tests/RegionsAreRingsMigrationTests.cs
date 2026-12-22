using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0119</c> restates each stored protection, build hole and zone as rings and leaves every other box as it was.</summary>
[NotInParallel]
public sealed class RegionsAreRingsMigrationTests
{
    private const string Intent = """
        {"spawns":[{"team":"red","protection":[{"minX":0,"minZ":-4,"maxX":10,"maxZ":4},{"minX":10,"minZ":0,"maxX":14,"maxZ":4}]},{"team":"blue"}],"wools":[{"owner":"red","protection":[{"maxX":-10,"maxZ":8,"minX":-20,"minZ":0}],"house":null}],"build":{"areas":[{"points":[[0,0],[4,0],[4,4],[0,4]]}],"holes":[{"minX":2,"minZ":0,"maxX":4,"maxZ":2}]},"zones":[{"id":"lobby","area":[{"minX":-6,"minZ":-6,"maxX":6,"maxZ":6}]}],"scoreBoxes":[{"box":{"minX":1,"minY":2,"minZ":3,"maxX":4,"maxY":5,"maxZ":6}}]}
        """;

    private const string IntentCarried = """
        {"spawns":[{"team":"red","protection":[{"points":[[0,-4],[10,-4],[10,4],[0,4]]},{"points":[[10,0],[14,0],[14,4],[10,4]]}]},{"team":"blue"}],"wools":[{"owner":"red","protection":[{"points":[[-20,0],[-10,0],[-10,8],[-20,8]]}],"house":null}],"build":{"areas":[{"points":[[0,0],[4,0],[4,4],[0,4]]}],"holes":[{"points":[[2,0],[4,0],[4,2],[2,2]]}]},"zones":[{"id":"lobby","area":[{"points":[[-6,-6],[6,-6],[6,6],[-6,6]]}]}],"scoreBoxes":[{"box":{"minX":1,"minY":2,"minZ":3,"maxX":4,"maxY":5,"maxZ":6}}]}
        """;

    [Test]
    public async Task Every_region_states_its_corners_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 118);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", Intent);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 119);

            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(IntentCarried);
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
