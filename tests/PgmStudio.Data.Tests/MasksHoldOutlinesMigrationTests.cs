using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0131</c> writes every area of a stored mask in the words of an outline, and leaves the rest of a modifier.</summary>
[NotInParallel]
public sealed class MasksHoldOutlinesMigrationTests
{
    private const string Old = """
        {"layers":[{"kind":"line","width":3}],"modifiers":[{"id":"a","op":"mound","rise":9,"mask":{"areas":[{"kind":"ellipse","at":[-40, 8.5],"rx":14,"rz":10,"angle":30},{"at":[1,2],"rz":9,"rx":9.0,"kind":"ellipse"},{"kind":"ellipse","at":[0,0],"rz":5},{"at":[3,4],"rx":6}],"mirror":true}},{"id":"b","op":"tunnel","angle":4,"mask":{"areas":[{"kind":"line","points":[[0,0,8],[20,5,9]],"width":7},{"width":6,"kind":"line","points":[[0,0],[9,0]]},{"kind":"line","points":[[0,0],[9,0]]}]}},{"id":"c","op":"noise","across":[2,4],"mask":{"areas":[{"kind":"board"},{"kind":"polygon","points":[[0,0],[9,0],[9,9]],"width":4}],"leaves":["s"]}},{"id":"d","op":"warp"}]}
        """;

    private const string New = """
        {"layers":[{"kind":"line","width":3}],"modifiers":[{"id":"a","op":"mound","rise":9,"mask":{"areas":[{"type":"ellipse","center_x":-40,"center_z":8.5,"radius":14,"radius_z":10,"turn":30},{"center_x":1,"center_z":2,"radius":9.0,"type":"ellipse"},{"type":"ellipse","center_x":0,"center_z":0,"radius":5},{"type":"ellipse","center_x":3,"center_z":4,"radius":6}],"mirror":true}},{"id":"b","op":"tunnel","angle":4,"mask":{"areas":[{"type":"polyline","vertices":[[0,0,8],[20,5,9]],"radius":3.5},{"radius":3,"type":"polyline","vertices":[[0,0],[9,0]]},{"type":"polyline","vertices":[[0,0],[9,0]]}]}},{"id":"c","op":"noise","across":[2,4],"mask":{"areas":[{"type":"board"},{"type":"polygon","vertices":[[0,0],[9,0],[9,9]]}],"leaves":["s"]}},{"id":"d","op":"warp"}]}
        """;

    [Test]
    [Arguments("refinement_json")]
    [Arguments("sketch_layout_json")]
    public async Task Masks_state_outlines_and_a_second_run_changes_nothing(string kind)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 130);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", kind, Old);

            for (var run = 0; run < 2; run++)
            {
                SchemaMigrator.MigrateUp(TestDb.ConnectionString, 131);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(New);
                SchemaMigrator.MigrateDown(TestDb.ConnectionString, 130);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
