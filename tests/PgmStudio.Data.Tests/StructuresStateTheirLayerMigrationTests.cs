using System.Security.Cryptography;
using System.Text;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0103</c> writes a stored <c>structures.layer</c> onto every structure that names none and takes the
/// board-wide member out, with every other byte as it was. Rolls the schema back and forward, so it runs apart
/// from every other database test.
/// </summary>
[NotInParallel]
public sealed class StructuresStateTheirLayerMigrationTests
{
    // A layer stated last, after four lists: one entry already naming a layer, one empty, and a wool naming its own.
    private const string Named = """
        {"wools":[{"id":"w","layer":"ground"}],"structures":{"redstoneLines":[{"x1":1,"z1":2,"x2":3,"z2":2}],
         "ironCubes":[{}],"walls":[{"points":[[0,0],[0,4]],"topY":5,"layer":"deck"}],"chests":[ {"x":1,"z":1,"facing":"+z"} ],
         "layer" : "enclosure lane"}}
        """;

    private const string NamedCarried = """
        {"wools":[{"id":"w","layer":"ground"}],"structures":{"redstoneLines":[{"layer":"enclosure lane","x1":1,"z1":2,"x2":3,"z2":2}],
         "ironCubes":[{"layer":"enclosure lane"}],"walls":[{"points":[[0,0],[0,4]],"topY":5,"layer":"deck"}],"chests":[ {"layer":"enclosure lane","x":1,"z":1,"facing":"+z"} ]}}
        """;

    // A layer of null stated first, and one stated alone.
    private const string Unnamed = """{"structures":{"layer":null, "walls":[{"topY":5}]},"other":{"structures":{"layer":"x"}}}""";

    private const string UnnamedCarried = """{"structures":{"walls":[{"topY":5}]},"other":{"structures":{}}}""";

    private const string Untouched = """{"structures":{"walls":[]},"layer":"ground"}""";

    [Test]
    public async Task A_stored_board_wide_layer_is_carried_onto_every_structure_naming_none()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 102);
        try
        {
            long namedId, unnamedId, untouchedId;
            string recorded;
            await using (var db = TestDb.Connect())
            {
                namedId = StoredDocumentRows.Artifact(db, "board", "map_intent_json", Named);
                unnamedId = StoredDocumentRows.Artifact(db, "other", "map_intent_json", Unnamed);
                untouchedId = StoredDocumentRows.Artifact(db, "plain", "map_intent_json", Untouched);
                recorded = StoredDocumentRows.Record(db, "board", "map_intent_json", Named);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 103);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(StoredDocumentRows.Data(db, namedId)).IsEqualTo(NamedCarried)
                    .Because("every structure naming no layer takes the board's, and one naming its own keeps it");
                await Assert.That(StoredDocumentRows.Data(db, unnamedId)).IsEqualTo(UnnamedCarried);
                await Assert.That(StoredDocumentRows.Data(db, untouchedId)).IsEqualTo(Untouched);

                var history = db.Execute<string>("SELECT blob_hash FROM map_change_document WHERE kind = 'map_intent_json'");
                await Assert.That(history).IsNotEqualTo(recorded);
                await Assert.That(StoredDocumentRows.Blob(db, history)).IsEqualTo(NamedCarried);
                await Assert.That(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(NamedCarried)))).IsEqualTo(history);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
