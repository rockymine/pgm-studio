using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0153</c> writes the seed 1 into every stored mask that draws without one.</summary>
[NotInParallel]
public sealed class MasksStateTheirSeedMigrationTests
{
    [Test]
    [Arguments("""{"paint":[{"id":"a","masks":[{"kind":"cell","cellSize":4}]}]}""", """{"paint":[{"id":"a","masks":[{"kind":"cell","cellSize":4,"seed":1}]}]}""")]
    [Arguments("""{"paint":[{"masks":[{"seed":null,"kind":"noise"},null,{"kind":"electric"}]}]}""", """{"paint":[{"masks":[{"seed":1,"kind":"noise"},null,{"kind":"electric","seed":1}]}]}""")]
    [Arguments("""{"dressing":{"placement":[{"id":"l","masks":[{"kind":"voronoi","cellSize":3}]}]}}""", """{"dressing":{"placement":[{"id":"l","masks":[{"kind":"voronoi","cellSize":3,"seed":1}]}]}}""")]
    [Arguments("""{"shell":{"paint":[{"masks":[{"kind":"turbulence"}]}]}}""", """{"shell":{"paint":[{"masks":[{"kind":"turbulence","seed":1}]}]}}""")]
    [Arguments("""{"paint":[{"masks":[{"kind":"cell","seed":7},{"kind":"checker"},{"kind":"blocks"}],"material":{"kind":"noise"}}],"masks":null}""", null)]
    public async Task A_mask_that_draws_states_its_seed(string stored, string? wanted) =>
        await Assert.That(await Carried(stored)).IsEqualTo(wanted ?? stored);

    [Test]
    public async Task The_paint_of_a_house_of_the_library_states_it_too()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 152);
        try
        {
            await using (var db = TestDb.Connect())
                db.Execute("INSERT INTO room_style (name, paint, created_at) VALUES ('barn', @paint, NOW())", new DataParameter("paint", """[{"id":"a","masks":[{"kind":"noise"}]}]"""));
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 153);
            await using (var db = TestDb.Connect())
                await Assert.That(db.Execute<string>("SELECT paint FROM room_style WHERE name = 'barn'")).IsEqualTo("""[{"id":"a","masks":[{"kind":"noise","seed":1}]}]""");
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    private static async Task<string> Carried(string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 152);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 153);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
