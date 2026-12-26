using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0142</c> gives the outline of a stored fluid its <c>rough</c> edge.</summary>
[NotInParallel]
public sealed class WatersStateTheirRoughMigrationTests
{
    private const string Round = "\"type\":\"ellipse\",\"center_x\":0,\"center_z\":0,\"radius\":12,\"radius_z\":8";

    [Test]
    [Arguments("\"form\":\"canal\",\"edge\":0.8,\"seed\":4,", 3, "", 3, null)]
    [Arguments("\"seed\":4,", 3, "", 3, null)]
    [Arguments("", 3, "", 3, null)]
    [Arguments("\"form\":\"Natural\",\"edge\":1,\"seed\":4,", 4, "", 4, "5,\"share\":0.25,\"seed\":4")]
    [Arguments("\"form\":\"natural\",", 1, "", 1, "5,\"share\":0.5,\"seed\":0")]
    [Arguments("\"form\":\"natural\",\"edge\":2.5,", 5, "", 5, "5,\"share\":0.3,\"seed\":0")]
    [Arguments("\"form\":\"natural\",\"edge\":0,", 4, "", 4, null)]
    [Arguments("\"depth\":3,\"form\":\"stream\",\"seed\":4,", 5, "\"depth\":2.2,", 4, "8,\"share\":0.4,\"seed\":4")]
    [Arguments("\"depth\":3,\"form\":\"stream\",", 10, "\"depth\":2.2,", 8, "8,\"share\":0.3,\"seed\":0")]
    public async Task A_channel_states_its_rough_edge(string before, double radius, string after, double carried, string? rough)
    {
        string Line(double half, string? edge) => "\"outline\":{\"type\":\"polyline\",\"vertices\":[[0,0],[40,0]],\"radius\":" + half + Rough(edge) + "}";
        await Assert.That(await Carried(before + Line(radius, null))).IsEqualTo(Stored(after + Line(carried, rough)));
    }

    [Test]
    [Arguments("pool", "\"edge\":2,\"seed\":4,", "5,\"share\":0.125,\"seed\":4")]
    [Arguments("basin", "\"seed\":3,", "5,\"share\":0.05,\"seed\":3")]
    [Arguments("Basin", "\"edge\":0,\"form\":\"stream\",", null)]
    [Arguments("pool", "", "5,\"share\":0.05,\"seed\":0")]
    public async Task A_pond_states_its_rough_edge_as_a_share_of_its_deepest_place(string shape, string words, string? rough)
    {
        string Pond(string? edge) => "\"shape\":\"" + shape + "\",\"outline\":{" + Round + Rough(edge) + "}";
        var carried = await Carried(words + Pond(null));

        if (rough is null) await Assert.That(carried).IsEqualTo(Stored(Pond(null)));
        else await Assert.That(Math.Abs(ShareOf(carried) - ShareOf(Pond(rough)))).IsLessThan(0.01).Because(carried);
    }

    [Test]
    public async Task A_square_pond_has_its_middle_ten_blocks_from_every_side()
    {
        var carried = await Carried("\"shape\":\"pool\",\"edge\":2,\"outline\":{\"type\":\"rectangle\",\"min_x\":0,\"min_z\":0,\"max_x\":21,\"max_z\":21}");
        await Assert.That(ShareOf(carried)).IsEqualTo(0.095);
    }

    /// <summary>A curved side bulges past its corners, so the middle lies deeper than the corners alone say.</summary>
    [Test]
    public async Task A_curved_pond_counts_its_bulges()
    {
        string Pond(string controls) => "\"shape\":\"pool\",\"edge\":2,\"outline\":{\"type\":\"polygon\",\"vertices\":[[0,0],[20,0],[20,20],[0,20]]" + controls + "}";
        const string bulge = ",\"controls\":{\"0\":{\"in\":[-12,6],\"out\":[6,-12]},\"2\":{\"in\":[32,14],\"out\":[14,32]}}";

        await Assert.That(ShareOf(await Carried(Pond(bulge)))).IsLessThan(ShareOf(await Carried(Pond(""))));
    }

    [Test]
    [Arguments("[[0,0],[\"20\",0],[20,20]]")]
    [Arguments("[[0,0],[null,0],[20,20]]")]
    [Arguments("[[0,0],null,[20,20]]")]
    [Arguments("null")]
    [Arguments("4")]
    public async Task A_pond_whose_outline_cannot_be_read_keeps_it(string vertices)
    {
        var outline = "\"shape\":\"pool\",\"outline\":{\"type\":\"polygon\",\"vertices\":" + vertices + "}";
        await Assert.That(await Carried("\"edge\":2," + outline)).IsEqualTo(Stored(outline));
    }

    private static double ShareOf(string document) =>
        double.Parse(document[(document.IndexOf("\"share\":", StringComparison.Ordinal) + 8)..].Split(',', '}')[0], System.Globalization.CultureInfo.InvariantCulture);

    private static string Rough(string? edge) => edge is null ? "" : ",\"rough\":{\"cell\":" + edge + "}";

    private static string Stored(string fields) => "{\"dressing\":{\"props\":[{\"kind\":\"fluid\",\"id\":\"beck\"," + fields + "}]}}";

    private static async Task<string> Carried(string fields)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 141);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Stored(fields));
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 142);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
