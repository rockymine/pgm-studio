using System.Text.Json;
using PgmStudio.Api.Endpoints;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>
/// Every operation the schema publishes carries a summary held to the route-summary surface and exactly one
/// tag naming its area. The schema at <c>/api/openapi/v1.json</c> is how an agent finds a route, so a summary
/// is the line it scans and the tag is the heading it scans under.
/// </summary>
[NotInParallel("api-db")]
public sealed class OperationSummaryTests
{
    /// <summary>A summary opens with what the route does, which a determiner or a question word cannot.</summary>
    private static readonly HashSet<string> NotAVerb = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "a", "an", "every", "one", "each", "what", "which", "whether", "how", "where", "who",
    };

    [Test]
    public async Task Every_operation_has_a_summary_held_to_its_surface()
    {
        var faults = new List<string>();
        foreach (var operation in await OperationsAsync())
        {
            if (string.IsNullOrWhiteSpace(operation.Summary))
            {
                faults.Add($"{operation.Name}: no summary");
                continue;
            }
            faults.AddRange(Writing.Check(operation.Summary, TextSurfaces.RouteSummary)
                .Select(fault => $"{operation.Name}: {fault.Rule.Id} ({fault.Excerpt}) in \"{operation.Summary}\""));
            var first = operation.Summary.Split(' ')[0];
            if (NotAVerb.Contains(first) || !char.IsUpper(first[0]))
                faults.Add($"{operation.Name}: \"{operation.Summary}\" opens with something other than a verb");
        }

        await Assert.That(faults).IsEmpty()
            .Because($"{faults.Count} summary fault(s):{Environment.NewLine}  "
                     + string.Join($"{Environment.NewLine}  ", faults));
    }

    [Test]
    public async Task Every_operation_carries_one_area_tag()
    {
        var areas = Enum.GetNames<Area>().ToHashSet();
        var wrong = (await OperationsAsync())
            .Where(operation => operation.Tags.Count != 1 || !areas.Contains(operation.Tags[0]))
            .Select(operation => $"{operation.Name}: [{string.Join(", ", operation.Tags)}]")
            .ToList();

        await Assert.That(wrong).IsEmpty()
            .Because($"{wrong.Count} operation(s) without exactly one area tag:{Environment.NewLine}  "
                     + string.Join($"{Environment.NewLine}  ", wrong));
    }

    /// <summary>Two routes under one heading with one summary leave the reader no way to choose between
    /// them.</summary>
    [Test]
    public async Task No_two_operations_in_an_area_share_a_summary()
    {
        var shared = (await OperationsAsync())
            .GroupBy(operation => (Area: operation.Tags.FirstOrDefault(), operation.Summary))
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key.Area} \"{group.Key.Summary}\": "
                             + string.Join(", ", group.Select(operation => operation.Name)))
            .ToList();

        await Assert.That(shared).IsEmpty()
            .Because(string.Join(Environment.NewLine, shared));
    }

    [Test]
    public async Task Every_area_is_described()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/openapi/v1.json"));
        var described = document.RootElement.GetProperty("tags").EnumerateArray()
            .Where(tag => tag.TryGetProperty("description", out var text) && text.GetString()?.Length > 0)
            .Select(tag => tag.GetProperty("name").GetString())
            .ToHashSet();

        await Assert.That(Enum.GetNames<Area>().Where(area => !described.Contains(area)).ToList()).IsEmpty();
    }

    /// <summary>Checks only the names swapped so far; the others are still in use.</summary>
    [Test]
    public async Task No_published_description_uses_a_retired_word()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/openapi/v1.json"));
        var found = Descriptions(document.RootElement, "")
            .SelectMany(entry => Writing.RetiredIn(Writing.Prose(entry.Text.Replace("<objective>", "")))
                .Where(hit => Swapped.Contains(hit.Name))
                .Select(hit => $"{entry.Path}: '{hit.Name}', which the glossary calls '{hit.Term}'"))
            .ToList();

        File.WriteAllText("/tmp/pairs/desc.json", JsonSerializer.Serialize(Descriptions(document.RootElement, "").Where(entry => Writing.RetiredIn(Writing.Prose(entry.Text.Replace("<objective>", ""))).Any(hit => Swapped.Contains(hit.Name))).Select(entry => new[] { entry.Path, entry.Text })));
        await Assert.That(found).IsEmpty().Because(string.Join(Environment.NewLine, found));
    }

    private static readonly HashSet<string> Swapped = new(StringComparer.OrdinalIgnoreCase)
        { "palette", "objective", "objective marker", "objective clearance", "capture point", "build region", "warning", "dressing", "destroyable", "intent" };

    private static IEnumerable<(string Path, string Text)> Descriptions(JsonElement element, string path) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(member =>
            member.Name is "description" or "summary" && member.Value.ValueKind == JsonValueKind.String
                ? [(path, member.Value.GetString()!)]
                : Descriptions(member.Value, $"{path}/{member.Name}")),
        JsonValueKind.Array => element.EnumerateArray().SelectMany((item, index) => Descriptions(item, $"{path}/{index}")),
        _ => [],
    };

    private readonly record struct Operation(string Name, string Summary, IReadOnlyList<string> Tags);

    private static async Task<List<Operation>> OperationsAsync()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/openapi/v1.json"));
        return
        [
            .. from path in document.RootElement.GetProperty("paths").EnumerateObject()
               from verb in path.Value.EnumerateObject()
               select new Operation($"{verb.Name.ToUpperInvariant()} {path.Name}",
                   verb.Value.TryGetProperty("summary", out var summary) ? summary.GetString() ?? "" : "",
                   verb.Value.TryGetProperty("tags", out var tags)
                       ? [.. tags.EnumerateArray().Select(tag => tag.GetString() ?? "")]
                       : [])
        ];
    }
}
