using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0146</c> gives a tunnel walls as rough as the ones it was built with.</summary>
[NotInParallel]
public sealed class TunnelsStateRoughMigrationTests
{
    [Test]
    [Arguments("""{"op":"tunnel","wander":0.3,"seed":5,"mask":{"areas":[{"type":"polyline","radius":3}]}}""",
        """{"op":"tunnel","seed":5,"mask":{"areas":[{"type":"polyline","radius":3,"rough":{"cell":9,"share":0.231,"seed":5}}]}}""")]
    [Arguments("""{"op":"tunnel","mask":{"areas":[{"type":"polyline"},null,{"type":"ellipse"}]}}""",
        """{"op":"tunnel","mask":{"areas":[{"type":"polyline","rough":{"cell":9,"share":0.167,"seed":1}},null,{"type":"ellipse"}]}}""")]
    [Arguments("""{"op":"tunnel","wander":0,"mask":{"areas":[{"type":"polyline"}]}}""", """{"op":"tunnel","mask":{"areas":[{"type":"polyline"}]}}""")]
    [Arguments("""{"op":"tunnel","wander":3,"mask":{"areas":[{"type":"polyline"}]}}""",
        """{"op":"tunnel","mask":{"areas":[{"type":"polyline","rough":{"cell":9,"share":0.5,"seed":1}}]}}""")]
    [Arguments("""{"op":"tunnel","wander":"far","mask":null}""", """{"op":"tunnel","mask":null}""")]
    [Arguments("""{"op":"gullies","wander":0.9,"seed":5}""", """{"op":"gullies","wander":0.9,"seed":5}""")]
    public async Task A_tunnel_gets_walls_as_rough_as_the_ones_it_had(string stored, string carried)
    {
        var (before, after) = ($$"""{"layers":[],"modifiers":[null,{{stored}}]}""", $$"""{"layers":[],"modifiers":[null,{{carried}}]}""");

        await Assert.That(await Carried("sketch_layout_json", before)).IsEqualTo(after);
        await Assert.That(await Carried("refinement_json", before)).IsEqualTo(after);
    }

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 145);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 146);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
