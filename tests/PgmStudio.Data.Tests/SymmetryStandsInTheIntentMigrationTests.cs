using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0118</c> moves a map's symmetry from its sketch into its intent, in what is stored and in every change.</summary>
[NotInParallel]
public sealed class SymmetryStandsInTheIntentMigrationTests
{
    private const string Turned = """{"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0.5},"bbox":{"min_x":-20}},"layers":[]}""";
    private const string TurnedBare = """{"setup":{"bbox":{"min_x":-20}},"layers":[]}""";
    private const string Mirrored = """{"layers":[],"setup":{"bbox":{"min_x":-20},"center":{"cx":4,"cz":0},"mirror_mode":"mirror_x"}}""";
    private const string MirroredBare = """{"layers":[],"setup":{"bbox":{"min_x":-20}}}""";
    private const string Unset = """{"layers":[]}""";
    private const string Intent = """{"teams":[]}""";
    private const string Own = """{"symmetry":{"mode":"mirror_z","centerX":0,"centerZ":0},"teams":[]}""";

    private const string TurnedSymmetry = """
        "symmetry":{"mode":"rot_180","centerX":0,"centerZ":0.5}
        """;
    private const string MirroredSymmetry = """
        "symmetry":{"mode":"mirror_x","centerX":4,"centerZ":0}
        """;

    [Test]
    public async Task A_sketch_loses_its_symmetry_to_an_intent_that_states_none()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 117);
        try
        {
            await using (var db = TestDb.Connect())
            {
                Map(db, "stated-by-the-sketch", Turned, Intent);
                Map(db, "stated-by-both", Turned, Own);
                Map(db, "stated-by-neither", Unset, null);
                StoredDocumentRows.Board(db, Mirrored, Intent);
                StoredDocumentRows.Record(db, "changed", "sketch_layout_json", Turned, 1);
                StoredDocumentRows.Record(db, "changed", "map_intent_json", Intent, 2);
                StoredDocumentRows.Record(db, "changed", "sketch_layout_json", Turned, 3);
                StoredDocumentRows.Record(db, "changed", "sketch_layout_json", Mirrored, 4);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 118);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(Kept(db, "stated-by-the-sketch")).IsEqualTo((TurnedBare, $$"""{{{TurnedSymmetry}},"teams":[]}"""));
                await Assert.That(Kept(db, "stated-by-both")).IsEqualTo((TurnedBare, Own));
                await Assert.That(Kept(db, "stated-by-neither")).IsEqualTo((Unset, """{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0}}"""));
                await Assert.That(db.Execute<string>("SELECT layout_json FROM composed_board")).IsEqualTo(MirroredBare);
                await Assert.That(db.Execute<string>("SELECT intent_json FROM composed_board")).IsEqualTo($$"""{{{MirroredSymmetry}},"teams":[]}""");

                await Assert.That(Recorded(db, 1)).IsEquivalentTo(new[] { TurnedBare, $$"""{{{TurnedSymmetry}}}""" });
                await Assert.That(Recorded(db, 2)).IsEquivalentTo(new[] { $$"""{{{TurnedSymmetry}},"teams":[]}""" });
                await Assert.That(Recorded(db, 3)).IsEquivalentTo(new[] { TurnedBare }).Because("the symmetry did not change with it");
                await Assert.That(Recorded(db, 4)).IsEquivalentTo(new[] { MirroredBare, $$"""{{{MirroredSymmetry}},"teams":[]}""" });
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    private static void Map(DataConnection db, string slug, string layout, string? intent)
    {
        var artifact = StoredDocumentRows.Artifact(db, slug, "sketch_layout_json", layout);
        if (intent is not null)
            db.Execute($"INSERT INTO map_artifact (map_id, kind, data) SELECT map_id, 'map_intent_json', @data FROM map_artifact WHERE id = {artifact}",
                new DataParameter("data", System.Text.Encoding.UTF8.GetBytes(intent)));
    }

    private static (string Layout, string Intent) Kept(DataConnection db, string slug)
    {
        string Of(string kind) => StoredDocumentRows.Data(db, db.Execute<long>(
            $"SELECT a.id FROM map_artifact a JOIN map m ON m.id = a.map_id WHERE m.slug = '{slug}' AND a.kind = '{kind}'"));
        return (Of("sketch_layout_json"), Of("map_intent_json"));
    }

    private static List<string> Recorded(DataConnection db, int number) =>
        [.. db.Query<string>($"SELECT blob_hash FROM map_change_document d JOIN map_change c ON c.id = d.change_id WHERE c.number = {number}")
            .ToList().Select(hash => StoredDocumentRows.Blob(db, hash))];
}
