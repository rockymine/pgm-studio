using System.Security.Cryptography;
using System.Text;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0102</c> renames <c>base_height</c> to <c>height</c> wherever a stored document states it, restates every
/// <c>layered</c> material <c>banded</c> — the <c>style.kind</c> column with it — and carries a bare
/// <c>layers</c> list into a <c>stack</c> that holds, at any depth and with every other byte as it was. Rolls the
/// schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class ShapeHeightAndBandedMaterialMigrationTests
{
    // Two shapes and a room's ground stating a thickness, a modifier stating a height of its own, a material
    // nested in another, and a name carrying both old words as text.
    private const string Layout = """
        {"layers":[{"id":"ground","layout":{"shapes":[
           {"id":"s1","floor":2,"base_height" : 4,"anchor_heights":[1,2],"height_mode":"level",
            "material":{"kind":"layered","axis":"height","stack":{"bands":[{"material":{"kind" : "layered","stack":{"bands":[],"ending":"cycle"}},"thickness":3}],"ending":"handOver"}}},
           {"id":"s2","base_height":1.5}]}}],
         "modifiers":[{"kind":"plateau","height":9}],
         "rooms":{"home":{"floor":2,"base_height":6}},
         "name":"Höhe \"base_height\":4 layered"}
        """;

    private const string LayoutCarried = """
        {"layers":[{"id":"ground","layout":{"shapes":[
           {"id":"s1","floor":2,"height" : 4,"anchor_heights":[1,2],"height_mode":"level",
            "material":{"kind":"banded","axis":"height","stack":{"bands":[{"material":{"kind" : "banded","stack":{"bands":[],"ending":"cycle"}},"thickness":3}],"ending":"handOver"}}},
           {"id":"s2","height":1.5}]}}],
         "modifiers":[{"kind":"plateau","height":9}],
         "rooms":{"home":{"floor":2,"height":6}},
         "name":"Höhe \"base_height\":4 layered"}
        """;

    // A bare list of bands, one of them a bare list itself and one stating no thickness.
    private const string Listed = """
        {"kind":"layered","axis":"depth","layers" : [ {"material":{"kind":"solid","id":2},"thickness":1},
          {"material":{"kind":"layered","layers":[{"material":{"kind":"solid","id":3}}]},"thickness":2} ],"label":"Wiese ä"}
        """;

    private const string ListedCarried = """
        {"kind":"banded","axis":"depth","stack" : {"bands":[ {"material":{"kind":"solid","id":2},"thickness":1},
          {"material":{"kind":"banded","stack":{"bands":[{"material":{"kind":"solid","id":3}}],"ending":"hold"}},"thickness":2} ],"ending":"hold"},"label":"Wiese ä"}
        """;

    private const string Untouched = """{"kind":"solid","id":1,"label":"layered base_height","layers":[{"id":"ground"}]}""";

    [Test]
    public async Task Every_stored_height_and_banded_material_is_carried_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 101);
        try
        {
            long styleId, solidId, boulderId, boardId, artifactId, untouchedId, otherArtifactId;
            string recorded;
            await using (var db = TestDb.Connect())
            {
                styleId = StoredDocumentRows.Style(db, "meadow", Listed);
                solidId = StoredDocumentRows.Style(db, "plain", Untouched, "solid");
                boulderId = StoredDocumentRows.Boulder(db, Listed);
                boardId = StoredDocumentRows.Board(db, Layout);
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Layout);
                untouchedId = StoredDocumentRows.Artifact(db, "plain", "sketch_layout_json", Untouched);
                otherArtifactId = StoredDocumentRows.Artifact(db, "other", "surface_parquet", Layout);
                recorded = StoredDocumentRows.Record(db, "board", "sketch_layout_json", Layout);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 102);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(db.Execute<string>($"SELECT params_json FROM style WHERE id = {styleId}")).IsEqualTo(ListedCarried)
                    .Because("a bare list is the stack it always read as, each band and thickness as written");
                await Assert.That(db.Execute<string>($"SELECT kind FROM style WHERE id = {styleId}")).IsEqualTo("banded");
                await Assert.That(db.Execute<string>($"SELECT params_json FROM style WHERE id = {solidId}")).IsEqualTo(Untouched);
                await Assert.That(db.Execute<string>($"SELECT kind FROM style WHERE id = {solidId}")).IsEqualTo("solid");
                await Assert.That(db.Execute<string>($"SELECT rock FROM boulder_style WHERE id = {boulderId}")).IsEqualTo(ListedCarried);
                await Assert.That(db.Execute<string>($"SELECT layout_json FROM composed_board WHERE id = {boardId}")).IsEqualTo(LayoutCarried);
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(LayoutCarried)
                    .Because("a thickness is renamed where it stands, and a modifier's height and a word inside a name are not");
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

    [Test]
    public async Task An_object_stating_both_heights_stops_the_migration_with_its_rows_as_they_were()
    {
        const string both = """{"shapes":[{"id":"twice","base_height":4,"height":5}]}""";
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 101);
        long boardId = 0;
        try
        {
            await using (var db = TestDb.Connect()) boardId = StoredDocumentRows.Board(db, both);

            var stopped = false;
            try { SchemaMigrator.MigrateUp(TestDb.ConnectionString, 102); }
            catch (Exception) { stopped = true; }

            await Assert.That(stopped).IsTrue();
            await using (var after = TestDb.Connect())
                await Assert.That(after.Execute<string>($"SELECT layout_json FROM composed_board WHERE id = {boardId}")).IsEqualTo(both);
        }
        finally
        {
            await using (var db = TestDb.Connect()) db.Execute($"DELETE FROM composed_board WHERE id = {boardId}");
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
