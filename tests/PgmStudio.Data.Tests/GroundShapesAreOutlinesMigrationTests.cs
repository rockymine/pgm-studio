using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0128</c> names a ground shape's circle an ellipse and its lasso a polygon, in a layout and in a refinement, and no other circle of either.</summary>
[NotInParallel]
public sealed class GroundShapesAreOutlinesMigrationTests
{
    private const string Layout = """
        {"layers":[{"id":"a","type":"circle","layout":{"shapes":[{"id":"r","type":"circle","center_x":1,"center_z":2,"radius":3},{"id":"f","type":"lasso","vertices":[[0,0],[9,0],[4,8]]},{"id":"circle","type":"rectangle"}]}}],"notes":[{"type":"lasso"}]}
        """;

    private const string Carried = """
        {"layers":[{"id":"a","type":"circle","layout":{"shapes":[{"id":"r","type":"ellipse","center_x":1,"center_z":2,"radius":3},{"id":"f","type":"polygon","vertices":[[0,0],[9,0],[4,8]]},{"id":"circle","type":"rectangle"}]}}],"notes":[{"type":"lasso"}]}
        """;

    private const string Refinement = """
        {"addLayers":[{"id":"circle","shapes":[{"id":"d","type":"circle","radius":4}]}],"addShapes":[{"id":"s","type":"lasso","layer":"ground"}],"shapePropsById":{"r":{"type":"circle"}},"shapePropsByHeight":{"9":{"type":"lasso"}},"modifiers":[{"id":"m","type":"circle"}]}
        """;

    private const string CarriedRefinement = """
        {"addLayers":[{"id":"circle","shapes":[{"id":"d","type":"ellipse","radius":4}]}],"addShapes":[{"id":"s","type":"polygon","layer":"ground"}],"shapePropsById":{"r":{"type":"ellipse"}},"shapePropsByHeight":{"9":{"type":"polygon"}},"modifiers":[{"id":"m","type":"circle"}]}
        """;

    [Test]
    [Arguments("sketch_layout_json", Layout, Carried)]
    [Arguments("refinement_json", Refinement, CarriedRefinement)]
    public async Task Ground_shapes_state_outline_words_and_a_second_run_changes_nothing(string kind, string stored, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 127);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);

            for (var run = 0; run < 2; run++)
            {
                SchemaMigrator.MigrateUp(TestDb.ConnectionString, 128);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
                SchemaMigrator.MigrateDown(TestDb.ConnectionString, 127);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
