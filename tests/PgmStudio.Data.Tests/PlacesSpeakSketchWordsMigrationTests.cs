using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0111</c> restates every stored place's shape in the sketch's words and leaves every other byte as it was:
/// a <c>shape</c> outside a places list, and a point, keep their words.
/// Rolls the schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class PlacesSpeakSketchWordsMigrationTests
{
    private const string Places = """
        {"verdict":"approved","places":[{"id":"yard","name":"Yard","shape":"box","points":[[0,0],[8,8]]},{"id":"hill","name":"Hill","shape":"ring","points":[[0,0],[9,0],[4,7]]},{"id":"road","name":"Road","shape":"line","kind":"road","points":[[0,0],[20,0]]},{"id":"mid","name":"Mid","shape":"point","points":[[4,4]]}],"note":{"shape":"box"}}
        """;

    private const string PlacesCarried = """
        {"verdict":"approved","places":[{"id":"yard","name":"Yard","shape":"rectangle","points":[[0,0],[8,8]]},{"id":"hill","name":"Hill","shape":"polygon","points":[[0,0],[9,0],[4,7]]},{"id":"road","name":"Road","shape":"polyline","kind":"road","points":[[0,0],[20,0]]},{"id":"mid","name":"Mid","shape":"point","points":[[4,4]]}],"note":{"shape":"box"}}
        """;

    [Test]
    public async Task Every_stored_place_shape_becomes_its_sketch_word_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 110);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "map_places_json", Places);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 111);

            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(PlacesCarried)
                    .Because("box, ring and line places restate their shapes, a point and a note keep theirs");
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
