using Newtonsoft.Json.Linq;
using NSwag;
using NSwag.Generation.Processors;
using NSwag.Generation.Processors.Contexts;

namespace PgmStudio.Api.Endpoints;

/// <summary>Publishes each routed example as its operation's example, under its name (<see cref="WorkedExamples"/>).</summary>
internal sealed class DocumentedExamples : IOperationProcessor
{
    public bool Process(OperationProcessorContext context)
    {
        var operation = context.OperationDescription;
        if (operation.Operation.RequestBody?.Content is not { } content) return true;

        foreach (var example in WorkedExamples.All)
        {
            if (example.Verb is null || example.Path != operation.Path
                || !string.Equals(example.Verb, operation.Method, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var (media, body) in content)
                if (media.Contains("json", StringComparison.OrdinalIgnoreCase))
                    body.Examples[example.Name] = new OpenApiExample
                    {
                        Summary = example.Route != example.Path ? $"{example.Summary}, sent to {example.Route}" : example.Summary,
                        Value = JToken.Parse(example.Json),
                    };
        }
        return true;
    }
}
