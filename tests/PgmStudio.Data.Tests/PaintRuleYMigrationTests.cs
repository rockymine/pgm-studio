using System.Security.Cryptography;
using System.Text;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0101</c> renames <c>height</c> to <c>y</c> on every rule of every stored <c>paint</c> list — in a composed
/// board's layout, a map's JSON documents and the documents its changes recorded — and leaves every other
/// <c>height</c>, a shape's, a material's and a prop's among them, and every other byte as it was. Rolls the
/// schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class PaintRuleYMigrationTests
{
    // Two rules stating a height and one stating none, beside a shape, a height-axis material and a prop that
    // each state a height of their own, and a paint list that is not the layout's.
    private const string Layout = """
        {"layers":[{"layout":{"shapes":[{"id":"s1","height":4,"material":{"kind":"layered","axis":"height","stack":{"bands":[]}}}]}}],
         "paint" : [ {"id":"scree","material":{"kind":"solid","id":13},"slope":[40,null],"height" : [70, null]},
           {"height":[null,12],"id":"low","material":{"kind":"layered","axis":"height","stack":{"bands":[]}}},
           {"id":"moss","material":{"kind":"solid","id":48},"noise":{"cell":8,"above":0.6}}],
         "dressing":{"props":[{"kind":"tree","height":8,"paint":[{"height":[1,2]}]}]},"name":"Geröll ä \"height\":[1,2]"}
        """;

    private const string LayoutCarried = """
        {"layers":[{"layout":{"shapes":[{"id":"s1","height":4,"material":{"kind":"layered","axis":"height","stack":{"bands":[]}}}]}}],
         "paint" : [ {"id":"scree","material":{"kind":"solid","id":13},"slope":[40,null],"y" : [70, null]},
           {"y":[null,12],"id":"low","material":{"kind":"layered","axis":"height","stack":{"bands":[]}}},
           {"id":"moss","material":{"kind":"solid","id":48},"noise":{"cell":8,"above":0.6}}],
         "dressing":{"props":[{"kind":"tree","height":8,"paint":[{"height":[1,2]}]}]},"name":"Geröll ä \"height\":[1,2]"}
        """;

    private const string Untouched = """{"paint":"none","height":[1,2],"shapes":[{"height":3}]}""";

    [Test]
    public async Task Every_stored_paint_rule_states_its_y_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 100);
        try
        {
            long boardId, artifactId, untouchedId, otherArtifactId;
            string recorded;
            await using (var db = TestDb.Connect())
            {
                boardId = StoredDocumentRows.Board(db, Layout);
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Layout);
                untouchedId = StoredDocumentRows.Artifact(db, "plain", "sketch_layout_json", Untouched);
                otherArtifactId = StoredDocumentRows.Artifact(db, "other", "surface_parquet", Layout);
                recorded = StoredDocumentRows.Record(db, "board", "sketch_layout_json", Layout);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 101);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(db.Execute<string>($"SELECT layout_json FROM composed_board WHERE id = {boardId}")).IsEqualTo(LayoutCarried);
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(LayoutCarried)
                    .Because("a rule's pair is renamed, and a shape's, a material's and a prop's height are not");
                await Assert.That(StoredDocumentRows.Data(db, untouchedId)).IsEqualTo(Untouched);
                await Assert.That(StoredDocumentRows.Data(db, otherArtifactId)).IsEqualTo(Layout).Because("only a map's JSON documents are read");

                var history = db.Execute<string>("SELECT blob_hash FROM map_change_document WHERE kind = 'sketch_layout_json'");
                await Assert.That(history).IsNotEqualTo(recorded).Because("the recorded document is kept under its new bytes");
                await Assert.That(StoredDocumentRows.Blob(db, history)).IsEqualTo(LayoutCarried);
                await Assert.That(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(LayoutCarried)))).IsEqualTo(history);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
