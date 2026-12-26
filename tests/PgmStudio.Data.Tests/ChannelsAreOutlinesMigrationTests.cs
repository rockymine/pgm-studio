using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0141</c> draws a stored channel by an <c>outline</c> and gives a pool its <c>shallows</c>.</summary>
[NotInParallel]
public sealed class ChannelsAreOutlinesMigrationTests
{
    private const string Ring = "\"outline\":{\"type\":\"polygon\",\"vertices\":[[0,0],[9,0],[9,9]]}";

    [Test]
    [Arguments(""" "points":[[0,0],[9,0,4]],"radius":2.5,"ends":"Round","depth":2 """, """ "depth":2,"outline":{"type":"polyline","vertices":[[0,0],[9,0]],"radius":2.5,"ends":"round"} """)]
    [Arguments(""" "shape":"channel","points":[[0,0],[9,0]],"ends":"square" """, """ "shape":"channel","outline":{"type":"polyline","vertices":[[0,0],[9,0]],"radius":3} """)]
    [Arguments(""" "points":[[0,0],[9,0]] """, """ "outline":{"type":"polyline","vertices":[[0,0],[9,0]],"radius":3} """)]
    [Arguments($$""" "shape":"Pool",{{Ring}},"radius":6 """, $$""" "shape":"Pool",{{Ring}},"shallows":6 """)]
    [Arguments($$""" "shape":"pool",{{Ring}} """, $$""" "shape":"pool",{{Ring}} """)]
    [Arguments($$""" "shape":"pool",{{Ring}},"radius":-2 """, $$""" "shape":"pool",{{Ring}},"shallows":0 """)]
    [Arguments($$""" "shape":"basin",{{Ring}},"radius":6,"level":9 """, $$""" "shape":"basin",{{Ring}},"level":9 """)]
    public async Task A_channel_is_drawn_by_an_outline_and_a_pool_states_its_shallows(string before, string after) =>
        await Assert.That((await Carried("sketch_layout_json", Stored(before)), await Carried("refinement_json", Stored(before)))).IsEqualTo((Stored(after), Stored(after)));

    [Test]
    [Arguments(""" "points":[[0,0]],"radius":3 """)]
    [Arguments(""" "points":[],"radius":3 """)]
    [Arguments(""" "seed":4 """)]
    [Arguments(""" "points":[[0,0],[9,0]],"radius":0 """)]
    [Arguments(""" "points":[[0,0],[9,0]],"radius":-2 """)]
    public async Task A_channel_that_drew_no_water_leaves_the_document_and_the_rest_stays(string dry)
    {
        const string rest = """{"kind":"tree","id":"oak","x":1,"z":2}]}}""";
        var before = Stored(dry)[..^3] + "," + rest;
        var after = "{\"dressing\":{\"props\":[" + rest;

        await Assert.That((await Carried("sketch_layout_json", before), await Carried("refinement_json", before))).IsEqualTo((after, after));
    }

    [Test]
    public async Task A_document_without_an_old_water_keeps_every_byte()
    {
        const string current = """{ "dressing": { "props": [ { "kind": "fluid", "id": "beck", "outline": { "type": "polyline", "vertices": [[0, 0], [9, 0]], "radius": 3 } } ] } }""";
        await Assert.That(await Carried("sketch_layout_json", current)).IsEqualTo(current);
    }

    private static string Stored(string fields) => "{\"dressing\":{\"props\":[{\"kind\":\"fluid\",\"id\":\"beck\"," + fields.Trim() + "}]}}";

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 139);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 141);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
