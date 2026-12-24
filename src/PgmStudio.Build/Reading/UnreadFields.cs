using System.Text.Json;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Sketch;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What a layout states and no reader of its parts reads, for the parts that read at all.</summary>
public static class UnreadFields
{
    /// <summary>The paths of the fields the themes and the biome of a layout state and their readers do not have.</summary>
    public static IReadOnlyList<string> OfPaint(string layoutJson)
    {
        var layout = SketchLayout.Stated(layoutJson);
        var unread = new List<string>();
        foreach (var (id, theme) in layout?.Themes ?? [])
            unread.AddRange(Under($"themes.{id}", theme, json => { TerrainThemeJson.Deserialize(json, out var fields); return fields; }));
        if (layout?.Biome is { } biome)
            unread.AddRange(Under("biome", biome, json => { TerrainThemeJson.DeserializeBiome(json, out var fields); return fields; }));
        return unread;
    }

    /// <summary>The numbers the modifiers of a layout state that their operations do not read.</summary>
    public static Findings OfModifiers(string layoutJson) =>
        SketchLayout.Stated(layoutJson) is { } layout ? FieldCheck.Of(ModifierFields.Rows, layout) : Findings.None;

    private static IEnumerable<string> Under(string path, JsonElement stated, Func<string, IReadOnlyList<string>> read)
    {
        try { return read(stated.GetRawText()).Select(field => $"{path}.{field}"); }
        catch (JsonException) { return []; }
    }
}
