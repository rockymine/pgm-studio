using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0147</c> takes a roof's wear of 0 out of stored documents and stops at any other.</summary>
[NotInParallel]
public sealed class HousesStatePaintMigrationTests
{
    [Test]
    [Arguments("""{"dressing":{"styles":{"a":{"kind":"house","shell":{"roof":{"pitch":1,"wear":0}}}}}}""",
        """{"dressing":{"styles":{"a":{"kind":"house","shell":{"roof":{"pitch":1}}}}}}""")]
    [Arguments("""{"roomStyles":{"wool":{"roof":{"wear":0.0}}},"wear":3}""", """{"roomStyles":{"wool":{"roof":{}}},"wear":3}""")]
    public async Task A_wear_of_nothing_is_taken_out(string stored, string carried) =>
        await Assert.That(await Carried("sketch_layout_json", stored)).IsEqualTo(carried);

    [Test]
    public async Task A_roof_that_wears_stops_the_migration_and_names_the_map()
    {
        var fault = await Assert.That(async () => await Carried("sketch_layout_json", """{"roof":{"wear":0.2}}""")).ThrowsException();

        await Assert.That(fault!.ToString()).Contains("map 'board'");
    }

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 146);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 147);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
