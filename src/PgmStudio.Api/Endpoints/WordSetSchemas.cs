using System.Reflection;
using System.Text.Json;
using NJsonSchema;
using NJsonSchema.Generation;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>
/// Publishes a closed word set as the schema <c>enum</c> of the field that carries it.
///
/// <para>A field marked <see cref="WordSetAttribute"/> takes one of a handful of words and crosses as a
/// <c>string</c>, because the words are <c>const string</c>s that <c>Minecraft</c> and <c>Pgm</c> both write
/// and neither can see <c>Contracts</c>. West alone the document says <c>"type": "string"</c> and a caller
/// learns the words by being refused one; here the same schema says which words, so <c>/api-docs</c> offers
/// them and a generated client types the field.</para>
///
/// <para>The words come off the declaring class rather than being restated, so the schema cannot drift from
/// what the studio accepts. A word set with a <b>label</b> per word — a picker's list — publishes the ids,
/// which are what crosses.</para>
/// </summary>
internal sealed class WordSetSchemas : ISchemaProcessor
{
    public void Process(SchemaProcessorContext context)
    {
        if (context.ContextualType.Type is { IsEnum: true } set && context.Schema.Enumeration.Count > 0)
        {
            context.Schema.Enumeration.Clear();
            foreach (var member in Enum.GetValues(set))
                context.Schema.Enumeration.Add(JsonSerializer.SerializeToElement(member, set, WireJson.Options).GetString());
            // The reader takes an enum's word in any case, so the body check does too.
            (context.Schema.ExtensionData ??= new Dictionary<string, object?>())[BodyForm.AnyCaseKey] = true;
        }
        var fields = context.Schema.ActualTypeSchema.Properties;
        foreach (var property in context.ContextualType.Type
                     .GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (Declared(property) is not { } declared) continue;
            if (!fields.TryGetValue(SchemaFields.OnTheWire(property), out var schema)) continue;

            // A list of words takes them on its items: the list itself is never one of them.
            var takes = schema.Type.HasFlag(JsonObjectType.Array) && schema.Item is { } item ? item : schema;
            takes.Enumeration.Clear();
            foreach (var word in declared.Words) takes.Enumeration.Add(word);
            if (declared.AnyCase) (takes.ExtensionData ??= new Dictionary<string, object?>())[BodyForm.AnyCaseKey] = true;
        }
        if (typeof(IPointPlacement).IsAssignableFrom(context.ContextualType.Type)
            && context.ContextualType.Type.GetProperty(nameof(IPointPlacement.Turn)) is { } turned
            && fields.TryGetValue(SchemaFields.OnTheWire(turned), out var turn))
        {
            turn.Enumeration.Clear();
            foreach (var degrees in IPointPlacement.Turns) turn.Enumeration.Add(degrees);
        }
    }

    private static WordSetAttribute? Declared(PropertyInfo property) =>
        property.GetCustomAttribute<WordSetAttribute>()
        ?? Parameter(property)?.GetCustomAttribute<WordSetAttribute>();

    private static ParameterInfo? Parameter(PropertyInfo property) =>
        property.DeclaringType?.GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .FirstOrDefault(parameter => parameter.Name == property.Name);
}
