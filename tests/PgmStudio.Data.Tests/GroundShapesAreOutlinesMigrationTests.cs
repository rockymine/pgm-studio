using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0128</c> names a ground shape's circle an ellipse and its lasso a polygon, and changes no other circle of a document.</summary>
[NotInParallel]
public sealed class GroundShapesAreOutlinesMigrationTests
{
    private const string Layout = """
        {"layers":[{"id":"a","type":"circle","layout":{"shapes":[{"id":"r","type":"circle","center_x":1,"center_z":2,"radius":3},{"id":"f","type":"lasso","vertices":[[0,0],[9,0],[4,8]]},{"id":"circle","type":"rectangle"}]}}],"notes":[{"type":"lasso"}]}
        """;

    private const string Carried = """
        {"layers":[{"id":"a","type":"circle","layout":{"shapes":[{"id":"r","type":"ellipse","center_x":1,"center_z":2,"radius":3},{"id":"f","type":"polygon","vertices":[[0,0],[9,0],[4,8]]},{"id":"circle","type":"rectangle"}]}}],"notes":[{"type":"lasso"}]}
        """;

    [Test]
    public async Task Ground_shapes_state_outline_words_and_a_second_run_changes_nothing()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 127);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Layout);

            for (var run = 0; run < 2; run++)
            {
                SchemaMigrator.MigrateUp(TestDb.ConnectionString, 128);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(Carried);
                SchemaMigrator.MigrateDown(TestDb.ConnectionString, 127);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
