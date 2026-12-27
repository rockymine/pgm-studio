using System.Data;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PgmStudio.Migrations;

/// <summary>
/// One JSON value as it stands in a stored document: what it is, where its token lies in the bytes, and what it
/// holds. A string's span covers its quotes; an object or an array states where it opens and where it ends.
/// </summary>
internal sealed class JsonSpan
{
    public JsonTokenType Type { get; init; }
    public int Start { get; init; }
    public int Length { get; init; }

    /// <summary>The offset just past an object's or an array's closing bracket.</summary>
    public int End { get; set; }

    /// <summary>The value of a string, unescaped; null for anything else.</summary>
    public string? Text { get; init; }

    /// <summary>The value of a whole number; null for anything else.</summary>
    public long? Integer { get; init; }

    /// <summary>The value of a number; null for anything else.</summary>
    public double? Number { get; init; }

    public List<JsonMember> Members { get; } = [];
    public List<JsonSpan> Items { get; } = [];

    public bool IsObject => Type == JsonTokenType.StartObject;
    public bool IsArray => Type == JsonTokenType.StartArray;

    /// <summary>The first member named <paramref name="name"/>, or null where the object states none.</summary>
    public JsonMember? Member(string name) => Members.FirstOrDefault(member => member.Name == name);

    /// <summary>Every object at or under this value, parents before their children.</summary>
    public IEnumerable<JsonSpan> Objects()
    {
        if (IsObject) yield return this;
        foreach (var child in Members.Select(member => member.Value).Concat(Items))
            foreach (var found in child.Objects())
                yield return found;
    }
}

/// <summary>One member of an object: its name, the span of the name's token with its quotes, and its value.</summary>
internal sealed record JsonMember(string Name, int Start, int Length, JsonSpan Value);

/// <summary>The tokens a rewrite replaces, each by its span, collected by a rule and applied together.</summary>
internal sealed class JsonEdits
{
    private readonly List<(int Start, int Length, byte[] Bytes)> edits = [];

    public int Count => edits.Count;

    /// <summary>Name <paramref name="member"/> <paramref name="name"/> instead.</summary>
    public void Rename(JsonMember member, string name) => edits.Add((member.Start, member.Length, Quoted(name)));

    /// <summary>State <paramref name="text"/> where the string <paramref name="value"/> stands.</summary>
    public void Restate(JsonSpan value, string text) => edits.Add((value.Start, value.Length, Quoted(text)));

    /// <summary>State the raw JSON <paramref name="json"/> where <paramref name="value"/> stands.</summary>
    public void Replace(JsonSpan value, string json) => edits.Add((value.Start, value.Length, Encoding.UTF8.GetBytes(json)));

    /// <summary>Write <paramref name="json"/> at <paramref name="offset"/>, ahead of what stands there.</summary>
    public void Insert(int offset, string json) => edits.Add((offset, 0, Encoding.UTF8.GetBytes(json)));

    /// <summary>Take one member out, with its comma.</summary>
    public void Remove(JsonSpan holder, JsonMember member) => Remove(holder, [member.Name]);

    /// <summary>Take every member named in <paramref name="names"/> out of <paramref name="holder"/>.</summary>
    public void Remove(JsonSpan holder, IReadOnlyCollection<string> names)
    {
        var members = holder.Members;
        for (var first = 0; first < members.Count; first++)
        {
            if (!names.Contains(members[first].Name)) continue;
            var next = first + 1;
            while (next < members.Count && names.Contains(members[next].Name)) next++;
            if (next < members.Count) Cut(members[first].Start, members[next].Start);
            else Cut(first > 0 ? Past(members[first - 1].Value) : members[first].Start, Past(members[^1].Value));
            first = next;
        }
    }

    /// <summary>Take out the bytes from <paramref name="start"/> up to <paramref name="end"/>.</summary>
    public void Cut(int start, int end) => edits.Add((start, end - start, []));

    /// <summary>Take out everything past the value <paramref name="after"/> through the value
    /// <paramref name="through"/>.</summary>
    public void Cut(JsonSpan after, JsonSpan through) => Cut(Past(after), Past(through));

    private static int Past(JsonSpan value) => value.IsObject || value.IsArray ? value.End : value.Start + value.Length;

    public byte[] Apply(byte[] document)
    {
        var written = new MemoryStream(document.Length + 16);
        var at = 0;
        foreach (var (start, length, bytes) in edits.OrderBy(edit => edit.Start))
        {
            written.Write(document, at, start - at);
            written.Write(bytes);
            at = start + length;
        }
        written.Write(document, at, document.Length - at);
        return written.ToArray();
    }

    private static byte[] Quoted(string text) => Encoding.UTF8.GetBytes($"\"{text}\"");
}

