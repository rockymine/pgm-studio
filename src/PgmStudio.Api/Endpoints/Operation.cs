using NSwag.Generation.AspNetCore;
using NSwag.Generation.Processors;
using NSwag.Generation.Processors.Contexts;

namespace PgmStudio.Api.Endpoints;

/// <summary>The part of the studio a route belongs to: a tool, or a service every tool shares. Each is one
/// tag in the published schema.</summary>
public enum Area
{
    Maps,
    Sketch,
    Configure,
    World,
    Generator,
    Shapes,
    Library,
    Notes,
    Access,
    Rules,
    Studio,
}

/// <summary>What a route does, in one sentence a caller scans, and the area it is filed under. The sentence
/// is held to the route-summary surface in <c>PgmStudio.Vocabulary.TextSurfaces</c>.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class OperationAttribute(Area area, string summary) : Attribute
{
    public Area Area { get; } = area;
    public string Summary { get; } = summary;
}

/// <summary>
/// Publishes each operation's <see cref="OperationAttribute"/>: its summary, and its area as the one tag. The
/// endpoint's own docstring, which the generator reads into the summary first, moves to the description.
/// </summary>
internal sealed class OperationSummaries : IOperationProcessor
{
    public bool Process(OperationProcessorContext context)
    {
        if (context is not AspNetCoreOperationProcessorContext aspNet) return true;
        var endpoint = aspNet.ApiDescription.ActionDescriptor.EndpointMetadata
            .OfType<FastEndpoints.EndpointDefinition>().FirstOrDefault();
        if (endpoint?.EndpointType.GetCustomAttributes(typeof(OperationAttribute), false)
                .FirstOrDefault() is not OperationAttribute declared) return true;

        var operation = context.OperationDescription.Operation;
        if (string.IsNullOrWhiteSpace(operation.Description) && !string.IsNullOrWhiteSpace(operation.Summary))
            operation.Description = Docstring(operation.Summary);
        operation.Summary = declared.Summary;
        operation.Tags = [declared.Area.ToString()];
        return true;
    }

    /// <summary>A docstring opens with the route it documents, <c>GET /api/maps —</c>, which the operation
    /// already states, and its line breaks are the source file's.</summary>
    private static string Docstring(string text)
    {
        text = System.Text.RegularExpressions.Regex.Replace(text.Trim(), @"\s*\n\s*", " ");
        var dash = text.IndexOf(" — ", StringComparison.Ordinal);
        var opening = dash > 0 ? text[..dash] : "";
        var body = opening.Contains("/api", StringComparison.Ordinal)
                   && opening.Split(' ')[0] is "GET" or "POST" or "PUT" or "PATCH" or "DELETE"
            ? text[(dash + 3)..]
            : text;
        return body.Length > 0 ? char.ToUpperInvariant(body[0]) + body[1..] : body;
    }
}
