using System.Text.Json;
using FastEndpoints;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Every worked example, one row each, narrowed by name or group.</summary>
[Operation(Area.Studio, "List every worked example with its body")]
public sealed class ExamplesEndpoint : EndpointWithoutRequest<List<ExampleDto>>
{
    public override void Configure()
    {
        Get("/examples");
        Description(b => b.AlsoText().Refuses(400).Reads(
            new QueryWord("name", "The one example of this name, `winding-stroke`."),
            new QueryWord("group", "Only the examples of this building block or area.", WorkedExamples.Groups)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var name = Query<string>("name", isRequired: false);
        var asked = Query<string>("group", isRequired: false);
        var group = WorkedExamples.Groups.FirstOrDefault(each => string.Equals(each, asked, StringComparison.OrdinalIgnoreCase));
        if (asked is not null && group is null)
        {
            await Refusals.WriteAsync(HttpContext, 400, "unknown group",
                [new Finding(RequestRules.Unreadable,
                    $"the request's `group` is not one of {string.Join(", ", WorkedExamples.Groups)}", Field: "group")],
                ct);
            return;
        }

        var found = WorkedExamples.All
            .Where(example => name is null || string.Equals(example.Name, name, StringComparison.OrdinalIgnoreCase))
            .Where(example => group is null || example.Group == group)
            .ToList();
        if (TextAnswer.Wanted(HttpContext)) await TextAnswer.WriteAsync(HttpContext, Text(found), ct);
        else await Send.OkAsync([.. found.Select(Row)], ct);
    }

    private static ExampleDto Row(WorkedExamples.Example example)
    {
        using var body = JsonDocument.Parse(example.Json);
        return new ExampleDto(example.Name, example.Group, example.Summary,
            example.Verb is null ? null : $"{example.Verb} {example.Route}", example.Shape, body.RootElement.Clone());
    }

    private static string Text(IReadOnlyList<WorkedExamples.Example> examples) =>
        string.Concat(examples.GroupBy(example => example.Group, StringComparer.Ordinal)
            .Select(group => $"{group.Key}\n{string.Concat(group.Select(example => $"  {example.Name}: {example.Summary}\n"))}"));
}
