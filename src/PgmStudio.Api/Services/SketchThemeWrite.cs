using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Export.Authors;

namespace PgmStudio.Api.Services;

/// <summary>One entry of a map's terrain themes, read and written without the whole layout.</summary>
public static class SketchThemeWrite
{
    /// <summary>Whether the registry carries this id at all — what tells a delete from a 404, and asked of
    /// the raw registry rather than of the parsed themes so an entry too malformed to read is still one that
    /// can be removed.</summary>
    public static bool Carries(string? layoutJson, string id) =>
        Registry(layoutJson) is { } themes && themes.ContainsKey(id);

    /// <summary>Which theme the map defaults to, or null where it states none.</summary>
    public static string? MapThemeOf(string? layoutJson) =>
        SketchGeometryEdit.Root(layoutJson)["mapTheme"]?.GetValue<string>();

    /// <summary>The layout with <paramref name="id"/> carrying <paramref name="theme"/>, or without that id
    /// at all where the theme is null.</summary>
    public static string With(string? layoutJson, string id, JsonNode? theme)
    {
        var root = SketchGeometryEdit.Root(layoutJson);
        if (root["themes"] is not JsonObject themes) root["themes"] = themes = [];
        themes.Remove(id);
        if (theme is not null) themes[id] = theme;
        return root.ToJsonString();
    }

    /// <summary>The layout with its map default set, or cleared where the theme is null or empty.</summary>
    public static string WithMapTheme(string? layoutJson, string? theme)
    {
        var root = SketchGeometryEdit.Root(layoutJson);
        if (string.IsNullOrEmpty(theme)) root.Remove("mapTheme");
        else root["mapTheme"] = theme;
        return root.ToJsonString();
    }

    private static JsonObject? Registry(string? layoutJson) => SketchGeometryEdit.Root(layoutJson)["themes"] as JsonObject;
}
