using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FluentMigrator;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Takes the symmetry out of every stored sketch, and states it in the intent where that stated none.</summary>
[Migration(118, "The symmetry of a map is stated once, in its intent")]
public sealed class M0118_SymmetryStandsInTheIntent : Migration
{
    private const string LayoutKind = "sketch_layout_json", IntentKind = "map_intent_json";
    private static readonly string[] Retired = ["mirror_mode", "center"];

    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        CarryMaps(conn, tx);
        CarryChanges(conn, tx);
        CarryComposed(conn, tx);
    });

    public override void Down() { }

    /// <summary>A stored sketch without its symmetry; the sketch itself where it states none.</summary>
    internal static string Bare(string layout) => StoredJson.Carry(layout, (root, edits) =>
    {
        if (root.Member("setup") is not { Value.IsObject: true } setup) return;
        if (setup.Value.Members.All(member => Retired.Contains(member.Name))) edits.Remove(root, setup);
        else edits.Remove(setup.Value, Retired);
    }) ?? layout;

    /// <summary>An intent stating <paramref name="board"/> where it stated no symmetry of its own.</summary>
    internal static string Stating(string intent, Fold board) => StoredJson.Carry(intent, (root, edits) =>
    {
        if (!root.IsObject || root.Member("symmetry") is { Value.IsObject: true }) return;
        var stated = string.Create(CultureInfo.InvariantCulture,
            $$"""{"mode":"{{board.Mode.Word()}}","centerX":{{board.CenterX}},"centerZ":{{board.CenterZ}}}""");
        if (root.Member("symmetry") is { } empty) edits.Replace(empty.Value, stated);
        else edits.Insert(root.Start + 1, $"\"symmetry\":{stated}{(root.Members.Count > 0 ? "," : "")}");
    }) ?? intent;

    private static void CarryMaps(IDbConnection conn, IDbTransaction tx)
    {
        var maps = new List<(long Map, long Id, long Revision, string Layout, long? IntentId, string Intent)>();
        using (var select = StoredJson.Command(conn, tx,
                   "SELECT l.map_id, l.id, l.revision, l.data, i.id, i.data FROM map_artifact l "
                   + "LEFT JOIN map_artifact i ON i.map_id = l.map_id AND i.kind = @intent WHERE l.kind = @layout",
                   [("@intent", IntentKind), ("@layout", LayoutKind)]))
        using (var reader = select.ExecuteReader())
            while (reader.Read())
                maps.Add((reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), Text(reader, 3),
                          reader.IsDBNull(4) ? null : reader.GetInt64(4), reader.IsDBNull(5) ? "{}" : Text(reader, 5)));
        foreach (var map in maps)
        {
            var intent = Encoding.UTF8.GetBytes(Stating(map.Intent, StoredSymmetry.OfLayout(map.Layout)));
            StoredJson.Run(conn, tx, "UPDATE map_artifact SET data = @data WHERE id = @id",
                ("@data", Encoding.UTF8.GetBytes(Bare(map.Layout))), ("@id", map.Id));
            if (map.IntentId is { } id)
                StoredJson.Run(conn, tx, "UPDATE map_artifact SET data = @data WHERE id = @id", ("@data", intent), ("@id", id));
            else
                StoredJson.Run(conn, tx, "INSERT INTO map_artifact (map_id, kind, data, revision) VALUES (@map, @kind, @data, @revision)",
                    ("@map", map.Map), ("@kind", IntentKind), ("@data", intent), ("@revision", map.Revision));
        }
    }

    private static void CarryChanges(IDbConnection conn, IDbTransaction tx)
    {
        var changes = new List<(string Slug, long Id, string? Layout, string? Intent)>();
        using (var select = StoredJson.Command(conn, tx,
                   "SELECT c.map_slug, c.id, MAX(CASE WHEN d.kind = @layout THEN d.blob_hash END), "
                   + "MAX(CASE WHEN d.kind = @intent THEN d.blob_hash END) FROM map_change c "
                   + "JOIN map_change_document d ON d.change_id = c.id AND d.kind IN (@layout, @intent) "
                   + "GROUP BY c.map_slug, c.number, c.id ORDER BY c.map_slug, c.number",
                   [("@layout", LayoutKind), ("@intent", IntentKind)]))
        using (var reader = select.ExecuteReader())
            while (reader.Read())
                changes.Add((reader.GetString(0), reader.GetInt64(1), Hash(reader, 2), Hash(reader, 3)));

        foreach (var map in changes.GroupBy(change => change.Slug, StringComparer.Ordinal))
        {
            Fold? board = null;
            var (stated, written) = ("{}", (string?)null);
            foreach (var change in map)
            {
                if (change.Layout is { } layoutHash)
                {
                    var layout = Read(conn, tx, layoutHash);
                    board = StoredSymmetry.OfLayout(layout);
                    Record(conn, tx, change.Id, LayoutKind, Bare(layout));
                }
                if (change.Intent is { } intentHash) stated = Read(conn, tx, intentHash);
                if (board is null) continue;
                var intent = Stating(stated, board);
                if (change.Intent is null && intent == written) continue;
                Record(conn, tx, change.Id, IntentKind, intent);
                written = intent;
            }
        }
    }

    private static void CarryComposed(IDbConnection conn, IDbTransaction tx)
    {
        var boards = new List<(long Id, string Layout, string Intent)>();
        using (var select = StoredJson.Command(conn, tx, "SELECT id, layout_json, intent_json FROM composed_board", []))
        using (var reader = select.ExecuteReader())
            while (reader.Read()) boards.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
        foreach (var (id, layout, intent) in boards)
            StoredJson.Run(conn, tx, "UPDATE composed_board SET layout_json = @layout, intent_json = @intent WHERE id = @id",
                ("@layout", Bare(layout)), ("@intent", Stating(intent, StoredSymmetry.OfLayout(layout))), ("@id", id));
    }

    private static string Read(IDbConnection conn, IDbTransaction tx, string hash)
    {
        using var select = StoredJson.Command(conn, tx, "SELECT data FROM document_blob WHERE hash = @hash", [("@hash", hash)]);
        return Encoding.UTF8.GetString(StoredJson.Gunzip((byte[])select.ExecuteScalar()!));
    }

    private static void Record(IDbConnection conn, IDbTransaction tx, long change, string kind, string document)
    {
        var data = Encoding.UTF8.GetBytes(document);
        var hash = Convert.ToHexStringLower(SHA256.HashData(data));
        StoredJson.Run(conn, tx, "INSERT IGNORE INTO document_blob (hash, data, length) VALUES (@hash, @data, @length)",
            ("@hash", hash), ("@data", StoredJson.Gzip(data)), ("@length", (long)data.Length));
        StoredJson.Run(conn, tx, "REPLACE INTO map_change_document (change_id, kind, blob_hash) VALUES (@change, @kind, @hash)",
            ("@change", change), ("@kind", kind), ("@hash", hash));
    }

    private static string Text(IDataReader reader, int column) => Encoding.UTF8.GetString((byte[])reader.GetValue(column));

    private static string? Hash(IDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
}
