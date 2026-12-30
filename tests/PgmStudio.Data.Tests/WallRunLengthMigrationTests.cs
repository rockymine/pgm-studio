using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0100</c> renames <c>width</c> to <c>length</c> in every run of every stored <c>wallRun</c> and
/// <c>wallDiagonal</c> — in a library style, a boulder's rock, a composed board, a map's JSON documents and the
/// documents its changes recorded — at any depth, leaving every other <c>width</c>, every number and every byte
/// around the key as it was. Rolls the schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class WallRunLengthMigrationTests
{
    // A run nested inside a band of another stack, spacing the serializer would never write, a window's width
    // beside it, and a string quoting the old spelling.
    private const string Nested = """
        {"kind":"layered","label":"Wände \"width\":2","stack":{"bands":[{"material":{"runs" : [ {"material":{"kind":"solid","id":1},
          "width" : 3},{"width":2,"material":{"kind":"wallDiagonal","slope":1,"runs":[{"material":{"kind":"solid","id":2},"width":1}]}}],
          "kind":"wallRun"},"thickness":2}]},"window":{"width":2,"height":3},"runs":[{"width":9}]}
        """;

    private const string NestedCarried = """
        {"kind":"layered","label":"Wände \"width\":2","stack":{"bands":[{"material":{"runs" : [ {"material":{"kind":"solid","id":1},
          "length" : 3},{"length":2,"material":{"kind":"wallDiagonal","slope":1,"runs":[{"material":{"kind":"solid","id":2},"length":1}]}}],
          "kind":"wallRun"},"thickness":2}]},"window":{"width":2,"height":3},"runs":[{"width":9}]}
        """;

    private const string Untouched = """{"kind":"frame","runs":[{"width":4}],"doorway":{"width":2}}""";

    private const string Layout =
        """{"layers":[{"shapes":[{"width":40,"material":{"kind":"wallRun","runs":[{"material":{"kind":"solid","id":1},"width":5}]}}]}],"name":"Wiese ä"}""";

    private const string LayoutCarried =
        """{"layers":[{"shapes":[{"width":40,"material":{"kind":"wallRun","runs":[{"material":{"kind":"solid","id":1},"length":5}]}}]}],"name":"Wiese ä"}""";

    [Test]
    public async Task Every_stored_run_states_its_length_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 99);
        try
        {
            long styleId, untouchedId, boulderId, boardId, artifactId, otherArtifactId, brokenId;
            string recorded;
            await using (var db = TestDb.Connect())
            {
                styleId = StoredDocumentRows.Style(db, "nested", Nested);
                untouchedId = StoredDocumentRows.Style(db, "untouched", Untouched);
                boulderId = StoredDocumentRows.Boulder(db, Nested);
                boardId = StoredDocumentRows.Board(db, Layout);
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Layout);
                otherArtifactId = StoredDocumentRows.Artifact(db, "other", "surface_parquet", Layout);
                brokenId = StoredDocumentRows.Artifact(db, "broken", "sketch_layout_json", "\"runs\" {" + Layout);
                recorded = StoredDocumentRows.Record(db, "board", "sketch_layout_json", Layout);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 100);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(db.Execute<string>($"SELECT params_json FROM style WHERE id = {styleId}"))
                    .IsEqualTo(NestedCarried).Because("a run at every depth is carried, and a window, a string and a kindless list are not");
                await Assert.That(db.Execute<string>($"SELECT params_json FROM style WHERE id = {untouchedId}")).IsEqualTo(Untouched);
                await Assert.That(db.Execute<string>($"SELECT rock FROM boulder_style WHERE id = {boulderId}")).IsEqualTo(NestedCarried);
                await Assert.That(db.Execute<string>($"SELECT layout_json FROM composed_board WHERE id = {boardId}")).IsEqualTo(LayoutCarried);
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(LayoutCarried);
                await Assert.That(StoredDocumentRows.Data(db, otherArtifactId)).IsEqualTo(Layout).Because("only a map's JSON documents are read");
                await Assert.That(StoredDocumentRows.Data(db, brokenId)).IsEqualTo("\"runs\" {" + Layout).Because("a document that is not JSON is left alone");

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

