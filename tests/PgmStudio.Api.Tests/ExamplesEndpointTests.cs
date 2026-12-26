using System.Net;
using System.Text.Json;
using PgmStudio.Api.Endpoints;

namespace PgmStudio.Api.Tests;

/// <summary><c>GET /api/examples</c>: whole rows as JSON, names and sentences as text, narrowed as the rules are.</summary>
[NotInParallel("api-db")]
public sealed class ExamplesEndpointTests
{
    [Test]
    public async Task A_name_and_a_group_narrow_and_a_group_nothing_has_is_refused()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var all = await RowsAsync(client, "");
        await Assert.That(all.Count).IsEqualTo(WorkedExamples.All.Count);

        var one = await RowsAsync(client, "?name=mask-slope");
        await Assert.That(one.Single().GetProperty("body").GetProperty("id").GetString()).IsEqualTo("scree");

        var masks = await RowsAsync(client, "?group=mask");
        await Assert.That(masks.Count).IsEqualTo(WorkedExamples.All.Count(example => example.Group == "mask"));

        await Assert.That(await RowsAsync(client, "?name=no-such-example")).IsEmpty();

        var refused = await client.GetAsync("/api/examples?group=no-such-group");
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.Content.ReadAsStringAsync()).Contains("mask");
    }

    [Test]
    public async Task The_text_answer_is_each_name_and_sentence_under_its_group()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var text = await client.GetStringAsync("/api/examples?format=text&group=notes");

        await Assert.That(text).StartsWith("notes\n  map-note: A note about the whole map\n");
        await Assert.That(text).DoesNotContain("\"body\"");
    }

    private static async Task<List<JsonElement>> RowsAsync(HttpClient client, string query)
    {
        using var document = JsonDocument.Parse(await client.GetStringAsync($"/api/examples{query}"));
        return [.. document.RootElement.EnumerateArray().Select(row => row.Clone())];
    }
}
