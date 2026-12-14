using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.Geom;

/// <summary>
/// Reads and writes a <see cref="CellRect"/> as the four-element array <c>[x, z, w, h]</c>, the form the
/// stored plans the plans-to-sketches migration reads carry.
///
/// <para>It hangs off the type itself rather than the properties, so every consumer agrees on the wire form by
/// default.</para>
/// </summary>
public sealed class CellRectJsonConverter : JsonConverter<CellRect>
{
    public override CellRect Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException("is not a list of four numbers");

        Span<int> v = stackalloc int[4];
        var n = 0;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType != JsonTokenType.Number)
                throw new JsonException("holds a value that is not a number");
            // Tolerate a longer array by ignoring the tail, matching the bare int[] this replaced: a
            // hand-written plan that carried extra entries loaded before, so it still loads.
            if (n < 4) v[n] = reader.GetInt32();
            n++;
        }
        return new CellRect(v[0], v[1], v[2], v[3]);
    }

    public override void Write(Utf8JsonWriter writer, CellRect value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Z);
        writer.WriteNumberValue(value.Width);
        writer.WriteNumberValue(value.Height);
        writer.WriteEndArray();
    }
}
