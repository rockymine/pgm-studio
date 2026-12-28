using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;

namespace PgmStudio.Api.Tests;

/// <summary>
/// Every way the API says no says it in one shape: <c>{error, message, findings[]}</c>, and every finding
/// carries a rule id <c>GET /api/rules</c> can explain.
///
/// <para>The point of one envelope is that a caller writes one parser for a refusal, and that holds only while
/// every route keeps it — a single route answering a bare <c>{error}</c>, FastEndpoints' own <c>{errors}</c>
/// or a bodiless 404 costs the caller the guarantee, whatever the other hundred and sixty do. So the
/// assertion is over the <em>kinds</em> of failure rather than over one route: a request that cannot be read,
/// a subject that does not exist, a parameter outside a closed set, a world the studio will not fetch, and a
/// board with nothing on it.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class RefusalEnvelopeTests
{
    [Test]
    [Arguments("GET", "/api/map/no-such-map/sketch", null, 404, "RQ4")]
    [Arguments("POST", "/api/map/import-folder", """{"folder":"no-such-world"}""", 404, "RQ4")]
    [Arguments("POST", "/api/map/import-url", """{"url":"http://example.com/w.zip"}""", 400, "RQ1")]
    [Arguments("POST", "/api/map/import-url", """{"url":"https://not-allowed.example/w.zip"}""", 403, "IM1")]
    [Arguments("POST", "/api/terrain/material-preview?format=png&view=nope",
               """{"kind":"solid","id":1,"data":0}""", 400, "RQ1")]
    public async Task Every_refusal_answers_the_envelope(
        string verb, string route, string? body, int status, string rule)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var request = new HttpRequestMessage(new HttpMethod(verb), route);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await client.SendAsync(request);

        await Assert.That((int)response.StatusCode).IsEqualTo(status)
            .Because($"{verb} {route} answered {await response.Content.ReadAsStringAsync()}");
        await Envelope(response, rule);
    }

    /// <summary>A part of the sketch the map does not hold is refused by name, whichever part it is.</summary>
    [Test]
    [Arguments("GET", "themes/nope", "nope")]
    [Arguments("DELETE", "themes/nope", "nope")]
    [Arguments("DELETE", "room-styles/wool", "wool")]
    [Arguments("GET", "biome", "biome")]
    [Arguments("DELETE", "biome", "biome")]
    [Arguments("PATCH", "pieces/nope", "nope")]
    [Arguments("DELETE", "pieces/nope", "nope")]
    public async Task A_missing_part_of_a_sketch_answers_the_envelope(string verb, string part, string named)
    {
        using var client = await SketchBoard.FreshAsync();

        var request = new HttpRequestMessage(new HttpMethod(verb), $"/api/map/{SketchBoard.Slug}/sketch/{part}");
        if (verb == "PATCH") request.Content = new StringContent("""{"kind":"tree","x":1,"z":1}""", Encoding.UTF8, "application/json");
        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That((await Envelope(response, "RQ4")).GetProperty("message").GetString()).Contains(named);
    }

    /// <summary>A request no route takes is refused in the same shape: an address nobody serves, a served one asked
    /// with the wrong verb, and a body of a type the route does not read.</summary>
    [Test]
    [Arguments("GET", "/api/maps/nope", null, 404, "RQ22")]
    [Arguments("GET", "/api/nope.json", null, 404, "RQ22")]
    [Arguments("POST", "/api/nope", null, 404, "RQ22")]
    [Arguments("DELETE", "/api/health", null, 405, "RQ22")]
    [Arguments("PUT", "/api/map/any/sketch", "text/plain", 415, "RQ1")]
    public async Task A_request_no_route_takes_answers_the_envelope(
        string verb, string route, string? contentType, int status, string rule)
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var request = new HttpRequestMessage(new HttpMethod(verb), route);
        if (contentType is not null) request.Content = new StringContent("{}", Encoding.UTF8, contentType);
        var response = await client.SendAsync(request);

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Envelope(response, rule);
        if (status == 405) await Assert.That(response.Content.Headers.Allow).IsEquivalentTo(new[] { "GET" });
    }

    /// <summary>A request for text is refused in text, by a route and by the binder in front of one: the gate's label,
    /// then one line per finding.</summary>
    [Test]
    [Arguments("GET", "/api/map/no-such-map/report?format=text", null, 404, "no such map", "RQ4")]
    [Arguments("GET", "/api/nope?format=text", null, 404, "no such address", "RQ22")]
    [Arguments("POST", "/api/themes?format=text", """{"name":""", 400, "request will not read", "RQ1")]
    public async Task A_request_for_text_is_refused_in_text(
        string verb, string route, string? body, int status, string error, string rule)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var request = new HttpRequestMessage(new HttpMethod(verb), route);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await client.SendAsync(request);
        var lines = (await response.Content.ReadAsStringAsync()).TrimEnd().Split('\n');

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("text/plain");
        await Assert.That(lines[0]).IsEqualTo(error);
        await Assert.That(lines.Length).IsGreaterThan(1);
        await Assert.That(lines[1]).Contains(rule);
    }

    [Test]
    public async Task Finishing_a_board_with_nothing_drawn_is_refused_by_name()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var slug = (await (await client.PostAsJsonAsync("/api/sketch", new { name = "Blank" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;

        var finished = await client.PostAsync($"/api/map/{slug}/sketch/finish", null);
        await Assert.That(finished.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableContent);
        await Envelope(finished, "SK7");
    }

    /// <summary>
    /// The entity write path is many routes deep, so the assertion is over the <em>faults</em> rather than
    /// over the routes: one per kind a request
    /// can fail with, each through a different editor. The document faults <c>ED1</c> and <c>ED2</c> are not
    /// here because no route can raise them any more — the editors that do are reached from the intent
    /// generators, and <c>FilterEditorTests</c> holds them there.
    /// </summary>
    [Test]
    [Arguments("POST", "/teams", """{"id":"red","max_players":"lots"}""", 400, "RQ1")]
    [Arguments("DELETE", "/teams/nope", null, 404, "RQ4")]
    public async Task An_edit_the_document_will_not_take_answers_the_envelope(
        string verb, string path, string? body, int status, string rule)
    {
        using var client = await SeedMapAsync("editable");

        var request = new HttpRequestMessage(new HttpMethod(verb), $"/api/map/editable{path}");
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await client.SendAsync(request);

        await Assert.That((int)response.StatusCode).IsEqualTo(status)
            .Because($"{verb} {path} answered {await response.Content.ReadAsStringAsync()}");
        await Envelope(response, rule);
    }

    /// <summary>A conflict names what is in the way. <c>RQ5</c>'s whole point is that the caller can act on
    /// the answer rather than guess at it, which is what the finding's subjects are for.</summary>
    [Test]
    public async Task An_id_already_taken_names_what_holds_it()
    {
        using var client = await SeedMapAsync("taken");

        await client.PostAsync("/api/map/taken/teams",
            new StringContent("""{"id":"red"}""", Encoding.UTF8, "application/json"));
        var again = await client.PostAsync("/api/map/taken/teams",
            new StringContent("""{"id":"red"}""", Encoding.UTF8, "application/json"));

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Conflict);

        var finding = (await Envelope(again, "RQ5")).GetProperty("findings").EnumerateArray().Single();
        await Assert.That(finding.GetProperty("subjects").EnumerateArray()
            .Select(subject => subject.GetString()).ToList()).Contains("red");
    }

    /// <summary>Reset the test schema, seed one empty map, and return a client onto it.</summary>
    private static async Task<HttpClient> SeedMapAsync(string slug)
    {
        await ApiTestFactory.ResetSchemaAsync();
        await using (var db = new PgmDb(PgmDataOptions.ForConnectionString(ApiTestFactory.ConnectionString)))
        {
            await new MapRepository(db).InsertAsync(new MapRow
            {
                Slug = slug, Name = "Editable", Version = "1.0.0", Gamemode = "ctw",
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
        }
        return ApiTestFactory.Shared.CreateClient();
    }

    /// <summary>The three keys, in the one order, with a rule id on every finding — and the summary line
    /// carrying the sentences, so a client that renders nothing else still has something to show.</summary>
    private static async Task<JsonElement> Envelope(HttpResponseMessage response, string rule)
    {
        var body = JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());
        await Assert.That(body.TryGetProperty("error", out _)).IsTrue();
        await Assert.That(body.GetProperty("message").GetString()).IsNotNullOrEmpty();

        var findings = body.GetProperty("findings").EnumerateArray().ToList();
        await Assert.That(findings.Count).IsGreaterThan(0);
        await Assert.That(findings.Select(finding => finding.GetProperty("rule").GetString()).ToList())
            .Contains(rule).Because($"answered {body}");
        foreach (var finding in findings)
        {
            await Assert.That(finding.GetProperty("rule").GetString()).IsNotNullOrEmpty();
            await Assert.That(finding.GetProperty("severity").GetString()).IsEqualTo("refusal");
        }
        return body;
    }

    /// <summary>A rule id nothing explains is half a refusal: the id is only worth carrying because
    /// <c>GET /api/rules</c> answers what it means and what to do about it, and a family added at the edge
    /// without a docstring reads as an id the studio made up.</summary>
    [Test]
    public async Task Every_rule_the_edge_cites_is_in_the_catalogue()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var rules = await client.GetFromJsonAsync<JsonElement>("/api/rules");
        var known = rules.EnumerateArray().Where(r => r.TryGetProperty("rule", out _)).DistinctBy(r => r.GetProperty("rule").GetString())
            .ToDictionary(r => r.GetProperty("rule").GetString()!, r => r.GetProperty("means").GetString() ?? "");

        foreach (var id in (string[])["RQ1", "RQ2", "RQ3", "RQ4", "RQ5", "RQ6", "RQ22", "ED1", "ED2",
                                      "IM1", "IM2", "IM3", "IM4", "IM5", "IM6", "SK6", "SK7"])
        {
            await Assert.That(known.ContainsKey(id)).IsTrue().Because($"{id} is cited by an endpoint");
            await Assert.That(known[id]).IsNotNullOrEmpty().Because($"{id} answers no sentence");
        }
    }
}
