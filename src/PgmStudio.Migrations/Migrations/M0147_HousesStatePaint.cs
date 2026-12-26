using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A house style holds paint rules and a roof states no wear; down restores the columns.</summary>
[Migration(147, "House styles state paint rules")]
public sealed class M0147_HousesStatePaint : Migration
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string[] Tables = ["room_style", "roof_style"];

    /// <inheritdoc/>
    public override void Up()
    {
        Execute.WithConnection((conn, tx) =>
        {
            foreach (var table in Tables)
            {
                using var command = conn.CreateCommand();
                (command.Transaction, command.CommandText) = (tx, $"SELECT id, name FROM {table} WHERE roof_wear <> 0 ORDER BY id");
                var worn = new List<string>();
                using (var reader = command.ExecuteReader())
                    while (reader.Read()) worn.Add($"{reader.GetInt64(0)} '{reader.GetString(1)}'");
                if (worn.Count > 0)
                    throw new InvalidOperationException($"{table} holds roofs with wear, which no house can state any more: {string.Join(", ", worn)}");
            }
            StoredJson.RewriteWhole(conn, tx, "\"wear\"", Converted);
        });
        Create.Column("paint").OnTable("room_style").AsString(int.MaxValue).Nullable();
        foreach (var table in Tables) Delete.Column("roof_wear").FromTable(table);
    }

    /// <inheritdoc/>
    public override void Down()
    {
        Delete.Column("paint").FromTable("room_style");
        foreach (var table in Tables) Create.Column("roof_wear").OnTable(table).AsDouble().NotNullable().WithDefaultValue(0);
    }

    /// <summary>The document with every roof's <c>wear</c> of 0 removed, or null where nothing changes.</summary>
    /// <param name="document">A stored JSON document.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        return root is not null && Removed(root) > 0 ? Encoding.UTF8.GetBytes(root.ToJsonString(Plain)) : null;
    }

    private static int Removed(JsonNode node)
    {
        var count = 0;
        if (node is JsonObject held && held["roof"] is JsonObject roof && roof["wear"] is JsonValue wear)
        {
            if (!wear.TryGetValue<double>(out var share) || share != 0)
                throw new InvalidOperationException($"a stored roof states wear {wear.ToJsonString()}, which no house can state any more");
            roof.Remove("wear");
            count = 1;
        }
        IEnumerable<JsonNode?> children = node switch { JsonObject members => members.Select(member => member.Value), JsonArray items => items, _ => [] };
        return count + children.ToList().Sum(child => child is null ? 0 : Removed(child));
    }
}
