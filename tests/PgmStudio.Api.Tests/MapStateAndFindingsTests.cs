using PgmStudio.Vocabulary;
using System.Net.Http.Json;
using System.Text;
using PgmStudio.Contracts;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The two reads that make a driver's loop <em>act, then ask</em>: what is wrong with this map right now,
/// and what may be done to it next.
///
/// <para>Both are asserted on what they <b>say</b> rather than on which gate said it — the point of the
/// findings read is that it calls the gates rather than restating them, so a test naming a rule the gate
/// happens to raise today would pin the summary to the gate's wording instead of to its own promise.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class MapStateAndFindingsTests
{
    /// <summary>The play pieces are asked of the intent the map builds, and each rule it breaks is said once.</summary>
    [Test]
    public async Task The_pieces_a_map_holds_are_asked_of_its_intent()
    {
        using var client = await FreshAsync();
        var slug = await SketchAsync(client, "Weirgate");
        await StateSpawnAsync(client, slug);

        var found = await client.GetFromJsonAsync<MapFindingsDto>($"/api/map/{slug}/findings");

        await Assert.That(found!.Findings.Count(finding => finding.Message.Contains("no wool, monument, core, control point, flag, score box or points for a kill")))
            .IsEqualTo(1).Because("the intent holds a spawn and no objective");
    }

    /// <summary>The record's words keep on a read of findings what filtering the whole list by hand keeps.</summary>
    [Test]
    public async Task A_read_of_findings_takes_the_words_of_the_record()
    {
        using var client = await FreshAsync();
        var slug = await SketchAsync(client, "Weirgate");
        await StateSpawnAsync(client, slug);
        async Task<List<Finding>> Asked(string words) =>
            (await client.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/map/{slug}/preflight{words}")).GetProperty("findings")
            .EnumerateArray().Select(finding => System.Text.Json.JsonSerializer.Deserialize<Finding>(finding, System.Text.Json.JsonSerializerOptions.Web)!).ToList();

        var every = await Asked("");
        await Assert.That(every.Where(finding => finding.Step is not null)).IsNotEmpty();
        await Assert.That(every.Where(finding => finding.Step is not null && finding.Stage is null)).IsEmpty();
        foreach (var stage in BuildStages.All)
            await Assert.That((await Asked($"?stage={Uri.EscapeDataString(stage)}")).Select(finding => finding.Line))
                .IsEquivalentTo(every.Where(finding => finding.Stage == stage).Select(finding => finding.Line));
        await Assert.That((await Asked("?from=0")).Select(finding => finding.Line))
            .IsEquivalentTo(every.Where(finding => finding.Step > 0).Select(finding => finding.Line));
        var boxed = await Asked("?box=-500,0,-500,500,256,500");
        await Assert.That(boxed.Select(finding => finding.Line)).IsEquivalentTo(every.Where(finding => finding.Blocks is not null).Select(finding => finding.Line));
        await Assert.That(await Asked("?box=300,0,300,301,1,301")).IsEmpty();

        foreach (var word in new[] { "stage=ground", "from=1", "to=1", "masks=%5B%5D" })
        {
            var drawn = await client.GetAsync($"/api/map/{slug}/findings?{word}");
            await Assert.That((int)drawn.StatusCode).IsEqualTo(400);
            await Assert.That((await drawn.Content.ReadFromJsonAsync<RefusalDto>())!.Findings.Single().Field).IsEqualTo(word.Split('=')[0]);
        }

        var refused = await client.GetAsync($"/api/map/{slug}/preflight?stage=nowhere");
        await Assert.That((int)refused.StatusCode).IsEqualTo(400);
        await Assert.That((await refused.Content.ReadFromJsonAsync<RefusalDto>())!.Findings.Single().Field).IsEqualTo("stage");
    }

    /// <summary>Each read of findings takes the same words, answers a part of its list and still speaks of the whole map.</summary>
    [Test]
    [Arguments("findings")]
    [Arguments("preflight")]
    [Arguments("criteria")]
    public async Task A_read_of_findings_lists_the_part_asked_for(string read)
    {
        using var client = await FreshAsync();
        var slug = await SketchAsync(client, "Weirgate");
        await StateSpawnAsync(client, slug);
        async Task<List<Finding>> Asked(string words) =>
            (await client.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/map/{slug}/{read}{words}")).GetProperty("findings")
            .EnumerateArray().Select(finding => System.Text.Json.JsonSerializer.Deserialize<Finding>(finding, System.Text.Json.JsonSerializerOptions.Web)!).ToList();

        var every = await Asked("");
        await Assert.That(every).IsNotEmpty();
        await Assert.That(every.Select(finding => finding.Line)).IsEquivalentTo(
            Findings.InOrder(every).Select(finding => finding.Line), TUnit.Assertions.Enums.CollectionOrdering.Matching);
        foreach (var verdict in Verdicts.All)
            await Assert.That((await Asked($"?verdict={verdict}")).Select(finding => finding.Line)).IsEquivalentTo(
                every.Where(finding => finding.Verdict == verdict).Select(finding => finding.Line));
        await Assert.That(await Asked("?piece=nothing-is-called-this")).IsEmpty();
        var ofSpawn = (await Asked("?piece=spawn-red")).Select(finding => finding.Line).ToList();
        await Assert.That(ofSpawn).IsEquivalentTo(every.Where(finding => finding.SubjectIds.Any(subject => subject is "spawn-red" or "house:spawn:spawn-red#0")).Select(finding => finding.Line));
        if (read != "findings") await Assert.That(ofSpawn).IsNotEmpty();
        await Assert.That(ofSpawn.Except((await Asked("?at=-15,-15")).Select(finding => finding.Line))).IsEmpty().Because("the spawn room stands there");
        await Assert.That((await Asked("?at=300,300")).Select(finding => finding.Line).Intersect(ofSpawn)).IsEmpty();

        foreach (var (words, field) in new[] { ("?verdict=bad", "verdict"), ("?at=1", "at") })
        {
            var refused = await client.GetAsync($"/api/map/{slug}/{read}{words}");
            await Assert.That((int)refused.StatusCode).IsEqualTo(400);
            await Assert.That((await refused.Content.ReadFromJsonAsync<RefusalDto>())!.Findings.Single().Field).IsEqualTo(field);
        }
    }

    /// <summary>
    /// The gates a read cannot reach are <b>named</b>, and each says where it is asked instead.
    ///
    /// <para>This is the whole contract of not paying for a build. A list that answered what it could and
    /// said nothing about the rest would read as "nothing is wrong" to a caller who has no way to know the
    /// export gates exist — which is exactly the failure the read is for.</para>
    /// </summary>
    [Test]
    public async Task The_gates_a_read_cannot_reach_are_named_with_where_to_ask_them()
    {
        using var client = await FreshAsync();
        var slug = await SketchAsync(client, "Weirgate");

        var found = await client.GetFromJsonAsync<MapFindingsDto>($"/api/map/{slug}/findings");

        await Assert.That(found!.Unasked).IsNotEmpty();
        foreach (var gate in found.Unasked)
        {
            await Assert.That((gate.Rule, gate.Verdict)).IsEqualTo((ExportRules.NotAsked, Verdicts.Report));
            await Assert.That(gate.SubjectIds).IsNotEmpty();
            await Assert.That(gate.Message).Contains("GET /api/map/");
        }
        await Assert.That(found.Unasked.SelectMany(gate => gate.SubjectIds)).Contains("the map file").And.Contains("the built map").And.Contains("the build");
    }

    /// <summary>A map's own read says where it has got to, what it holds and what may be done from there —
    /// and every move it offers is a route the API serves, since a move naming a path that does not answer
    /// is worse than no move at all.</summary>
    [Test]
    public async Task Every_move_a_map_offers_is_a_route_the_api_serves()
    {
        using var client = await FreshAsync();
        var slug = await SketchAsync(client, "Weirgate");

        var state = await client.GetFromJsonAsync<MapState>($"/api/map/{slug}/state");

        await Assert.That(state!.Progress).IsEqualTo("sketch");
        await Assert.That(state.Moves).IsNotEmpty();

        var served = await ServedAsync(client);
        foreach (var move in state.Moves)
        {
            var path = move.Route.Split(' ')[1].ToLowerInvariant().TrimEnd('/');
            await Assert.That(served.Contains(path)).IsTrue().Because($"{move.Route} is not a route the API serves");
        }
    }

    /// <summary>A move is offered because the documents it reads are stored, not because the stage is right —
    /// so a fresh sketch, holding a drawing and an intent, is offered the write that replaces it, the finish and
    /// the export, and the drawing comes first.</summary>
    [Test]
    public async Task A_move_is_offered_on_what_is_stored_rather_than_on_the_stage()
    {
        using var client = await FreshAsync();
        var slug = await SketchAsync(client, "Weirgate");

        var state = await client.GetFromJsonAsync<MapState>($"/api/map/{slug}/state");
        var routes = state!.Moves.Select(move => move.Route).ToList();

        await Assert.That(routes).Contains("PUT /api/map/{slug}/sketch");
        await Assert.That(routes).Contains("GET /api/map/{slug}/export");
        await Assert.That(state.Moves.Single(move => move.Route.EndsWith("/export")).Next).IsFalse();
    }

    private static async Task StateSpawnAsync(HttpClient client, string slug)
    {
        var stated = await client.PutAsync($"/api/map/{slug}/intent", new StringContent(
            "{\"teams\":[{\"id\":\"red\",\"name\":\"Red\",\"color\":\"red\"}],\"spawns\":[{\"team\":\"red\","
            + "\"point\":{\"x\":-10,\"y\":12,\"z\":-10},\"protection\":[{\"points\":[[-20,-20],[0,-20],[0,0],[-20,0]]}],"
            + "\"id\":\"spawn-red\"}]}", Encoding.UTF8, "application/json"));
        await Assert.That(stated.IsSuccessStatusCode).IsTrue();
    }

    private static async Task<HashSet<string>> ServedAsync(HttpClient client)
    {
        using var document = System.Text.Json.JsonDocument.Parse(
            await client.GetStringAsync("/api/openapi/v1.json"));
        return
        [
            .. document.RootElement.GetProperty("paths").EnumerateObject()
                .Select(path => path.Name.ToLowerInvariant().TrimEnd('/'))
        ];
    }

    private static async Task<string> SketchAsync(HttpClient client, string name)
    {
        var made = await client.PostAsync("/api/sketch",
            new StringContent($$"""{"name":"{{name}}"}""", Encoding.UTF8, "application/json"));
        return (await made.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>())
            .GetProperty("slug").GetString()!;
    }

    private static async Task<HttpClient> FreshAsync()
    {
        await ApiTestFactory.ResetSchemaAsync();
        return ApiTestFactory.Shared.CreateClient();
    }
}
