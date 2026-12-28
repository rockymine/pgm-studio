using System.Reflection;
using NJsonSchema.Generation;
using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Names the studio's part words in the description of each field that takes one.</summary>
internal sealed class PartWordFields : ISchemaProcessor
{
    private static readonly string Named = " The studio's words: " + string.Join(", ", typeof(StampParts)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.IsLiteral && field.FieldType == typeof(string))
        .Select(field => (string)field.GetRawConstantValue()!)
        .Where(word => !word.Contains('/'))
        .Distinct().Order(StringComparer.Ordinal).Select(word => $"`{word}`")) + ".";

    public void Process(SchemaProcessorContext context)
    {
        if (context.Schema.HasReference) return;
        var type = context.ContextualType.Type;
        if (type != typeof(MaskJson) && type != typeof(PlacementRuleJson)) return;
        if (context.Schema.Properties.TryGetValue("parts", out var parts)) parts.Description += Named;
    }
}
