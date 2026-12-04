using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0097</c> gives a stored copied recipe whose body is a cut library row's that row's cut, makes every other
/// copied recipe a schematic with the placements wearing it, and leaves a document holding no copied recipe byte
/// for byte; a recorded document is rewritten under the hash of its new bytes. Rolls the schema back and forward,
/// so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class HandBuiltBodiesAreSchematicsMigrationTests
{
    private const string Cut = "[[0,0,0,17,0],[0,1,0,18,0]]";
    private const string Planked = "[[0,0,0,5,0],[1,0,0,5,0],[1,1,0,17,0],[1,2,0,18,0]]";
    private const string Plankless = "[[0,0,0,17,0],[0,1,0,18,0]]";
    private const string HandBuilt = "[[0,0,0,4,0],[0,1,0,85,0]]";

    private const string Layout = $$$"""
        {"dressing":{"styles":{
          "pulled":{"kind":"tree","form":"copied","body":{{{Cut}}},"builder":"rockymine"},
          "made":{"kind":"tree","form":"copied","species":"oak","height":9,"body":{{{HandBuilt}}},"builder":"carpenter"},
          "oak":{"kind":"tree","form":"template","species":"oak","height":12}},
         "props":[
          {"kind":"tree","id":"a","x":1,"z":1,"seed":1,"style":"pulled"},
          {"kind":"tree","id":"b","x":5,"z":5,"seed":1,"style":"made"},
          {"kind":"tree","id":"c","x":9,"z":9,"seed":1,"style":"oak"}]}}
        """;

    private const string Plain = """{"dressing":{"styles":{"oak":{"kind":"tree","species":"oak"}},"props":[]}}""";

    [Test]
    public async Task A_cut_body_keeps_its_tree_and_a_hand_built_one_becomes_a_schematic()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 96);
        try
        {
            long board, plain;
            string recorded;
            await using (var db = TestDb.Connect())
            {
                db.Execute("INSERT INTO tree_style (name, form, height, body, cut_world, cut_x, cut_y, cut_z, cut_at, created_at) VALUES "
                           + $"('oak-1', 'copied', 2, '{Cut}', 'tree-showcase', 8, 1, -493, '2026-05-01 10:00:00', NOW()), "
                           + $"('oak-2', 'copied', 3, '{Planked}', 'tree-showcase', 20, 1, -493, NULL, NOW())");
                db.Execute("INSERT INTO map (slug) VALUES ('board')");
                board = Artifact(db, db.Execute<long>("SELECT LAST_INSERT_ID()"), Layout);
                db.Execute("INSERT INTO map (slug) VALUES ('plain')");
                plain = Artifact(db, db.Execute<long>("SELECT LAST_INSERT_ID()"), Plain);
                recorded = Record(db, "board", Layout);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 97);

            await using (var db = TestDb.Connect())
            {
                var styles = Read(db, board)["dressing"]!["styles"]!.AsObject();
                var pulled = styles["pulled"]!.AsObject();
                await Assert.That(pulled["kind"]!.GetValue<string>()).IsEqualTo("tree");
                await Assert.That(pulled["form"]!.GetValue<string>()).IsEqualTo("copied");
                await Assert.That(pulled["cut"]!["world"]!.GetValue<string>()).IsEqualTo("tree-showcase");
                await Assert.That((pulled["cut"]!["x"]!.GetValue<int>(), pulled["cut"]!["z"]!.GetValue<int>())).IsEqualTo((8, -493));
                await Assert.That(pulled["cut"]!["at"]).IsNotNull();

                await Assert.That(JsonNode.DeepEquals(styles["made"], JsonNode.Parse(
                    $$$"""{"kind":"schematic","body":{{{HandBuilt}}},"builder":"carpenter"}"""))).IsTrue();
                await Assert.That(styles["oak"]!["kind"]!.GetValue<string>()).IsEqualTo("tree");

                var kinds = Read(db, board)["dressing"]!["props"]!.AsArray()
                    .Select(prop => (prop!["id"]!.GetValue<string>(), prop["kind"]!.GetValue<string>())).ToList();
                await Assert.That(kinds).IsEquivalentTo([("a", "tree"), ("b", "schematic"), ("c", "tree")]);

                await Assert.That(Encoding.UTF8.GetString(Data(db, plain))).IsEqualTo(Plain);

                var history = db.Execute<string>(
                    "SELECT blob_hash FROM map_change_document d JOIN map_change c ON c.id = d.change_id "
                    + "WHERE c.map_slug = 'board' AND c.number = 1 AND d.kind = 'sketch_layout_json'");
                await Assert.That(history).IsNotEqualTo(recorded).Because("the recorded layout is stored under its new bytes");
                var kept = JsonNode.Parse(Gunzip(db.Execute<byte[]>($"SELECT data FROM document_blob WHERE hash = '{history}'")))!;
                await Assert.That(kept["dressing"]!["styles"]!["made"]!["kind"]!.GetValue<string>()).IsEqualTo("schematic");
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    /// <summary>A stored body cut with the planks it stood on, or without them, matches the library row cut the
    /// other way: the two are one tree once the planks are left out and each is moved to its own lowest corner.</summary>
    [Test]
    public async Task A_body_matches_its_cut_with_or_without_its_planks()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 96);
        try
        {
            long board;
            await using (var db = TestDb.Connect())
            {
                db.Execute("INSERT INTO tree_style (name, form, height, body, cut_world, cut_x, cut_y, cut_z, created_at) VALUES "
                           + $"('oak-2', 'copied', 3, '{Planked}', 'tree-showcase', 20, 1, -493, NOW())");
                db.Execute("INSERT INTO map (slug) VALUES ('board')");
                board = Artifact(db, db.Execute<long>("SELECT LAST_INSERT_ID()"),
                    $$$"""{"dressing":{"styles":{"bare":{"kind":"tree","form":"copied","body":{{{Plankless}}}}},"props":[]}}""");
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 97);

            await using (var db = TestDb.Connect())
            {
                var bare = Read(db, board)["dressing"]!["styles"]!["bare"]!;
                await Assert.That(bare["kind"]!.GetValue<string>()).IsEqualTo("tree");
                await Assert.That(bare["cut"]!["x"]!.GetValue<int>()).IsEqualTo(20);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    private static long Artifact(DataConnection db, long map, string json)
    {
        db.Execute("INSERT INTO map_artifact (map_id, kind, data) VALUES (@map, 'sketch_layout_json', @data)",
            new DataParameter("map", map), new DataParameter("data", Encoding.UTF8.GetBytes(json)));
        return db.Execute<long>("SELECT LAST_INSERT_ID()");
    }

    // A change on the slug that wrote the layout, kept the way the change log keeps it.
    private static string Record(DataConnection db, string slug, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        db.Execute("INSERT INTO map_change_sequence (map_slug, last_number) VALUES (@slug, 1)", new DataParameter("slug", slug));
        db.Execute("INSERT INTO map_change (map_slug, number, created_at) VALUES (@slug, 1, UTC_TIMESTAMP())",
            new DataParameter("slug", slug));
        var change = db.Execute<long>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO document_blob (hash, data, length) VALUES (@hash, @data, @length)",
            new DataParameter("hash", hash), new DataParameter("data", Gzip(bytes)), new DataParameter("length", (long)bytes.Length));
        db.Execute("INSERT INTO map_change_document (change_id, kind, blob_hash) VALUES (@change, 'sketch_layout_json', @hash)",
            new DataParameter("change", change), new DataParameter("hash", hash));
        return hash;
    }

    private static byte[] Data(DataConnection db, long artifact)
        => db.Execute<byte[]>($"SELECT data FROM map_artifact WHERE id = {artifact}");

    private static JsonObject Read(DataConnection db, long artifact)
        => (JsonObject)JsonNode.Parse(Encoding.UTF8.GetString(Data(db, artifact)))!;

    private static byte[] Gzip(byte[] data)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(data);
        return packed.ToArray();
    }

    private static string Gunzip(byte[] data)
    {
        using var gzip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