/// <summary>
/// Rewriting names and words inside every JSON document the studio stores: the library's styles
/// (<c>style.params_json</c>), a boulder's rock (<c>boulder_style.rock</c>), a composed board's layout and intent,
/// every JSON document a map keeps (<c>map_artifact</c>), and every document a change recorded, which is stored
/// under the hash of its new bytes so a restore reads the same shape. A rule reads a document's structure and
/// names the tokens to replace; only those tokens change, so the rest of a document is byte for byte what was
/// stored, and a document that is not JSON, or that the rule finds nothing in, is left as it was.
/// </summary>
internal static class StoredJson
{
    private static readonly (string Table, string Column)[] TextColumns =
    [
        ("style", "params_json"),
        ("boulder_style", "rock"),
        ("composed_board", "layout_json"),
        ("composed_board", "intent_json"),
    ];

    /// <summary>Run <paramref name="rule"/> over every stored document containing <paramref name="needle"/>.</summary>
    public static void Rewrite(IDbConnection conn, IDbTransaction tx, string needle, Action<JsonSpan, JsonEdits> rule)
        => RewriteWhole(conn, tx, needle, document => Carry(document, rule));

    /// <summary>Replace every stored document containing <paramref name="needle"/> by what <paramref name="carry"/> answers, where it answers one.</summary>
    public static void RewriteWhole(IDbConnection conn, IDbTransaction tx, string needle, Func<byte[], byte[]?> carry)
    {
        foreach (var (table, column) in TextColumns)
        {
            var stored = new List<(long Id, string Text)>();
            using (var sel = Command(conn, tx, $"SELECT id, {column} FROM {table} WHERE INSTR({column}, @needle) > 0", [("@needle", needle)]))
            using (var reader = sel.ExecuteReader())
                while (reader.Read()) stored.Add((reader.GetInt64(0), reader.GetString(1)));
            foreach (var (id, text) in stored)
                if (Placed($"{table}.{column} of row {id}", () => carry(Encoding.UTF8.GetBytes(text))) is { } updated)
                    Run(conn, tx, $"UPDATE {table} SET {column} = @text WHERE id = @id",
                        ("@text", Encoding.UTF8.GetString(updated)), ("@id", id));
        }
        RewriteMapsWhole(conn, tx, needle, slug => document => Placed($"a document of map '{slug}'", () => carry(document)));
    }

    private static byte[]? Placed(string place, Func<byte[]?> carry)
    {
        try { return carry(); }
        catch (InvalidOperationException fault) { throw new InvalidOperationException($"{place}: {fault.Message}", fault); }
    }

    /// <summary>Run the rule <paramref name="ruleOf"/> gives a composed board's layout over that board's intent.</summary>
    public static void RewriteComposed(IDbConnection conn, IDbTransaction tx, string needle, Func<string, Action<JsonSpan, JsonEdits>> ruleOf)
    {
        var boards = new List<(long Id, string Layout, string Intent)>();
        using (var sel = Command(conn, tx,
                   "SELECT id, layout_json, intent_json FROM composed_board WHERE INSTR(intent_json, @needle) > 0", [("@needle", needle)]))
        using (var reader = sel.ExecuteReader())
            while (reader.Read()) boards.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
        foreach (var (id, layout, intent) in boards)
            if (Carry(intent, ruleOf(layout)) is { } updated)
                Run(conn, tx, "UPDATE composed_board SET intent_json = @text WHERE id = @id", ("@text", updated), ("@id", id));
    }

    /// <summary>Run the rule <paramref name="ruleOf"/> gives a map's slug over every document the map keeps or a change recorded.</summary>
    public static void RewriteMaps(IDbConnection conn, IDbTransaction tx, string needle, Func<string, Action<JsonSpan, JsonEdits>> ruleOf)
        => RewriteMapsWhole(conn, tx, needle, slug =>
        {
            var rule = ruleOf(slug);
            return document => Carry(document, rule);
        });

