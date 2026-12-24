using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0125</c> states each stored anchor that ends in a fraction as the block its goal stands on and leaves every other point as it was.</summary>
[NotInParallel]
public sealed class AnchorsNameTheirBlockMigrationTests
{
    private const string Intent = """
        {"destroyables":[{"owner":"red","anchor":{"x":-31.5,"y":0,"z":60.5}},{"owner":"blue","anchor":{"x":31,"y":0,"z":-62}}],"cores":[{"anchor":{"x":0.25,"y":1.5,"z":-0.5}}],"controlPoints":[{"anchor":{"x":4.0,"y":0,"z":7}}],"observer":{"point":{"x":0.5,"y":20,"z":0.5}},"wools":[{"spawn":{"x":57.5,"y":0,"z":9.5}}]}
        """;

    private const string IntentCarried = """
        {"destroyables":[{"owner":"red","anchor":{"x":-32,"y":0,"z":61}},{"owner":"blue","anchor":{"x":31,"y":0,"z":-62}}],"cores":[{"anchor":{"x":0,"y":1.5,"z":-1}}],"controlPoints":[{"anchor":{"x":4.0,"y":0,"z":7}}],"observer":{"point":{"x":0.5,"y":20,"z":0.5}},"wools":[{"spawn":{"x":57.5,"y":0,"z":9.5}}]}
        """;

    [Test]
    public async Task Every_anchor_names_the_block_its_goal_stands_on_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 124);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", Intent);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 125);

            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(IntentCarried);
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
