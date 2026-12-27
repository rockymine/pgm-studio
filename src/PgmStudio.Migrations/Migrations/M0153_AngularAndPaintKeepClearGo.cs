using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A stored <c>angular</c> rock is a rough round one, and a paint rule's <c>keepClear</c> is a placement
/// line; there is no way back.</summary>
[Migration(153, "Angular rocks and paint keepClear go")]
public sealed class M0153_AngularAndPaintKeepClearGo : Migration
{
    private const string Line = "painted ground stays open";
    private const string Angular = "angular";
    private static readonly string[] Standing = ["tree", "boulder", "object", "chest", "house", "flora", "fluid"];
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up()
    {
        Execute.Sql("UPDATE boulder_style SET rough = 0.5 WHERE form = 'angular' AND rough IS NULL");
        Execute.Sql("UPDATE boulder_style SET form = 'round' WHERE form = 'angular'");
        Execute.WithConnection((conn, tx) =>
        {
            StoredJson.RewriteWhole(conn, tx, Angular, Converted);
            StoredJson.RewriteWhole(conn, tx, "\"keepClear\"", Converted);
        });
    }

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The document without either; null means leave it.</summary>
    /// <param name="document">A layout, a refinement or a stored style.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        var changed = Rounded(root);
        if (root is JsonObject held) changed |= Opened(held);
        return changed ? Encoding.UTF8.GetBytes(root!.ToJsonString(Plain)) : null;
    }

    private static bool Rounded(JsonNode? node)
    {
        var changed = false;
        if (node is JsonObject held)
        {
            if (Text(held, "form") == Angular)
            {
                held["form"] = "round";
                if (held["rough"] is null) held["rough"] = new JsonObject { ["share"] = 0.5 };
                changed = true;
            }
            foreach (var member in held) changed |= Rounded(member.Value);
        }
        else if (node is JsonArray list)
            foreach (var item in list) changed |= Rounded(item);
        return changed;
    }

    private static bool Opened(JsonObject document)
    {
        if (document["paint"] is not JsonArray rules) return false;
        var stating = rules.OfType<JsonObject>().Where(rule => rule.ContainsKey("keepClear")).ToList();
        if (stating.Count == 0) return false;
        var open = stating.Where(rule => Said(rule["keepClear"]) && rule["outline"] is not null && Text(rule, "label") != "path").ToList();
        foreach (var rule in stating) rule.Remove("keepClear");
        if (open.Count > 0 && Lines(document) is { } lines)
            lines.Add((JsonNode)new JsonObject
            {
                ["id"] = Free(Line, lines.OfType<JsonObject>().Select(line => Text(line, "id"))),
                ["for"] = new JsonArray([.. Standing.Select(word => (JsonNode)word!)]),
                ["masks"] = new JsonArray([.. open.Select(rule => (JsonNode)new JsonObject
                    { ["kind"] = "blocks", ["of"] = Id(rule, rules), ["not"] = true })]),
            });
        return true;
    }

    // A refinement without dressing replaces none, so it is given none.
    private static JsonArray? Lines(JsonObject document)
    {
        if (document["dressing"] is null && document.ContainsKey("layers")) document["dressing"] = new JsonObject();
        if (document["dressing"] is not JsonObject dressing || dressing["placement"] is not null and not JsonArray) return null;
        if (dressing["placement"] is null) dressing["placement"] = new JsonArray();
        return (JsonArray)dressing["placement"]!;
    }

    private static string Id(JsonObject rule, JsonArray rules)
    {
        if (Text(rule, "id") is { Length: > 0 }) return (string)rule["id"]!;
        var id = Free("open ground", rules.OfType<JsonObject>().Select(other => Text(other, "id")));
        rule["id"] = id;
        return id;
    }

    private static string Free(string name, IEnumerable<string?> taken)
    {
        var held = taken.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var free = name;
        for (var next = 2; held.Contains(free); next++) free = $"{name} {next}";
        return free;
    }

    private static bool Said(JsonNode? node) => node is JsonValue value && value.TryGetValue<bool>(out var said) && said;

    private static string? Text(JsonObject held, string name) => held[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text.ToLowerInvariant() : null;
}
