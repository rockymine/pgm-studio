using System.Data;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Migrations;

/// <summary>Reads the library's houses out of the tables they were stored in until M0156.</summary>
internal static class OldHouseLibrary
{
    /// <summary>One house of the library.</summary>
    /// <param name="Id">Its row.</param>
    /// <param name="Name">Its name.</param>
    /// <param name="Style">The style its rows made.</param>
    internal sealed record House(long Id, string Name, JsonObject Style);

    /// <summary>Every house of the library, as the style its rows made.</summary>
    internal static List<House> Read(IDbConnection conn, IDbTransaction tx)
    {
        var patterns = Rows(conn, tx, "SELECT id, params_json FROM style").ToDictionary(Id, row => Parsed(Text(row, "params_json")));
        var (roomBands, roofBands, storeyBands) = (Bands("room_style"), Bands("roof_style"), Bands("storey_style"));
        var roofs = Rows(conn, tx, "SELECT * FROM roof_style").ToDictionary(Id);
        var storeys = Rows(conn, tx, "SELECT * FROM storey_style").ToDictionary(Id);
        var porches = Rows(conn, tx, "SELECT * FROM porch_style").ToDictionary(Id);
        var stacks = Rows(conn, tx, "SELECT * FROM room_style_storey ORDER BY ordinal").ToLookup(row => (long)Number(row, "room_style_id"));
        return [.. Rows(conn, tx, "SELECT * FROM room_style ORDER BY id").Select(row => new House(Id(row), Text(row, "name") ?? "", Style(row)))];

        ILookup<long, (string Part, JsonNode Material, int Thickness)> Bands(string table) =>
            Rows(conn, tx, $"SELECT * FROM {table}_band ORDER BY ordinal")
                .Select(row => (Owner: (long)Number(row, $"{table}_id"), Part: Text(row, "part") ?? "", Material: Material(row), Thickness: Math.Max(1, Number(row, "thickness"))))
                .Where(band => band.Material is not null).ToLookup(band => band.Owner, band => (band.Part, band.Material!, band.Thickness));

        JsonNode? Material(Dictionary<string, object?> row) =>
            row["block_id"] is not null ? new JsonObject { ["kind"] = Number(row, "block_laid") != 0 ? "laidLog" : "solid", ["id"] = Number(row, "block_id"), ["data"] = Number(row, "block_data") }
            : row["style_id"] is not null && patterns.TryGetValue(Number(row, "style_id"), out var pattern) ? pattern : null;

        JsonObject Style(Dictionary<string, object?> row)
        {
            var bands = roomBands[Id(row)].ToList();
            var bound = row["roof_style_id"] is null ? null : roofs.GetValueOrDefault(Number(row, "roof_style_id"));
            var (above, bandsAbove) = bound is null ? (row, bands) : (bound, roofBands[Id(bound)].ToList());
            var body = First(bandsAbove, "roof") ?? First(bands, "roof") ?? Solid(Blocks.Bedrock);
            var style = new JsonObject
            {
                ["foundation"] = new JsonObject { ["plate"] = Part(bands, "floor", Number(row, "floor_depth"), Solid(Blocks.Bedrock)), ["surface"] = Surface(bands, row), ["footing"] = First(bands, "sill") },
                ["roof"] = new JsonObject
                {
                    ["form"] = Text(above, bound is null ? "roof_form" : "form"), ["pitch"] = Number(above, "pitch"), ["slab"] = Number(above, "roof_slab"), ["slabData"] = Number(above, "roof_slab_data"),
                    ["stair"] = Number(above, "roof_stair"), ["overhang"] = Number(above, "overhang"), ["ridgeCap"] = Number(above, "ridge_cap") != 0, ["hole"] = Number(above, "roof_hole") != 0,
                    ["body"] = body.DeepClone(), ["verge"] = First(bandsAbove, "verge") ?? body.DeepClone(), ["gable"] = First(bandsAbove, "gable"), ["gableWindows"] = Window(row, "gable_window"),
                },
                ["wall"] = Part(bands, "wall", Number(row, "wall_height"), null), ["post"] = First(bands, "post"), ["head"] = First(bands, "head"),
                ["windows"] = Window(row, "window"), ["storeys"] = new JsonArray([.. Storeys(row)]),
                ["beams"] = new JsonObject { ["block"] = Number(row, "beam_block"), ["data"] = Number(row, "beam_data"), ["reach"] = Number(row, "beam_reach") },
                ["doorway"] = new JsonObject
                {
                    ["door"] = Camel(Text(row, "door") ?? "stained-glass-pane"), ["width"] = row["door_width"] is null ? null : Number(row, "door_width"), ["height"] = Number(row, "door_height"),
                    ["head"] = new JsonObject
                    {
                        ["form"] = Text(row, "door_head_form"), ["block"] = Number(row, "door_head_block"), ["fill"] = Text(row, "door_head_fill"),
                        ["fillBlock"] = Number(row, "door_head_fill_block"), ["fillData"] = Number(row, "door_head_fill_data"),
                    },
                },
            };
            if (Edge(row, "front") is { } front) style["front"] = front;
            if (row["porch_style_id"] is not null && porches.TryGetValue(Number(row, "porch_style_id"), out var porch))
                style["porch"] = Porch(porch, "", "roof_form", null);
            else if (Number(row, "porch_depth") > 0) style["porch"] = Porch(row, "porch_", "porch_roof", First(bands, "canopy"));
            if (Parsed(Text(row, "paint")) is JsonArray { Count: > 0 } paint) style["paint"] = paint;
            return style;
        }

        IEnumerable<JsonNode> Storeys(Dictionary<string, object?> row)
        {
            var stack = stacks[Id(row)].Where(entry => storeys.ContainsKey(Number(entry, "storey_style_id"))).ToList();
            foreach (var entry in stack)
            {
                var (storey, clear) = (storeys[Number(entry, "storey_style_id")], Number(entry, "clear"));
                var bands = storeyBands[Id(storey)].ToList();
                yield return new JsonObject
                {
                    ["clear"] = clear > 0 ? clear : Number(storey, "clear"), ["wall"] = Part(bands, "wall", Number(storey, "clear"), null), ["post"] = First(bands, "post"),
                    ["head"] = First(bands, "head"), ["deck"] = First(bands, "deck"), ["windows"] = Window(storey, "window"), ["surface"] = Surface(bands, storey),
                };
            }
            if (stack.Count > 0 || Number(row, "storey_count") <= 1) yield break;
            for (var level = 0; level < Number(row, "storey_count"); level++)
                yield return new JsonObject { ["clear"] = Number(row, "storey_clear") is > 0 and var clear ? clear : Number(row, "wall_height") };
        }
    }

