using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace PgmStudio.Api.Tests;

/// <summary>GET /measure: one measure taken of the pieces named, and why it is refused.</summary>
[NotInParallel("api-db")]
public sealed class MeasureReadEndpointTests
{
    private const string Board = """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-30,"min_z":-30,"max_x":30,"max_z":30,"height":10}],"groups":[]} }],
         "dressing":{"recipes":{"oak":{"kind":"tree","species":"oak","height":8},"small":{"kind":"boulder","size":2}},
           "pieces":[{"kind":"tree","id":"first","recipe":"oak","x":-10,"z":0},{"kind":"boulder","id":"rock","x":10,"z":0,"recipe":"small"}]}}
        """;

    private const string Distance = "distance, flat line, least";

    private static async Task<string> FinishedAsync(HttpClient client)
    {
        var create = await client.PostAsJsonAsync("/api/sketch", new { name = $"MQ {Guid.NewGuid():N}", mode = "none" });
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;
        var put = await client.PutAsync($"/api/map/{slug}/sketch", new StringContent(Board, Encoding.UTF8, "application/json"));
        await Assert.That(put.IsSuccessStatusCode).IsTrue();
        var finish = await client.PostAsync($"/api/map/{slug}/sketch/finish", null);
        await Assert.That(finish.IsSuccessStatusCode).IsTrue();
        return slug;
    }

    private static string Asking(string slug, string piece, string measure, string? against = null, string? more = null) =>
        $"/api/map/{slug}/measure?piece={piece}&measure={Uri.EscapeDataString(measure)}"
        + (against is null ? "" : $"&against={Uri.EscapeDataString(against)}") + more;

    [Test]
    public async Task A_question_answers_one_line_for_each_copy_of_the_piece()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var answered = await client.GetFromJsonAsync<JsonElement>(Asking(slug, "tree", Distance, "boulder", "&within=40"));
        var text = await client.GetStringAsync(Asking(slug, "tree", Distance, "boulder", "&within=40&format=text"));

        await Assert.That(answered.EnumerateArray().Single().GetProperty("measured").GetProperty("value").GetDouble()).IsGreaterThan(5);
        await Assert.That(text).StartsWith("tree:first:");
    }

    [Test]
    [Arguments("tree", "distance, nope", null, "", "measure")]
    [Arguments("tree", "cover, neighbours, ratio", null, "", "measure")]
    [Arguments("tree", "distance, flat line, least", null, "", "against")]
    [Arguments("tree", "distance, flat line, least", "shed", "", "against")]
    [Arguments("tree", "distance, flat line, least", "boulder", "&within=65", "within")]
    [Arguments("house", "distance, flat line, least", "boulder", "", "piece")]
    [Arguments("shed", "distance, flat line, least", "boulder", "", "piece")]
    public async Task A_question_without_an_answer_is_refused_at_the_word_at_fault(string piece, string measure, string? against, string more, string field)
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var refused = await client.GetAsync(Asking(slug, piece, measure, against, more));

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var finding = (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("findings")[0];
        await Assert.That(finding.GetProperty("field").GetString()).IsEqualTo(field);
    }
}
