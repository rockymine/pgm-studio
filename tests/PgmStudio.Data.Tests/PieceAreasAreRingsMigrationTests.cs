using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0115</c> restates each stored build area and water lane as the ring of its corners and leaves every other rectangle as it was.</summary>
[NotInParallel]
public sealed class PieceAreasAreRingsMigrationTests
{
    private const string Intent = """
        {"build":{"maxHeight":40,"areas":[{"minX":0,"minZ":-4,"maxX":10,"maxZ":4,"id":"build-1","stampsOff":["outline"]},{"minX":20,"minZ":0,"maxX":30,"maxZ":8}],"holes":[{"minX":2,"minZ":0,"maxX":4,"maxZ":2}]},"waterLanes":{"rects":[{"id":"water-lane-1","minX":12,"minZ":0,"maxX":16,"maxZ":8}]},"structures":{"ironCubes":[{"minX":1,"minZ":1}]}}
        """;

    private const string IntentCarried = """
        {"build":{"maxHeight":40,"areas":[{"points":[[0,-4],[10,-4],[10,4],[0,4]],"id":"build-1","stampsOff":["outline"]},{"points":[[20,0],[30,0],[30,8],[20,8]]}],"holes":[{"minX":2,"minZ":0,"maxX":4,"maxZ":2}]},"waterLanes":{"rects":[{"points":[[12,0],[16,0],[16,8],[12,8]],"id":"water-lane-1"}]},"structures":{"ironCubes":[{"minX":1,"minZ":1}]}}
        """;

    [Test]
    public async Task Every_area_and_lane_states_its_corners_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 114);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", Intent);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 115);

            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(IntentCarried)
                    .Because("areas and lanes become rings; holes and iron cubes keep their bounds");
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