/// <summary>The rows a stored-document migration test seeds and reads back: one of each place the studio keeps a
/// JSON document.</summary>
internal static class StoredDocumentRows
{
    public static long Style(DataConnection db, string name, string json, string kind = "layered")
    {
        db.Execute("INSERT INTO style (name, kind, params_json, created_at) VALUES (@name, @kind, @json, NOW())",
            new DataParameter("name", name), new DataParameter("kind", kind), new DataParameter("json", json));
        return db.Execute<long>("SELECT LAST_INSERT_ID()");
    }

    public static long Boulder(DataConnection db, string json)
    {
        db.Execute("INSERT INTO boulder_style (name, rock) VALUES ('rock', @json)", new DataParameter("json", json));
        return db.Execute<long>("SELECT LAST_INSERT_ID()");
    }

    public static long Board(DataConnection db, string layout, string intent = "{}")
    {
        db.Execute("INSERT INTO composed_board (composer_version, band, symmetry, cell, seed, score, wool_count, wools, "
                   + "hub, frontline, card_json, layout_json, intent_json, svg, created_at) VALUES ('v', 'b', 'rot_180', 5, "
                   + "1, 0, 2, ',i,l,', 'i', 'u', '{}', @layout, @intent, '', NOW())",
            new DataParameter("layout", layout), new DataParameter("intent", intent));
        return db.Execute<long>("SELECT LAST_INSERT_ID()");
    }

    public static long Artifact(DataConnection db, string slug, string kind, string json)
    {
        db.Execute("INSERT INTO map (slug) VALUES (@slug)", new DataParameter("slug", slug));
        var map = db.Execute<long>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO map_artifact (map_id, kind, data) VALUES (@map, @kind, @data)",
            new DataParameter("map", map), new DataParameter("kind", kind), new DataParameter("data", Encoding.UTF8.GetBytes(json)));
        return db.Execute<long>("SELECT LAST_INSERT_ID()");
    }

    public static long Beside(DataConnection db, long artifact, string kind, string json)
    {
        db.Execute("INSERT INTO map_artifact (map_id, kind, data) SELECT map_id, @kind, @data FROM map_artifact WHERE id = @id",
            new DataParameter("kind", kind), new DataParameter("data", Encoding.UTF8.GetBytes(json)), new DataParameter("id", artifact));
        return db.Execute<long>("SELECT LAST_INSERT_ID()");
    }

    public static string Record(DataConnection db, string slug, string kind, string json, int number = 1)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        db.Execute("INSERT INTO map_change (map_slug, number, created_at) VALUES (@slug, @number, UTC_TIMESTAMP())",
            new DataParameter("slug", slug), new DataParameter("number", number));
        var change = db.Execute<long>("SELECT LAST_INSERT_ID()");
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(bytes);
        db.Execute("INSERT IGNORE INTO document_blob (hash, data, length) VALUES (@hash, @data, @length)",
            new DataParameter("hash", hash), new DataParameter("data", packed.ToArray()), new DataParameter("length", (long)bytes.Length));
        db.Execute("INSERT INTO map_change_document (change_id, kind, blob_hash) VALUES (@change, @kind, @hash)",
            new DataParameter("change", change), new DataParameter("kind", kind), new DataParameter("hash", hash));
        return hash;
    }

    public static string Data(DataConnection db, long artifact)
        => Encoding.UTF8.GetString(db.Execute<byte[]>($"SELECT data FROM map_artifact WHERE id = {artifact}"));

    public static string Blob(DataConnection db, string hash)
    {
        using var gzip = new GZipStream(new MemoryStream(db.Execute<byte[]>($"SELECT data FROM document_blob WHERE hash = '{hash}'")),
            CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
