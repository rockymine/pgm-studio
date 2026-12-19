using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Geom;

namespace PgmStudio.Pgm.Authoring;

/// <summary>Reads a rectangle list from a JSON array, a single object or null, and always writes an array.</summary>
public sealed class RectListJsonConverter : JsonConverter<List<Rectangle>>
{
    // Opt into null handling so a legacy `"protection": null` reaches Read (→ empty list) instead of STJ
    // setting the property to null itself (which would NRE the generators' `.Count`).
    public override bool HandleNull => true;

    public override List<Rectangle> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return new();
            case JsonTokenType.StartObject:               // legacy single rect
                return new() { JsonSerializer.Deserialize<Rectangle>(ref reader, options) };
            case JsonTokenType.StartArray:
                var list = new List<Rectangle>();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                    list.Add(JsonSerializer.Deserialize<Rectangle>(ref reader, options));
                return list;
            default:
                throw new JsonException("is not a rectangle or a list of rectangles");
        }
    }

    public override void Write(Utf8JsonWriter writer, List<Rectangle> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var r in value) JsonSerializer.Serialize(writer, r, options);
        writer.WriteEndArray();
    }
}
