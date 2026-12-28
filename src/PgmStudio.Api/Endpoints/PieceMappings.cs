using System.Reflection;
using System.Text.Json.Serialization;
using NJsonSchema;
using NSwag.Generation.Processors;
using NSwag.Generation.Processors.Contexts;
using PgmStudio.Build.Reading;

namespace PgmStudio.Api.Endpoints;

/// <summary>Maps each kind of a piece that names a recipe to its schema, which the generator leaves out.</summary>
internal sealed class PieceMappings : IDocumentProcessor
{
    public void Process(DocumentProcessorContext context)
    {
        if (!context.Document.Components.Schemas.TryGetValue(nameof(PlacedPiece), out var placed)) return;
        foreach (var derived in typeof(PlacedPiece).GetCustomAttributes<JsonDerivedTypeAttribute>())
            if (derived.DerivedType.IsAssignableTo(typeof(RecipedPiece))
                && context.Document.Components.Schemas.TryGetValue(derived.DerivedType.Name, out var schema))
                placed.DiscriminatorObject!.Mapping[(string)derived.TypeDiscriminator!] = new JsonSchema { Reference = schema };
    }
}