    private static JsonObject Porch(Dictionary<string, object?> row, string prefix, string roof, JsonNode? canopy) => new()
    {
        ["depth"] = Number(row, $"{prefix}depth"), ["inset"] = Number(row, $"{prefix}inset"), ["edge"] = Edge(row, $"{prefix}edge"), ["roof"] = Text(row, roof),
        ["railBlock"] = Number(row, $"{prefix}rail_block"), ["canopy"] = canopy,
    };

    private static JsonObject Window(Dictionary<string, object?> row, string prefix) => new()
    {
        ["form"] = Text(row, $"{prefix}_form"), ["block"] = Number(row, $"{prefix}_block"), ["data"] = Number(row, $"{prefix}_data"), ["sill"] = Number(row, $"{prefix}_sill"),
        ["width"] = Number(row, $"{prefix}_width"), ["height"] = Number(row, $"{prefix}_height"), ["spacing"] = row.ContainsKey($"{prefix}_spacing") ? Number(row, $"{prefix}_spacing") : 3,
        ["hostBlock"] = row.ContainsKey($"{prefix}_host_block") ? Number(row, $"{prefix}_host_block") : -1, ["hostData"] = row.ContainsKey($"{prefix}_host_data") ? Number(row, $"{prefix}_host_data") : 0,
    };

    private static JsonObject Surface(List<(string Part, JsonNode Material, int Thickness)> bands, Dictionary<string, object?> row) => new()
    {
        ["field"] = First(bands, "field"), ["border"] = First(bands, "border"), ["borderWidth"] = Number(row, "border_width"), ["inlay"] = First(bands, "inlay"), ["inlayInset"] = Number(row, "inlay_inset"),
    };

    private static JsonObject Part(List<(string Part, JsonNode Material, int Thickness)> bands, string part, int extent, JsonObject? missing)
    {
        List<(JsonNode Material, int Thickness)> laid = [.. bands.Where(band => band.Part == part).Select(band => (band.Material.DeepClone(), band.Thickness))];
        if (laid.Count == 0)
            laid = missing is not null ? [(missing, 1)]
                : [(Solid(Blocks.Bedrock), 3), (new JsonObject { ["kind"] = "teamTint", ["blockId"] = Blocks.Wool, ["neutral"] = Solid(Blocks.Bedrock) }, 1), (Solid(Blocks.Bedrock), 1), (Solid(Blocks.Air), 1), (Solid(Blocks.Bedrock), 1)];
        return new JsonObject
        {
            ["stack"] = new JsonObject { ["bands"] = new JsonArray([.. laid.Select(band => new JsonObject { ["material"] = band.Material, ["thickness"] = band.Thickness })]) },
            ["extent"] = Math.Max(1, extent),
        };
    }

    private static JsonNode? First(List<(string Part, JsonNode Material, int Thickness)> bands, string part) => bands.Find(band => band.Part == part).Material?.DeepClone();

    private static JsonObject Solid(int id) => new() { ["kind"] = "solid", ["id"] = id, ["data"] = 0 };

    private static string? Edge(Dictionary<string, object?> row, string column) => Text(row, column) is "north" or "east" or "south" or "west" ? Text(row, column) : null;

    private static string Camel(string slug) => string.Concat(slug.Split('-').Select((word, at) => at == 0 || word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..]));

    internal static JsonNode? Parsed(string? json)
    {
        try { return json is null ? null : JsonNode.Parse(json); }
        catch (JsonException) { return null; }
    }

    internal static long Id(Dictionary<string, object?> row) => Convert.ToInt64(row["id"]);

    internal static int Number(Dictionary<string, object?> row, string column) => Convert.ToInt32(row[column] ?? 0);

    internal static string? Text(Dictionary<string, object?> row, string column) => row[column]?.ToString();

    internal static List<Dictionary<string, object?>> Rows(IDbConnection conn, IDbTransaction tx, string sql)
    {
        using var select = StoredJson.Command(conn, tx, sql, []);
        using var reader = select.ExecuteReader();
        var rows = new List<Dictionary<string, object?>>();
        while (reader.Read())
            rows.Add(Enumerable.Range(0, reader.FieldCount).ToDictionary(reader.GetName, at => reader.IsDBNull(at) ? null : reader.GetValue(at), StringComparer.Ordinal));
        return rows;
    }
}
