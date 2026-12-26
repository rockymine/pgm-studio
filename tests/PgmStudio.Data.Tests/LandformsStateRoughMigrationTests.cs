using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0145</c> gives a ridge, a profile, a chamber and lumps an edge like the one they were built with.</summary>
[NotInParallel]
public sealed class LandformsStateRoughMigrationTests
{
    [Test]
    [Arguments("""{"op":"ridge","wander":2,"seed":66,"mask":{"areas":[{"type":"polyline","radius":3}]}}""",
        """{"op":"ridge","mask":{"areas":[{"type":"polyline","radius":2.25,"rough":{"cell":10,"share":0.25,"seed":66}}]}}""")]
    [Arguments("""{"op":"ridge","mask":{"areas":[{"type":"ellipse","radius":8,"radius_z":4},{"type":"polygon"}]}}""",
        """{"op":"ridge","mask":{"areas":[{"type":"ellipse","radius":7.11,"radius_z":3.56,"rough":{"cell":10,"share":0.111,"seed":1}},{"type":"polygon"}]}}""")]
    [Arguments("""{"op":"ridge","wander":0,"mask":{"areas":[{"type":"polyline","radius":3}]}}""", """{"op":"ridge","mask":{"areas":[{"type":"polyline","radius":3}]}}""")]
    [Arguments("""{"op":"profile","jag":1.5,"seed":4,"steps":[{"start":4,"end":8},{"start":14,"end":18}],"mask":{"areas":[{"type":"polyline","radius":15}]}}""",
        """{"op":"profile","steps":[{"start":4,"end":8},{"start":14,"end":18}],"mask":{"areas":[{"type":"polyline","radius":15,"rough":{"cell":6,"share":0.136,"seed":4}}]}}""")]
    [Arguments("""{"op":"chamber","jag":0.2,"seed":4,"mask":{"areas":[{"type":"ellipse","radius":9}]}}""",
        """{"op":"chamber","seed":4,"mask":{"areas":[{"type":"ellipse","radius":9,"rough":{"cell":5,"share":0.2,"seed":4}}]}}""")]
    [Arguments("""{"op":"lumps","seed":5,"mask":null}""", """{"op":"lumps","seed":5,"mask":null,"rough":{"cell":4,"share":0.25,"seed":5}}""")]
    [Arguments("""{"op":"lumps","jag":0}""", """{"op":"lumps"}""")]
    [Arguments("""{"op":"ridge","wander":"far","mask":{"areas":[null,{"type":"polyline","radius":null}]}}""", """{"op":"ridge","mask":{"areas":[null,{"type":"polyline","radius":null}]}}""")]
    [Arguments("""{"op":"gullies","wander":0.9,"seed":5}""", """{"op":"gullies","wander":0.9,"seed":5}""")]
    [Arguments("""{"op":"tunnel","wander":0.3,"seed":5}""", """{"op":"tunnel","wander":0.3,"seed":5}""")]
    public async Task A_modifier_gets_an_edge_as_rough_as_the_one_it_had(string stored, string carried)
    {
        var (before, after) = ($$"""{"layers":[],"modifiers":[null,{{stored}}]}""", $$"""{"layers":[],"modifiers":[null,{{carried}}]}""");

        await Assert.That(await Carried("sketch_layout_json", before)).IsEqualTo(after);
        await Assert.That(await Carried("refinement_json", before)).IsEqualTo(after);
    }

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 144);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 145);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
