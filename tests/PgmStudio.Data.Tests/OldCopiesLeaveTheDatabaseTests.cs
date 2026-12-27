using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// A kept document no change names goes, with <c>M0150</c> once and with every rewrite of the stored documents. Rolls
/// the schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class OldCopiesLeaveTheDatabaseTests
{
    private const string Named = """{"word":"old","map":"first"}""";
    private const string Other = """{"word":"old","map":"second"}""";

    [Test]
    public async Task The_migration_takes_only_what_no_change_names()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 149);
        try
        {
            await using (var db = TestDb.Connect())
            {
                Record(db, "first", Named);
                Record(db, "second", Other);
                Keep(db, """{"word":"stale"}""");
            }
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 150);
            await using (var db = TestDb.Connect())
            {
                await Assert.That(Documents(db)).IsEquivalentTo(new[] { Named, Other });
                await Assert.That(Unnamed(db)).IsEqualTo(0);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    [Test]
    public async Task A_rewrite_of_the_stored_documents_leaves_no_old_copy()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 148);
        try
        {
            await using (var db = TestDb.Connect())
            {
                Record(db, "first", Swaying("first"));
                Record(db, "second", Swaying("second"));
            }
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 149);
            await using (var db = TestDb.Connect())
            {
                var opened = Documents(db);
                await Assert.That(opened.Count).IsEqualTo(2);
                await Assert.That(opened.Any(document => document.Contains("sag"))).IsFalse();
                await Assert.That(Unnamed(db)).IsEqualTo(0);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    // A document M0149 rewrites.
    private static string Swaying(string map) => $$"""{"map":"{{map}}","modifiers":[{"id":"m","op":"raise","sag":0}]}""";

    // Every change's document as it opens, by the hash the change names.
    private static List<string> Documents(DataConnection db) => [.. db.Query<byte[]>(
        "SELECT b.data FROM map_change_document d JOIN document_blob b ON b.hash = d.blob_hash").Select(Gunzip)];

    private static long Unnamed(DataConnection db) => db.Execute<long>(
        "SELECT COUNT(*) FROM document_blob b WHERE NOT EXISTS (SELECT 1 FROM map_change_document d WHERE d.blob_hash = b.hash)");

    private static string Keep(DataConnection db, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        db.Execute("INSERT INTO document_blob (hash, data, length) VALUES (@hash, @data, @length)",
            new DataParameter("hash", hash), new DataParameter("data", Gzip(bytes)), new DataParameter("length", (long)bytes.Length));
        return hash;
    }

    private static void Record(DataConnection db, string slug, string json)
    {
        var hash = Keep(db, json);
        db.Execute("INSERT INTO map_change (map_slug, number, created_at) VALUES (@slug, 1, UTC_TIMESTAMP())",
            new DataParameter("slug", slug));
        var change = db.Execute<long>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO map_change_document (change_id, kind, blob_hash) VALUES (@change, 'map_intent_json', @hash)",
            new DataParameter("change", change), new DataParameter("hash", hash));
    }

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
