using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>A part of a stated form the record cannot hold.</summary>
/// <param name="Field">Its path.</param>
/// <param name="Detail">What is wrong there.</param>
/// <param name="None">How the part says it is not wanted, or null.</param>
public readonly record struct UnreadablePart(string Field, string Detail, JsonNode? None);

/// <summary>Reads and writes the form of a house.</summary>
public static class HouseStyleJson
{
    /// <summary>Names in camel case, enums by name.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>The form as one JSON object.</summary>
    public static string Serialize(HouseStyle style) => JsonSerializer.Serialize(style, Options);

    /// <summary>Reads a form, refused where the record cannot hold a part of it.</summary>
    public static HouseStyle Deserialize(string json) => Deserialize(json, out _);

    /// <summary>Reads a form and names every field of it that was not read.</summary>
    public static HouseStyle Deserialize(string json, out IReadOnlyList<string> unread)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new JsonException("is empty");
        var node = JsonNode.Parse(json) ?? throw new JsonException("is null");
        if (Unreadable(node) is { } fault)
            throw new DocumentFault(fault.Field, fault.Detail, NoneEdit(DocumentNames.Request, fault));
        var style = node.Deserialize<HouseStyle>(Options)!;
        unread = DocumentShape.Unread(node, style);
        return style;
    }

    /// <summary>Reads a form, or answers <paramref name="fallback"/> where none can be read.</summary>
    public static HouseStyle DeserializeOr(string? json, HouseStyle fallback)
    {
        if (string.IsNullOrWhiteSpace(json)) return fallback;
        try { return Deserialize(json); }
        catch (JsonException) { return fallback; }
    }

    /// <summary>The edit that says the part is not wanted, or null for none.</summary>
    public static DocumentEdit? NoneEdit(string document, UnreadablePart fault) =>
        fault.None is { } none
            ? DocumentEdit.Of(document, fault.Field, DocumentEdit.Set, none, $"set `{fault.Field}` to {none.ToJsonString()}")
            : null;

    /// <summary>The first part of a stated form the record cannot hold, or null.</summary>
    public static UnreadablePart? Unreadable(JsonNode? node, string path = "") =>
        node is null ? null : Unreadable(node, typeof(HouseStyle), path);

    private static UnreadablePart? Unreadable(JsonNode node, Type type, string path)
    {
        if (node is JsonArray items && ElementType(type) is { } element)
        {
            if (items.Count == 0) return new(path, "holds no storey", null);
            for (var at = 0; at < items.Count; at++)
                if (items[at] is not { } item) return new($"{path}[{at}]", "is stated as null", null);
                else if (Unreadable(item, element, $"{path}[{at}]") is { } inItem) return inItem;
            return null;
        }
        if (node is not JsonObject stated) return null;
        foreach (var (name, value) in stated)
        {
            if (type.GetProperties().FirstOrDefault(known => string.Equals(known.Name, name, StringComparison.OrdinalIgnoreCase)) is not { } property) continue;
            var where = path.Length == 0 ? name : $"{path}.{name}";
            if (value is not null)
            {
                if (Unreadable(value, property.PropertyType, where) is { } nested) return nested;
            }
            else if (DeclaredNullability.IsNonNullable(property)) return new(where, "is stated as null", NoneOf(property.PropertyType));
        }
        return null;
    }

    private static JsonNode? NoneOf(Type part) =>
        part == typeof(WindowStyle) || part == typeof(DoorHeadStyle) ? new JsonObject { ["form"] = "none" }
        : part == typeof(int) ? JsonValue.Create(0)
        : part == typeof(bool) ? JsonValue.Create(false)
        : null;

    private static Type? ElementType(Type type) =>
        type != typeof(string) && type.IsGenericType && type.GetGenericArguments() is [var element]
        && typeof(System.Collections.IEnumerable).IsAssignableFrom(type) ? element : null;
}
