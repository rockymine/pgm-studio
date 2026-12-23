using System.Text;
using LinqToDB.Data;
using PgmStudio.Geom;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0117</c> moves each copied pair of wall chests onto the images of the authored pair, and leaves a chest somebody moved as it was.</summary>
[NotInParallel]
public sealed class WallChestsTurnWithTheirWallMigrationTests
{
    private const string Layout = """{"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers":[]}""";

    private static string Pair(Column first, Column second) => $$$"""
        {"structures":{"walls":[],"chests":[{"x":-4,"z":106,"facing":"north","stamp":{"kind":"chest","unit":"0-0","image":0}},{"x":0,"z":106,"facing":"north","stamp":{"kind":"chest","unit":"0-1","image":0}},{"x":{{{first.X}}},"z":{{{first.Z}}},"facing":"south","stamp":{"kind":"chest","unit":"0-0","image":1}},{"x":{{{second.X}}},"z":{{{second.Z}}},"facing":"south","stamp":{"kind":"chest","unit":"0-1","image":1}}]}}
        """;

    [Test]
    public async Task A_copied_pair_counted_from_the_low_end_moves_onto_its_images()
    {
        var counted = Pair((0, -107), (4, -107));
        var turned = Pair((3, -107), (-1, -107));
        var movedByHand = Pair((0, -107), (9, -107));

        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 116);
        try
        {
            long map, hand, composed;
            await using (var db = TestDb.Connect())
            {
                map = Board(db, "counted", counted);
                hand = Board(db, "hand", movedByHand);
                composed = StoredDocumentRows.Board(db, Layout, counted);
                StoredDocumentRows.Record(db, "counted", "map_intent_json", counted);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 117);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(StoredDocumentRows.Data(db, map)).IsEqualTo(turned);
                await Assert.That(StoredDocumentRows.Data(db, hand)).IsEqualTo(movedByHand);
                await Assert.That(db.Execute<string>($"SELECT intent_json FROM composed_board WHERE id = {composed}")).IsEqualTo(turned);
                await Assert.That(StoredDocumentRows.Blob(db, db.Execute<string>("SELECT blob_hash FROM map_change_document LIMIT 1"))).IsEqualTo(turned);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    // A map whose sketch states its symmetry and whose intent is given; answers the intent's row.
    private static long Board(DataConnection db, string slug, string intent)
    {
        var artifact = StoredDocumentRows.Artifact(db, slug, "map_intent_json", intent);
        db.Execute($"INSERT INTO map_artifact (map_id, kind, data) SELECT map_id, 'sketch_layout_json', @data FROM map_artifact WHERE id = {artifact}",
            new DataParameter("data", Encoding.UTF8.GetBytes(Layout)));
        return artifact;
    }
}
