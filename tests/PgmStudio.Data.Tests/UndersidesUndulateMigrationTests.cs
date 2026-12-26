using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0143</c> renames the unevenness of a layer's underside and touches no other <c>rough</c>.</summary>
[NotInParallel]
public sealed class UndersidesUndulateMigrationTests
{
    [Test]
    [Arguments("sketch_layout_json", "layers")]
    [Arguments("refinement_json", "addLayers")]
    public async Task An_underside_keeps_its_blocks_under_the_new_word(string kind, string list)
    {
        var stored = """
            {"LIST":[{"id":"isle","underside":{"edge":4,"rough":1.5,"seed":3}},{"id":"flat","underside":{"edge":2}},{"id":"none","underside":null},{"id":"lane","shapes":[{"rough":{"cell":8}}]}],"note":"rough"}
            """.Replace("LIST", list);

        await Assert.That(await Carried(kind, stored)).IsEqualTo(stored.Replace("\"rough\":1.5", "\"undulation\":1.5"));
    }

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 140);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 143);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
