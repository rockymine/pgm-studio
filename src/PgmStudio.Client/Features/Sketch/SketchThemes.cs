using System.Text.Json;

namespace PgmStudio.Client.Features.Sketch;

/// <summary>What the Theme phase shows of the map's finish, announced whole on every change.</summary>
/// <param name="Ids">The theme ids, in registry order.</param>
/// <param name="Documents">Each theme's document as JSON text, by theme id.</param>
/// <param name="MapTheme">The theme of ground no shape covers, or empty.</param>
/// <param name="ShapeThemes">The theme of every shape that states one, by shape id.</param>
/// <param name="Sources">The library row each theme was copied from, by theme id.</param>
/// <param name="ShapeCount">How many shapes the map has over every layer.</param>
/// <param name="RoomStyles">The shell of each room kind as JSON text.</param>
/// <param name="OpenRooms">The room kinds that are a pad on open ground.</param>
/// <param name="BiomeSource">The library row the biome was copied from, or 0.</param>
/// <param name="BiomeJson">The biome field as JSON text, or empty.</param>
/// <param name="PaintJson">The paint rules as JSON array text.</param>
/// <param name="ModifierIds">The ids of the modifiers.</param>
public sealed record SketchThemes(
    IReadOnlyList<string> Ids,
    IReadOnlyDictionary<string, string> Documents,
    string MapTheme,
    IReadOnlyDictionary<string, string> ShapeThemes,
    IReadOnlyDictionary<string, long> Sources,
    int ShapeCount,
    IReadOnlyDictionary<string, string> RoomStyles,
    IReadOnlySet<string> OpenRooms,
    long BiomeSource,
    string BiomeJson,
    string PaintJson = "[]",
    IReadOnlyList<string>? ModifierIds = null)
{
    /// <summary>A board with nothing stated, which is what the host holds until the bridge announces one.</summary>
    public static readonly SketchThemes Empty = new(
        [], new Dictionary<string, string>(), "", new Dictionary<string, string>(), new Dictionary<string, long>(), 0,
        new Dictionary<string, string>(), new HashSet<string>(), 0, "");

    public static SketchThemes Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var ids = new List<string>();
        var documents = new Dictionary<string, string>();
        if (Object(root, "themes") is { } themes)
            foreach (var theme in themes.EnumerateObject())
            {
                ids.Add(theme.Name);
                documents[theme.Name] = theme.Value.GetRawText();
            }

        var shapeThemes = new Dictionary<string, string>();
        if (Object(root, "shapeThemes") is { } assigned)
            foreach (var shape in assigned.EnumerateObject())
                if (shape.Value.ValueKind == JsonValueKind.String) shapeThemes[shape.Name] = shape.Value.GetString() ?? "";

        var sources = new Dictionary<string, long>();
        if (Object(root, "themeSources") is { } copied)
            foreach (var source in copied.EnumerateObject())
                if (source.Value.ValueKind == JsonValueKind.Number) sources[source.Name] = source.Value.GetInt64();

        // A kind that is absent has never been asked, and one holding a JSON null was asked for no building at
        // all: the two bind differently, so the object is read for presence rather than for a value.
        var rooms = new Dictionary<string, string>();
        var open = new HashSet<string>();
        if (Object(root, "roomStyles") is { } styles)
            foreach (var style in styles.EnumerateObject())
                if (style.Value.ValueKind == JsonValueKind.Null) open.Add(style.Name);
                else rooms[style.Name] = style.Value.GetRawText();

        long biomeSource = 0;
        var biomeJson = "";
        if (Object(root, "biome") is { } biome)
        {
            if (biome.TryGetProperty("source", out var source) && source.ValueKind == JsonValueKind.Number)
                biomeSource = source.GetInt64();
            if (Object(biome, "field") is { } field) biomeJson = field.GetRawText();
        }

        return new SketchThemes(
            ids,
            documents,
            root.TryGetProperty("mapTheme", out var mapTheme) && mapTheme.ValueKind == JsonValueKind.String
                ? mapTheme.GetString() ?? "" : "",
            shapeThemes,
            sources,
            root.TryGetProperty("shapeCount", out var count) && count.ValueKind == JsonValueKind.Number ? count.GetInt32() : 0,
            rooms,
            open,
            biomeSource,
            biomeJson,
            root.TryGetProperty("paint", out var paint) && paint.ValueKind == JsonValueKind.Array ? paint.GetRawText() : "[]",
            root.TryGetProperty("modifierIds", out var modifierIds) && modifierIds.ValueKind == JsonValueKind.Array
                ? [.. modifierIds.EnumerateArray().Where(id => id.ValueKind == JsonValueKind.String).Select(id => id.GetString() ?? "")]
                : []);
    }

    private static JsonElement? Object(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var child) && child.ValueKind == JsonValueKind.Object ? child : null;
}
