using PgmStudio.Build.Reading;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Data.Map;
using PgmStudio.Export;
using PgmStudio.Data.Schema;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>Reads and writes a map's dressing inside its sketch layout.</summary>
public static class SketchDressingWrite
{
    /// <summary>The stored dressing, or an empty document where the map has none. A layout that will not read
    /// as a dressing document throws <see cref="DressingParseException"/>, which the endpoint answers as
    /// <c>DR-DOC</c>.</summary>
    public static DressingDoc Read(string? layoutJson)
    {
        if (string.IsNullOrWhiteSpace(layoutJson)) return DressingDoc.Empty;
        return DressingScope.DocOf(layoutJson);
    }

    /// <summary>The layout with <paramref name="doc"/> as its <c>dressing</c>, every other key as stored.</summary>
    public static string With(string? layoutJson, DressingDoc doc)
    {
        var layout = string.IsNullOrWhiteSpace(layoutJson)
            ? new JsonObject()
            : JsonNode.Parse(layoutJson) as JsonObject ?? new JsonObject();
        layout["dressing"] = JsonNode.Parse(DressingJson.Serialize(doc));
        return layout.ToJsonString();
    }

    /// <summary>Whether a body states one placement of a kind the reader knows. One that does not is the
    /// request's own fault (<c>RQ1</c>), answered where the body is read.</summary>
    public static bool StatesPlacement(string json)
    {
        try
        {
            return JsonNode.Parse(json) is JsonObject body && body["kind"] is JsonValue kind
                && kind.TryGetValue<string>(out var word) && PlacedPiece.Kinds.Contains(word);
        }
        catch (JsonException) { return false; }
    }

    /// <summary>The placement a body states, with the recipe it names.</summary>
    public static PlacedPiece Stated(string json, DressingDoc doc) => DressingJson.DeserializePiece(json, doc);

}
