using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0109</c> restates every stored side word as its compass word, under the members that hold a side and in a
/// room's list of doors, and leaves every other byte as it was: a word under another name is not a side.
/// Rolls the schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class SidesAreCompassWordsMigrationTests
{
    private const string Layout = """
        {"rooms":{"spawn-red":{"doors":["-z","+x"]}},"wools":[{"doors":[{"edge":"-x","x":3}]}],"chests":[{"facing":"+z"}],"props":[{"kind":"house","front":"negX","facing":"posZ"}],"label":"-z"}
        """;

    private const string LayoutCarried = """
        {"rooms":{"spawn-red":{"doors":["north","east"]}},"wools":[{"doors":[{"edge":"west","x":3}]}],"chests":[{"facing":"south"}],"props":[{"kind":"house","front":"west","facing":"south"}],"label":"-z"}
        """;

    [Test]
    public async Task Every_stored_side_word_becomes_its_compass_word_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 108);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_json", Layout);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 109);

            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(LayoutCarried)
                    .Because("doors, facings and fronts restate their sides, a label keeps its text");
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
