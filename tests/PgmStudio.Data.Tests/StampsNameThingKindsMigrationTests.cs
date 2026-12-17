using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0112</c> restates every stored stamp id's kind in the one thing kind set's spelling and leaves every other
/// byte as it was: a kind outside a stamp, an unset stamp and a word already spelled keep their words.
/// Rolls the schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class StampsNameThingKindsMigrationTests
{
    private const string Intent = """
        {"wools":[{"id":"w","stamp":{"kind":"wool","unit":"0","image":1}}],"structures":{"ironCubes":[{"minX":1,"stamp":{"kind":"ironcube","unit":"0","image":0}}],"redstoneLines":[{"x1":0,"stamp":{"kind":"redstoneline","unit":"2","image":0}}],"walls":[{"id":"a","stamp":{"kind":"wall","unit":"0","image":0}}],"chests":[{"x":0,"stamp":{"kind":null,"unit":null,"image":0}}]},"note":{"kind":"wool"}}
        """;

    private const string IntentCarried = """
        {"wools":[{"id":"w","stamp":{"kind":"woolRoom","unit":"0","image":1}}],"structures":{"ironCubes":[{"minX":1,"stamp":{"kind":"ironCube","unit":"0","image":0}}],"redstoneLines":[{"x1":0,"stamp":{"kind":"redstoneLine","unit":"2","image":0}}],"walls":[{"id":"a","stamp":{"kind":"wall","unit":"0","image":0}}],"chests":[{"x":0,"stamp":{"kind":null,"unit":null,"image":0}}]},"note":{"kind":"wool"}}
        """;

    [Test]
    public async Task Every_stored_stamp_kind_becomes_its_thing_kind_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 111);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", Intent);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 112);

            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(IntentCarried)
                    .Because("wool, ironcube and redstoneline stamps restate their kinds; a wall, an unset stamp and a note keep theirs");
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
