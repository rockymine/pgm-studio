using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>Names every part of a posted document that its reader did not use.</summary>
public static class DocumentShape
{
    /// <summary>Every property of <paramref name="node"/> that <paramref name="value"/> has nowhere to keep,
    /// as dotted paths in the document's own words (<c>roof.gable.verge</c>, <c>bands[1].materal</c>).
    /// Empty when the document was read whole.</summary>
    public static IReadOnlyList<string> Unread(JsonNode? node, object? value)
    {
        var unread = new List<string>();
        Walk(node, value, "", unread);
        return unread;
    }

    private static void Walk(JsonNode? node, object? value, string path, List<string> unread)
    {
        // A member typed as raw JSON keeps whatever was written under it — a sketch's dressing and each
        // entry of its theme registry are held that way — so nothing below one can be a name nobody read.
        // Walking in would compare the document against the properties of JsonElement itself and report
        // every field of a document that was kept whole.
        if (value is JsonElement or JsonNode or JsonDocument) return;
        var formOfItsConverter = value?.GetType().BaseType?.GetCustomAttribute<JsonConverterAttribute>() is not null;
        if (formOfItsConverter) return;

        switch (node)
        {
            // A dictionary's keys are data, not property names — a theme's buckets are named by the author,
            // and reading them as fields would report every one of them as unknown.
            case JsonObject obj when value is IDictionary map:
                foreach (var (key, child) in obj)
                    Walk(child, map.Contains(key) ? map[key] : null, Join(path, key), unread);
                return;

            case JsonObject obj when value is not null:
                var type = value.GetType();
                var fields = Fields(type);
                var discriminator = Discriminator(type);
                foreach (var (name, child) in obj)
                {
                    // The discriminator is read by the serializer to choose this very type and is not a
                    // property of it, so a walk over properties alone reports `kind` on every polymorphic
                    // value in every document — the false-positive flood that teaches an author to ignore
                    // the warnings, and then the real one goes past too.
                    if (string.Equals(name, discriminator, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!fields.TryGetValue(name, out var property)) { unread.Add(Join(path, name)); continue; }
                    Walk(child, Read(property, value), Join(path, name), unread);
                }
                return;

            // Zip by position: the reader kept them in order, so element i of the document is element i of
            // the value. A shorter value means entries were dropped, which is a different fault and not this
            // one's to name — as when a voronoi's palette carries only its first entry.
            case JsonArray array when value is IEnumerable items and not string:
                var kept = items.Cast<object?>().ToList();
                for (var i = 0; i < array.Count && i < kept.Count; i++)
                    Walk(array[i], kept[i], $"{path}[{i}]", unread);
                return;
        }
    }

    /// <summary>
    /// Where a document's fields can land on a type, keyed by the name the <b>document</b> uses: the
    /// <see cref="JsonPropertyNameAttribute"/>'s name where one renames a property, and the property's own
    /// name otherwise. Matching on the CLR name alone reports every renamed field as unread — a sketch shape
    /// states <c>min_x</c> and the property is <c>MinX</c> — which is the whole document for the three
    /// models an author writes.
    ///
    /// <para>A property the serializer skips outright (<see cref="JsonIgnoreAttribute"/> with no condition)
    /// is not a landing place, so a document naming one is naming something nothing reads. A conditional
    /// ignore is about <i>writing</i> and still reads, which is why only the unconditional form is dropped.</para>
    ///
    /// <para>Cached per type, because the walk asks this once for every object in the document and a board
    /// carries thousands of shapes.</para>
    /// </summary>
    private static readonly ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>> FieldsByType = new();

    private static Dictionary<string, PropertyInfo> Fields(Type type) => FieldsByType.GetOrAdd(type, static t =>
    {
        var fields = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<JsonIgnoreAttribute>() is { Condition: JsonIgnoreCondition.Always })
                continue;
            fields[property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? property.Name] = property;
        }
        return fields;
    });

    /// <summary>A property that throws when read tells us nothing about the document, so it is passed over
    /// rather than allowed to fail a read that was only ever asking about field names.</summary>
    private static object? Read(PropertyInfo property, object value)
    {
        if (!property.CanRead || property.GetIndexParameters().Length > 0) return null;
        try { return property.GetValue(value); }
        catch (TargetInvocationException) { return null; }
    }

    /// <summary>The property name a polymorphic hierarchy tags its concrete type with, declared on the base
    /// rather than on the value's own type — so the walk climbs to find it.</summary>
    private static string? Discriminator(Type type)
    {
        for (var t = type; t is not null; t = t.BaseType)
            if (t.GetCustomAttribute<JsonPolymorphicAttribute>() is { } polymorphic)
                return polymorphic.TypeDiscriminatorPropertyName ?? "$type";
        return null;
    }

    private static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";
}
