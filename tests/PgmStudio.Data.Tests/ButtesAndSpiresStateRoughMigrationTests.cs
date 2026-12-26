using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0144</c> writes the edge a butte or a spire was built with onto its areas.</summary>
[NotInParallel]
public sealed class ButtesAndSpiresStateRoughMigrationTests
{
    [Test]
    [Arguments("""{"op":"butte","jag":0.3,"seed":23,"mask":{"areas":[{"type":"ellipse"},{"type":"polygon"}]}}""",
        """{"op":"butte","mask":{"areas":[{"type":"ellipse","rough":{"cell":8,"share":0.3,"seed":23}},{"type":"polygon","rough":{"cell":8,"share":0.3,"seed":23}}]}}""")]
    [Arguments("""{"op":"butte","mask":{"areas":[{"type":"rectangle"}]}}""",
        """{"op":"butte","mask":{"areas":[{"type":"rectangle","rough":{"cell":8,"share":0.12,"seed":1}}]}}""")]
    [Arguments("""{"op":"spire","seed":-1,"mask":{"areas":[{"type":"ellipse"}]}}""",
        """{"op":"spire","mask":{"areas":[{"type":"ellipse","rough":{"cell":4,"share":0.15,"seed":4294967295}}]}}""")]
    [Arguments("""{"op":"butte","jag":0,"seed":2,"mask":{"areas":[{"type":"ellipse"}]}}""", """{"op":"butte","mask":{"areas":[{"type":"ellipse"}]}}""")]
    [Arguments("""{"op":"spire","jag":0.9,"mask":{"areas":[{"type":"ellipse"}]}}""",
        """{"op":"spire","mask":{"areas":[{"type":"ellipse","rough":{"cell":4,"share":0.5,"seed":1}}]}}""")]
    [Arguments("""{"op":"butte","jag":0.2,"mask":{"areas":[{"type":"polyline"},{"type":"board"},null]}}""", """{"op":"butte","mask":{"areas":[{"type":"polyline"},{"type":"board"},null]}}""")]
    [Arguments("""{"op":"butte","jag":"wild","mask":null}""", """{"op":"butte","mask":null}""")]
    [Arguments("""{"op":"mound","rise":4,"seed":5}""", """{"op":"mound","rise":4}""")]
    [Arguments("""{"op":"lumps","jag":0.2,"seed":5}""", """{"op":"lumps","jag":0.2,"seed":5}""")]
    [Arguments("""{"op":"chamber","seed":5}""", """{"op":"chamber","seed":5}""")]
    public async Task A_modifier_keeps_the_edge_it_was_built_with(string stored, string carried)
    {
        var (before, after) = ($$"""{"layers":[],"modifiers":[null,{{stored}}]}""", $$"""{"layers":[],"modifiers":[null,{{carried}}]}""");

        await Assert.That(await Carried("sketch_layout_json", before)).IsEqualTo(after);
        await Assert.That(await Carried("refinement_json", before)).IsEqualTo(after);
    }

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 143);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 144);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