    /// <summary>Replace every document of a map containing <paramref name="needle"/> by what the function of that map answers, null leaving it.</summary>
    public static void RewriteMapsWhole(IDbConnection conn, IDbTransaction tx, string needle, Func<string, Func<byte[], byte[]?>> carryOf)
    {
        var documents = new List<(long Id, string Slug, byte[] Data)>();
        using (var sel = Command(conn, tx,
                   "SELECT a.id, COALESCE(m.slug, ''), a.data FROM map_artifact a LEFT JOIN map m ON m.id = a.map_id "
                   + "WHERE a.kind LIKE '%\\_json' AND INSTR(a.data, @needle) > 0", [("@needle", needle)]))
        using (var reader = sel.ExecuteReader())
            while (reader.Read()) documents.Add((reader.GetInt64(0), reader.GetString(1), (byte[])reader.GetValue(2)));
        foreach (var (id, slug, data) in documents)
            if (carryOf(slug)(data) is { } updated)
                Run(conn, tx, "UPDATE map_artifact SET data = @data WHERE id = @id", ("@data", updated), ("@id", id));

        var recorded = new List<(long ChangeId, string Slug, string Kind, string Hash, byte[] Packed)>();
        using (var sel = Command(conn, tx,
                   "SELECT d.change_id, c.map_slug, d.kind, d.blob_hash, b.data FROM map_change_document d "
                   + "JOIN map_change c ON c.id = d.change_id JOIN document_blob b ON b.hash = d.blob_hash", []))
        using (var reader = sel.ExecuteReader())
            while (reader.Read())
                recorded.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), (byte[])reader.GetValue(4)));
        var carried = new Dictionary<(string Slug, string Hash), string?>();
        foreach (var (changeId, slug, kind, hash, packed) in recorded)
        {
            if (!carried.TryGetValue((slug, hash), out var next))
            {
                next = null;
                if (carryOf(slug)(Gunzip(packed)) is { } updated)
                {
                    next = Convert.ToHexStringLower(SHA256.HashData(updated));
                    if (Count(conn, tx, "SELECT COUNT(*) FROM document_blob WHERE hash = @hash", ("@hash", next)) == 0)
                        Run(conn, tx, "INSERT INTO document_blob (hash, data, length) VALUES (@hash, @data, @length)",
                            ("@hash", next), ("@data", Gzip(updated)), ("@length", (long)updated.Length));
                }
                carried[(slug, hash)] = next;
            }
            if (next is null) continue;
            Run(conn, tx, "UPDATE map_change_document SET blob_hash = @next WHERE change_id = @change AND kind = @kind",
                ("@next", next), ("@change", changeId), ("@kind", kind));
        }
        ForgetUnnamed(conn, tx);
    }

    /// <summary>Delete every kept document no change names.</summary>
    public static void ForgetUnnamed(IDbConnection conn, IDbTransaction tx) => Run(conn, tx,
        "DELETE FROM document_blob WHERE NOT EXISTS (SELECT 1 FROM map_change_document d WHERE d.blob_hash = document_blob.hash)");

    /// <summary>The document with the rule's tokens replaced, or null where it is not JSON or the rule names
    /// none.</summary>
    internal static byte[]? Carry(byte[] document, Action<JsonSpan, JsonEdits> rule)
    {
        if (Parse(document) is not { } root) return null;
        var edits = new JsonEdits();
        rule(root, edits);
        return edits.Count == 0 ? null : edits.Apply(document);
    }

    internal static string? Carry(string document, Action<JsonSpan, JsonEdits> rule) =>
        Carry(Encoding.UTF8.GetBytes(document), rule) is { } updated ? Encoding.UTF8.GetString(updated) : null;

    private static JsonSpan? Parse(byte[] document)
    {
        try
        {
            var reader = new Utf8JsonReader(document, new JsonReaderOptions { MaxDepth = 1024 });
            if (!reader.Read()) return null;
            var root = Read(ref reader);
            return reader.Read() ? null : root;
        }
        catch (JsonException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    private static JsonSpan Read(ref Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
            {
                var made = new JsonSpan { Type = JsonTokenType.StartObject, Start = (int)reader.TokenStartIndex };
                while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                {
                    var name = reader.GetString()!;
                    var start = (int)reader.TokenStartIndex;
                    var length = reader.ValueSpan.Length + 2;
                    reader.Read();
                    made.Members.Add(new JsonMember(name, start, length, Read(ref reader)));
                }
                made.End = (int)reader.TokenStartIndex + 1;
                return made;
            }
            case JsonTokenType.StartArray:
            {
                var made = new JsonSpan { Type = JsonTokenType.StartArray, Start = (int)reader.TokenStartIndex };
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray) made.Items.Add(Read(ref reader));
                made.End = (int)reader.TokenStartIndex + 1;
                return made;
            }
            case JsonTokenType.String:
                return new JsonSpan
                {
                    Type = JsonTokenType.String, Start = (int)reader.TokenStartIndex,
                    Length = reader.ValueSpan.Length + 2, Text = reader.GetString(),
                };
            case JsonTokenType.Number:
                return new JsonSpan
                {
                    Type = JsonTokenType.Number, Start = (int)reader.TokenStartIndex, Length = reader.ValueSpan.Length,
                    Integer = reader.TryGetInt64(out var whole) ? whole : null, Number = reader.GetDouble(),
                };
            default:
                return new JsonSpan
                {
                    Type = reader.TokenType, Start = (int)reader.TokenStartIndex, Length = reader.ValueSpan.Length,
                };
        }
    }

    internal static byte[] Gzip(byte[] data)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(data);
        return packed.ToArray();
    }

    internal static byte[] Gunzip(byte[] data)
    {
        using var gzip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var unpacked = new MemoryStream();
        gzip.CopyTo(unpacked);
        return unpacked.ToArray();
    }

    internal static void Run(IDbConnection conn, IDbTransaction tx, string sql, params (string Name, object Value)[] values)
    {
        using var cmd = Command(conn, tx, sql, values);
        cmd.ExecuteNonQuery();
    }

    internal static long Count(IDbConnection conn, IDbTransaction tx, string sql, params (string Name, object Value)[] values)
    {
        using var cmd = Command(conn, tx, sql, values);
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static IDbCommand Command(IDbConnection conn, IDbTransaction tx, string sql, (string Name, object Value)[] values)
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
