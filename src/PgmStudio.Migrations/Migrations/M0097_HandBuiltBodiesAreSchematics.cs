using System.Data;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A copied tree in a map's dressing registry carries the cut it was taken from, and a body that names no cut is a
/// schematic. Each <c>{"kind":"tree","form":"copied"}</c> recipe in a stored layout or refinement whose body is a
/// cut library row's is given that row's cut — the world, the foot and the time — and stays a copied tree; two
/// bodies are one when they hold the same blocks at the same offsets, or do once the planks are left out and each
/// is moved to its own lowest corner. Every other copied recipe becomes <c>{"kind":"schematic"}</c> with its body
/// and its builder, and every tree placement naming it becomes a schematic placement. A map's current documents
/// and every one a change recorded are rewritten, the recorded ones under the hash of their new bytes; a document
/// that is not JSON or holds no copied recipe is left byte for byte as it was. Forward-only.
/// </summary>
[Migration(97, "A hand-built body is a schematic, and a copied tree carries its cut")]
public sealed class M0097_HandBuiltBodiesAreSchematics : Migration
{
    private const string KindList = "'sketch_layout_json', 'refinement_json'";
    private const int Planks = 5;

    public override void Up()
    {
        Execute.WithConnection((conn, tx) =>
        {
            var cuts = LibraryCuts(conn, tx);

            var current = new List<(long Id, byte[] Data)>();
            using (var sel = conn.CreateCommand())
            {
                sel.Transaction = tx;
                sel.CommandText = $"SELECT id, data FROM map_artifact WHERE kind IN ({KindList})";
                using var reader = sel.ExecuteReader();
                while (reader.Read()) current.Add((reader.GetInt64(0), (byte[])reader.GetValue(1)));
            }
            foreach (var (id, data) in current)
                if (TryCarry(data, cuts, out var updated))
                    Run(conn, tx, "UPDATE map_artifact SET data = @data WHERE id = @id", ("@data", updated), ("@id", id));

            var recorded = new List<(long ChangeId, string Kind, string Hash, byte[] Packed)>();
            using (var sel = conn.CreateCommand())
            {
                sel.Transaction = tx;
                sel.CommandText = "SELECT d.change_id, d.kind, d.blob_hash, b.data FROM map_change_document d "
                                  + $"JOIN document_blob b ON b.hash = d.blob_hash WHERE d.kind IN ({KindList})";
                using var reader = sel.ExecuteReader();
                while (reader.Read())
                    recorded.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2), (byte[])reader.GetValue(3)));
            }
            var carried = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var (changeId, kind, hash, packed) in recorded)
            {
                if (!carried.TryGetValue(hash, out var next))
                {
                    next = null;
                    if (TryCarry(Gunzip(packed), cuts, out var updated))
                    {
                        next = Convert.ToHexStringLower(SHA256.HashData(updated));
                        if (Count(conn, tx, "SELECT COUNT(*) FROM document_blob WHERE hash = @hash", ("@hash", next)) == 0)
                            Run(conn, tx, "INSERT INTO document_blob (hash, data, length) VALUES (@hash, @data, @length)",
                                ("@hash", next), ("@data", Gzip(updated)), ("@length", (long)updated.Length));
                    }
                    carried[hash] = next;
                }
                if (next is null) continue;
                Run(conn, tx, "UPDATE map_change_document SET blob_hash = @next WHERE change_id = @change AND kind = @kind",
                    ("@next", next), ("@change", changeId), ("@kind", kind));
            }
        });
    }

    public override void Down() { }

    /// <summary>Each cut library row's cut, as the registry states it, under both keys a stored body is matched by.</summary>
    internal static Dictionary<string, JsonObject> LibraryCuts(IDbConnection conn, IDbTransaction tx)
    {
        var cuts = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        using var select = conn.CreateCommand();
        select.Transaction = tx;
        select.CommandText = "SELECT body, cut_world, cut_x, cut_y, cut_z, cut_at FROM tree_style "
                             + "WHERE form = 'copied' AND cut_world IS NOT NULL AND cut_world <> '' "
                             + "AND cut_x IS NOT NULL AND cut_y IS NOT NULL AND cut_z IS NOT NULL ORDER BY id";
        using var reader = select.ExecuteReader();
        while (reader.Read())
        {
            if (Rows(reader.GetString(0)) is not { Count: > 0 } body) continue;
            var cut = new JsonObject
            {
                ["world"] = reader.GetString(1),
                ["x"] = reader.GetInt32(2),
                ["y"] = reader.GetInt32(3),
                ["z"] = reader.GetInt32(4),
            };
            if (!reader.IsDBNull(5))
                cut["at"] = JsonSerializer.SerializeToNode(DateTime.SpecifyKind(reader.GetDateTime(5), DateTimeKind.Utc));
            cuts.TryAdd(Exact(body), cut);
            cuts.TryAdd(WithoutPlanks(body), cut);
        }
        return cuts;
    }

    // Returns the re-serialized bytes only when a copied recipe moved, so every other document is left as it is.
    internal static bool TryCarry(byte[] data, IReadOnlyDictionary<string, JsonObject> cuts, out byte[] updated)
    {
        updated = data;
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(data)); }
        catch (JsonException) { return false; }
        if (root is not JsonObject document || document["dressing"] is not JsonObject dressing
            || dressing["styles"] is not JsonObject styles) return false;

        var moved = false;
        var made = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, node) in styles.ToList())
        {
            if (node is not JsonObject recipe || Text(recipe["kind"]) != "tree" || Text(recipe["form"]) != "copied"
                || recipe["cut"] is not null) continue;
            moved = true;
            var body = Rows(recipe["body"]?.ToJsonString());
            if (body is { Count: > 0 }
                && (cuts.TryGetValue(Exact(body), out var cut) || cuts.TryGetValue(WithoutPlanks(body), out cut)))
            {
                recipe["cut"] = cut.DeepClone();
                continue;
            }
            var schematic = new JsonObject { ["kind"] = "schematic" };
            if (recipe["body"] is { } rows) schematic["body"] = rows.DeepClone();
            if (recipe["builder"] is { } builder) schematic["builder"] = builder.DeepClone();
            styles[key] = schematic;
            made.Add(key);
        }
        if (!moved) return false;

        foreach (var prop in (dressing["props"] as JsonArray ?? []).OfType<JsonObject>())
            if (Text(prop["kind"]) == "tree" && Text(prop["style"]) is { } key && made.Contains(key))
                prop["kind"] = "schematic";

        updated = Encoding.UTF8.GetBytes(document.ToJsonString());
        return true;
    }

    private static string? Text(JsonNode? node)
        => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>A body's five-number rows, or null where it is not a list of them.</summary>
    private static List<int[]>? Rows(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<List<int[]>>(json)?.Where(row => row.Length >= 5).ToList(); }
        catch (JsonException) { return null; }
    }

    private static string Exact(IEnumerable<int[]> body) => Key(body);

    private static string WithoutPlanks(List<int[]> body)
    {
        var kept = body.Where(row => row[3] != Planks).ToList();
        if (kept.Count == 0) return "";
        int x = kept.Min(row => row[0]), y = kept.Min(row => row[1]), z = kept.Min(row => row[2]);
        return "~" + Key(kept.Select(row => new[] { row[0] - x, row[1] - y, row[2] - z, row[3], row[4] }));
    }

    private static string Key(IEnumerable<int[]> body)
        => string.Join(';', body.Select(row => string.Join(',', row.Take(5))).Order(StringComparer.Ordinal));

    private static byte[] Gzip(byte[] data)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(data);
        return packed.ToArray();
    }

    private static byte[] Gunzip(byte[] data)
    {
        using var gzip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var unpacked = new MemoryStream();
        gzip.CopyTo(unpacked);
        return unpacked.ToArray();
    }

    private static void Run(IDbConnection conn, IDbTransaction tx, string sql, params (string Name, object Value)[] values)
    {
        using var cmd = Command(conn, tx, sql, values);
        cmd.ExecuteNonQuery();
    }

    private static long Count(IDbConnection conn, IDbTransaction tx, string sql, params (string Name, object Value)[] values)
    {
        using var cmd = Command(conn, tx, sql, values);
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static IDbCommand Command(IDbConnection conn, IDbTransaction tx, string sql, (string Name, object Value)[] values)
    {
        var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (name, value) in values)
        {
            var parameter = cmd.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            cmd.Parameters.Add(parameter);
        }
        return cmd;
    }
}
