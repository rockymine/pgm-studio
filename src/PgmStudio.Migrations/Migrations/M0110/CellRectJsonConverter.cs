using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.Migrations.Migrations.M0110;

internal sealed class CellRectJsonConverter : JsonConverter<CellRect>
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
