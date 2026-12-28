using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Export.Authors;

namespace PgmStudio.Api.Services;

/// <summary>
/// The two map-wide entries of a sketch's finish that are neither a registry nor a list: the shells its rooms
/// are stamped in, and the biome its columns carry. Read and written without the caller holding the layout.
/// </summary>
public static class SketchFinishWrite
{
    /// <summary>The two parts of <c>roomStyles</c>, which are the words the stored layout uses. Not
    /// vocabulary: these two routes are the only consumers, so the set is their constant.</summary>
    public static readonly string[] RoomParts = ["wool", "spawn"];

    /// <summary>Whether a body states the house of a room: a form and a paint, or <c>null</c> for open ground.</summary>
    /// <param name="json">The body.</param>
    /// <param name="room">What it states.</param>
    /// <param name="unread">The fields of the form that are dropped.</param>
    public static bool RoomStated(string json, out JsonNode? room, out IReadOnlyList<string> unread)
    {
        (room, unread) = (null, []);
        try { room = JsonNode.Parse(json); }
        catch (JsonException) { return false; }
        if (room is null) return true;
        if (room is not JsonObject stated || stated["style"] is not JsonObject form) return false;
        try { HouseStyleJson.Deserialize(form.ToJsonString(), out unread); }
        catch (JsonException) { return true; }
        unread = [.. unread.Select(field => $"style.{field}")];
        return true;
    }

    /// <summary>What a body states as a biome field, or null where it states none.</summary>
    public static BiomeField? BiomeStated(string json)
    {
        try { return TerrainThemeJson.DeserializeBiome(json); }
        catch (JsonException) { return null; }
    }

    /// <summary>Whether the layout binds this room part at all — what tells a delete from a 404. An explicit
    /// null counts as bound, because asking for open ground is a statement and removing it is a change.</summary>
    public static bool Binds(string? layoutJson, string part) =>
        SketchGeometryEdit.Root(layoutJson)["roomStyles"] is JsonObject styles && styles.ContainsKey(part);

    /// <summary>Whether the layout states a biome field.</summary>
    public static bool HasBiome(string? layoutJson) => SketchGeometryEdit.Root(layoutJson)["biome"] is not null;

    /// <summary>The layout with one room part bound to <paramref name="style"/>, or unbound where it is null.
    /// A <see cref="JsonValue"/> holding null binds open ground; removing the key entirely restores the
    /// bedrock box, which are different answers and both reachable.</summary>
    public static string WithRoomStyle(string? layoutJson, string part, JsonNode? style, bool unbind)
    {
        var root = SketchGeometryEdit.Root(layoutJson);
        if (root["roomStyles"] is not JsonObject styles) root["roomStyles"] = styles = [];
        styles.Remove(part);
        if (!unbind) styles[part] = style;
        return root.ToJsonString();
    }

    /// <summary>The layout with its biome field set, or without one where it is null — which is plains
    /// everywhere, and what every board that states none already exports as.</summary>
    public static string WithBiome(string? layoutJson, JsonNode? biome)
    {
        var root = SketchGeometryEdit.Root(layoutJson);
        root.Remove("biome");
        if (biome is not null) root["biome"] = biome;
        return root.ToJsonString();
    }
}
