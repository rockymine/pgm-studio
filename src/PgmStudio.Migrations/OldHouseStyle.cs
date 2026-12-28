using System.Text.Json.Nodes;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Migrations;

/// <summary>Reads the shapes a house style was stored in before its parts were grouped.</summary>
internal static class OldHouseStyle
{
    private static readonly (string From, string To)[] RoofFields =
    [
        ("verge", "verge"), ("gable", "gable"), ("gableWindows", "gableWindows"), ("form", "form"), ("pitch", "pitch"), ("overhang", "overhang"),
        ("roofHole", "hole"), ("ridgeCap", "ridgeCap"), ("roofSlab", "slab"), ("roofSlabData", "slabData"),
    ];

    private static readonly (string From, string To)[] DoorFields = [("door", "door"), ("doorHead", "head"), ("doorWidth", "width"), ("doorHeight", "height")];

    private static readonly (string Block, string? Data, string Name)[] Named =
    [
        ("block", "data", "blockName"), ("hostBlock", "hostData", "hostBlockName"), ("fillBlock", "fillData", "fillBlockName"),
        ("slab", "slabData", "slabName"), ("stair", null, "stairName"), ("railBlock", null, "railBlockName"),
    ];

    /// <summary>Carries a style to the last shape it had as one record, in place.</summary>
    internal static void Upgrade(JsonObject style)
    {
        if (style["foundation"] is null && (style["sill"] ?? style["floor"] ?? style["surface"]) is not null)
            style["foundation"] = new JsonObject
            {
                ["plate"] = style["floor"]?.DeepClone(), ["surface"] = style["surface"]?.DeepClone(),
                ["footing"] = style["sill"] is JsonObject sill && sill["id"]?.ToJsonString() == "0" ? null : style["sill"]?.DeepClone(),
            };
        foreach (var name in new[] { "sill", "floor", "surface" }) style.Remove(name);

        var wasMaterial = style["roof"] is JsonObject flat && flat.ContainsKey("kind");
        if (wasMaterial || RoofFields.Any(field => style.ContainsKey(field.From)))
        {
            var roof = style["roof"]?.DeepClone() as JsonObject ?? [];
            style["roof"] = wasMaterial ? roof = new JsonObject { ["body"] = roof } : roof;
            Move(style, RoofFields, roof);
        }
        Move(style, [("doorEdge", "front")], style);
        if (DoorFields.Any(field => style.ContainsKey(field.From)))
        {
            var doorway = style["doorway"]?.DeepClone() as JsonObject ?? [];
            style["doorway"] = doorway;
            Move(style, DoorFields, doorway);
        }

        Restack(style["wall"]);
        Restack((style["foundation"] as JsonObject)?["plate"]);
        foreach (var storey in style["storeys"] as JsonArray ?? []) Restack((storey as JsonObject)?["wall"]);
        Number(style);
        Band(style);
        TerrainThemeJson.Upgrade(style);
    }

    private static void Band(JsonNode? node)
    {
        if (node is JsonArray list) foreach (var entry in list) Band(entry);
        if (node is not JsonObject part) return;
        if (part["kind"] is JsonValue kind && kind.TryGetValue<string>(out var word) && word == "voronoi" && part["bands"] is null)
        {
            var bands = new JsonArray();
            var rimWidth = part["rimWidth"] is JsonValue width && width.TryGetValue<int>(out var stated) ? stated : 0;
            if (rimWidth > 0 && part["rim"] is JsonObject rim)
                bands.Add(new JsonObject { ["material"] = rim.DeepClone(), ["depth"] = rimWidth });
            if (part["palette"] is JsonArray palette && palette.Count > 0 && palette[0] is { } fill)
                bands.Add(new JsonObject { ["material"] = fill.DeepClone(), ["depth"] = 1 });
            if (bands.Count > 0) part["bands"] = bands;
            part.Remove("palette"); part.Remove("rim"); part.Remove("rimWidth");
        }
        foreach (var (_, child) in part.ToList()) Band(child);
    }

    private static void Number(JsonNode? node)
    {
        if (node is JsonArray list) foreach (var entry in list) Number(entry);
        if (node is not JsonObject part) return;
        foreach (var (block, data, name) in Named)
            if (part[name] is JsonValue stated && stated.TryGetValue<string>(out var word) && Blocks.Named(word) is { } known)
            {
                part[block] ??= known.Id;
                if (data is not null) part[data] ??= known.Data;
                part.Remove(name);
            }
        foreach (var (_, child) in part.ToList()) Number(child);
    }

    private static void Move(JsonObject style, (string From, string To)[] fields, JsonObject part)
    {
        foreach (var (from, to) in fields)
            if (style.ContainsKey(from))
            {
                var value = style[from]?.DeepClone();
                style.Remove(from);
                part[to] = value;
            }
    }

    private static void Restack(JsonNode? node)
    {
        if (node is not JsonObject part || part["courses"] is not JsonArray courses) return;
        part["stack"] = TerrainThemeJson.Stacked(courses, "height");
        part.Remove("courses");
    }
}
