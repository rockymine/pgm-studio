using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace PgmStudio.World;

/// <summary>How high a piece is placed: its height difference to the ground, or an absolute course for its frame's y 0.</summary>
[JsonConverter(typeof(HeightJson))]
public abstract record Height
{
    /// <summary>Its frame's y 0 <paramref name="Difference"/> over the ground under it: the highest under a game piece's
    /// footprint, the lowest under a stated recipe's foot.</summary>
    public sealed record Area(int Difference) : Height;

    /// <summary>Each of its columns <paramref name="Difference"/> over the ground of that column.</summary>
    public sealed record Local(int Difference) : Height;

    /// <summary>Its frame's y 0 at course <paramref name="Y"/>.</summary>
    public sealed record Absolute(int Y) : Height;

    /// <summary>Whether it can hold its frame clear of the ground: at a course, or a difference over it.</summary>
    [JsonIgnore] public bool Raised => this is Absolute or Area { Difference: > 0 } or Local { Difference: > 0 };

    /// <summary>The difference to the ground under the whole footprint; null for any other height.</summary>
    [JsonIgnore] public int? OverGround => (this as Area)?.Difference;

    /// <summary>Standing level on the ground.</summary>
    public static readonly Height OnGround = new Area(0);
}

/// <summary>A stored height: <c>{"over": 2}</c> over the ground, <c>{"each": 0}</c> over each column's ground, <c>{"at": 70}</c> at a course.</summary>
public sealed class HeightJson : JsonConverter<Height>
{
    /// <summary>The member naming a height difference over the ground.</summary>
    public const string Over = "over";

    /// <summary>The member naming a height difference over the ground of each column.</summary>
    public const string Each = "each";

    /// <summary>The member naming an absolute course.</summary>
    public const string At = "at";

    /// <inheritdoc/>
    public override Height Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var node = JsonNode.Parse(ref reader) as JsonObject ?? throw new JsonException("a height is an object");
        if (node.Count != 1) throw new JsonException($"a height states one of '{Over}', '{Each}' or '{At}'");
        return node.Single() switch
        {
            ({ } name, var value) when name == Over => new Height.Area(Whole(name, value)),
            ({ } name, var value) when name == Each => new Height.Local(Whole(name, value)),
            ({ } name, var value) when name == At => new Height.Absolute(Whole(name, value)),
            var (name, _) => throw new JsonException($"'{name}' is not '{Over}', '{Each}' or '{At}'"),
        };
    }

    private static int Whole(string name, JsonNode? value) =>
        value is JsonValue stated && stated.TryGetValue<int>(out var blocks)
            ? blocks
            : throw new JsonException($"'{name}' is not a whole number");

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, Height value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        switch (value)
        {
            case Height.Area area: writer.WriteNumber(Over, area.Difference); break;
            case Height.Absolute absolute: writer.WriteNumber(At, absolute.Y); break;
            case Height.Local local: writer.WriteNumber(Each, local.Difference); break;
            default: throw new ArgumentOutOfRangeException(nameof(value), value, null);
        }
        writer.WriteEndObject();
    }
}
