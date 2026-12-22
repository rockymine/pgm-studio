using System.Text;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0116</c> moves each wool copy standing where its wool turned as a block, and leaves every other wool as it was.</summary>
[NotInParallel]
public sealed class WoolCopiesTurnAsPointsMigrationTests
{
    private const string Layout = """{"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers":[]}""";

    private static string Wools(string copy, string symmetry = "") => $$$"""
        {{{{symmetry}}}"wools":[{"stamp":{"kind":"woolRoom","unit":"added-1","image":0},"spawn":{"x":33,"y":9,"z":61}},{"stamp":{"kind":"woolRoom","unit":"added-1","image":1},"spawn":{{{copy}}}}]}
        """;

    [Test]
    public async Task A_copy_turned_as_a_block_moves_to_the_point_and_nothing_else_changes()
    {
        var turnedAsBlock = Wools("""{"x":-34,"y":9,"z":-62}""");
        var turnedAsPoint = Wools("""{"x":-33,"y":9,"z":-61}""");
        var movedByHand = Wools("""{"x":-40,"y":9,"z":-62}""");
        var stated = Wools("""{"x":-34,"y":9,"z":61}""", "\"symmetry\":{\"mode\":\"mirror_x\",\"centerX\":0,\"centerZ\":2.5},");

        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 115);
        try
        {
            long turned, moved, ownSymmetry;
            await using (var db = TestDb.Connect())
            {
                turned = Board(db, "turned", turnedAsBlock);
                moved = Board(db, "moved", movedByHand);
                ownSymmetry = StoredDocumentRows.Artifact(db, "scanned", "map_intent_json", stated);
                StoredDocumentRows.Record(db, "turned", "map_intent_json", turnedAsBlock);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 116);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(StoredDocumentRows.Data(db, turned)).IsEqualTo(turnedAsPoint);
                await Assert.That(StoredDocumentRows.Data(db, moved)).IsEqualTo(movedByHand);
                await Assert.That(StoredDocumentRows.Data(db, ownSymmetry)).IsEqualTo(stated.Replace("-34", "-33", StringComparison.Ordinal));
                var recorded = db.Execute<string>("SELECT blob_hash FROM map_change_document LIMIT 1");
                await Assert.That(StoredDocumentRows.Blob(db, recorded)).IsEqualTo(turnedAsPoint);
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
