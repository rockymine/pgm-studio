using System.Reflection;
using NJsonSchema;
using NJsonSchema.Generation;
using PgmStudio.Build.Reading;

namespace PgmStudio.Api.Endpoints;

/// <summary>Publishes the field that names a block beside each field that states one by number.</summary>
internal sealed class BlockNameFields : ISchemaProcessor
{
    public void Process(SchemaProcessorContext context)
    {
        if (context.Schema.HasReference) return;
        var type = context.ContextualType.Type;
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var field = SchemaFields.OnTheWire(property);
            if (BlockNaming.Beside(type, field) is not { } name) continue;
            var holder = context.Schema.AllOf.Prepend(context.Schema).FirstOrDefault(part => part.Properties.ContainsKey(field));
            if (holder is null || holder.Properties.ContainsKey(name)) continue;
            holder.Properties[name] = new JsonSchemaProperty
            {
                Type = JsonObjectType.String,
                Description = $"The game name of the block `{field}` states, beside it or in its place.",
            };
        }
    }
}
