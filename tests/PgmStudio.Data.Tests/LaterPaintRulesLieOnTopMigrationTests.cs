using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0133</c> turns every stored list of paint rules round, states a patch floor for slope and noise, and leaves every other byte.</summary>
[NotInParallel]
public sealed class LaterPaintRulesLieOnTopMigrationTests
{
    private const string Old = """
        {"layers":[{"id":"g","paint":[{"id":"x"},{"id":"y"}]}],"paint" : [ {"id":"scree","slope":[40,null]},
          {"id":"ä","material":{"kind":"solid","id":13}} ,{"id":"moss","near":{"modifier":"beck","width":3},"noise":{"cell":4,"above":0.45}}],"name":"moor"}
        """;

    private const string New = """
        {"layers":[{"id":"g","paint":[{"id":"x"},{"id":"y"}]}],"paint" : [ {"id":"moss","near":{"modifier":"beck","width":3},"noise":{"cell":4,"above":0.45}},
          {"id":"ä","material":{"kind":"solid","id":13}} ,{"id":"scree","slope":[40,null],"patchFloor":12}],"name":"moor"}
        """;

    private const string Alone = """{"paint":[{"id":"scree","slope":[40,null]}],"name":"moor"}""";

    private const string AloneNew = """{"paint":[{"id":"scree","slope":[40,null],"patchFloor":12}],"name":"moor"}""";

    [Test]
    [Arguments("refinement_json", Old, New)]
    [Arguments("sketch_layout_json", Old, New)]
    [Arguments("sketch_layout_json", Alone, AloneNew)]
    public async Task The_rules_are_turned_round_and_the_way_back_restores_them(string kind, string before, string after)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 132);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", kind, before);

            for (var run = 0; run < 2; run++)
            {
                SchemaMigrator.MigrateUp(TestDb.ConnectionString, 133);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(after);
                SchemaMigrator.MigrateDown(TestDb.ConnectionString, 132);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(before);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
