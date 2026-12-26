using System.Text.Json.Nodes;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0139</c> gives a stored line its <c>ends</c> and its <c>rough</c> edge.</summary>
[NotInParallel]
public sealed class LinesStateTheirEndsMigrationTests
{
    [Test]
    [Arguments("sketch_layout_json", """{"layers":[{"id":"ground","layout":{"shapes":[""", "]}}]}")]
    [Arguments("refinement_json", """{"addShapes":[""", "]}")]
    [Arguments("refinement_json", """{"addLayers":[{"id":"deck","shapes":[""", "]}]}")]
    public async Task A_line_keeps_its_ends_and_only_a_loft_keeps_its_seed(string kind, string before, string after)
    {
        var carried = await Carried(kind, before + """
            {"id":"wall","type":"polyline","vertices":[[0,0],[9,0]],"radius":1,"stroke_edge":"solid","stroke_seed":4},
            {"id":"spit","type":"polyline","vertices":[[0,9],[9,9]],"radius":2,"stroke_edge":"tapered","stroke_seed":4,"stroke_ends":"round"},
            {"id":"pier","type":"polyline","vertices":[[0,20],[9,20]],"radius":2,"stroke_ends":"round"},
            {"id":"ridge","type":"polyline","vertices":[[0,30],[9,30]],"radius":2,"sides":{"run":3},"stroke_edge":"solid","stroke_seed":4},
            {"id":"plate","type":"rectangle","min_x":0,"min_z":40,"max_x":9,"max_z":49,"stroke_edge":null,"stroke_seed":null}
            """ + after);

        await Assert.That(carried).IsEqualTo(before + string.Join(',',
            """{"id":"wall","type":"polyline","vertices":[[0,0],[9,0]],"radius":1}""",
            """{"id":"spit","type":"polyline","vertices":[[0,9],[9,9]],"radius":2,"ends":"tapered"}""",
            """{"id":"pier","type":"polyline","vertices":[[0,20],[9,20]],"radius":2,"ends":"round"}""",
            """{"id":"ridge","type":"polyline","vertices":[[0,30],[9,30]],"radius":2,"sides":{"run":3},"seed":4}""",
            """{"id":"plate","type":"rectangle","min_x":0,"min_z":40,"max_x":9,"max_z":49}""") + after);
    }

    [Test]
    [Arguments(""" "type":"polyline","stroke_edge":"rough","stroke_seed":7 """, """ "type":"polyline","rough":{"cell":8,"share":0.45,"seed":7} """)]
    [Arguments(""" "type":"polyline","stroke_edge":"rough","stroke_ends":"round" """, """ "type":"polyline","ends":"round","rough":{"cell":8,"share":0.45,"seed":0} """)]
    [Arguments(""" "type":"polyline","sides":{"run":3},"stroke_edge":"rough","stroke_seed":7 """, """ "type":"polyline","sides":{"run":3},"seed":7 """)]
    [Arguments(""" "type":"polyline","role":"wool_room","stroke_edge":"rough","stroke_seed":7 """, """ "type":"polyline","role":"wool_room" """)]
    [Arguments(""" "type":"polyline","operation":"enclose","stroke_edge":"rough","stroke_seed":7 """, """ "type":"polyline","operation":"enclose" """)]
    [Arguments(""" "type":"rectangle","stroke_edge":"rough","stroke_seed":7 """, """ "type":"rectangle" """)]
    [Arguments(""" "stroke_edge":"rough","stroke_seed":7 """, """ "rough":{"cell":8,"share":0.45,"seed":7} """)]
    public async Task A_rough_line_stays_a_line_and_states_its_rough_edge(string before, string after)
    {
        string Refinement(string fields) => "{\"shapePropsById\":{\"wall\":{" + fields + "}}}";
        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(await Carried("refinement_json", Refinement(before))), JsonNode.Parse(Refinement(after)))).IsTrue();
    }

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 138);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 139);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
