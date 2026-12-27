using PgmStudio.Build.Reading;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using PgmStudio.Api.Endpoints;

namespace PgmStudio.Api.Tests;

/// <summary>
/// Every worked example in <c>docs/examples/</c>: one sent to a route is accepted and is what that route takes, one
/// that is a document of a shape is that shape, and one of a mask or an outline changes what is built.
/// </summary>
[NotInParallel("api-db")]
public sealed class WorkedExampleTests
{
    /// <summary>Every example, sent. A 2xx is the assertion: these are documents a reader is being told
    /// will work, so anything else is the document lying, whichever side moved.</summary>
    [Test]
    [MethodDataSource(nameof(Routed))]
    public async Task An_example_is_accepted(WorkedExamples.Example example)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var route = example.Route!;
        if (route.Contains("{slug}"))
        {
            var slug = await OriginateMapAsync(client);
            if (route.EndsWith("/layers/{layerId}/shapes", StringComparison.Ordinal))
                await client.PutAsync($"/api/map/{slug}/sketch/layers/island", new StringContent("{}", Encoding.UTF8, "application/json"));
            if (route.Contains("{shapeId}")) route = route.Replace("{shapeId}", await ShapeAsync(client, slug));
            route = route.Replace("{slug}", slug).Replace("{layerId}", "island").Replace("{part}", "wool");
            if (route.Contains("/notes/{id}")) route = route.Replace("{id}", await NoteAsync(client, slug));
            if (route.EndsWith("/places/{id}/shape", StringComparison.Ordinal)) route = route.Replace("{id}", await PlaceAsync(client, slug));
            if (route.Contains("/changes/{number}")) route = route.Replace("{number}", await ChangeAsync(client, slug));
            if (route.Contains("/intent/pieces/{id}"))
                route = route.Replace("{id}", await PieceAsync(client, slug, room: route.EndsWith("/house", StringComparison.Ordinal)
                    || route.EndsWith("/doors", StringComparison.Ordinal),
                    wall: route.EndsWith("/line", StringComparison.Ordinal),
                    point: example.Json.Contains("\"key\": \"shape\"", StringComparison.Ordinal)));
        }
        if (route == "/api/notes/handoff") await NoteAsync(client, await OriginateMapAsync(client));

        using var request = new HttpRequestMessage(new HttpMethod(example.Verb!), route)
        {
            Content = new StringContent(example.Json, Encoding.UTF8, "application/json"),
        };
        var resp = await client.SendAsync(request);

        await Assert.That(resp.IsSuccessStatusCode)
            .IsTrue()
            .Because($"{example} states this body for {example.Route}, and it answered "
                     + $"{(int)resp.StatusCode}: {await resp.Content.ReadAsStringAsync()}");
    }

    /// <summary>A shape of a layout, for the routes that address one.</summary>
    private static async Task<string> ShapeAsync(HttpClient client, string slug)
    {
        var stored = await client.PutAsync($"/api/map/{slug}/sketch", new StringContent(
            "{\"layers\":[{\"id\":\"ground\",\"base_y\":0,\"layout\":{\"shapes\":[{\"id\":\"block\",\"type\":\"polygon\","
            + "\"operation\":\"add\",\"vertices\":[[-20,-20],[20,-20],[20,20],[-20,20]],\"height\":6}]}}]}",
            Encoding.UTF8, "application/json"));
        if (!stored.IsSuccessStatusCode) throw new InvalidOperationException($"no shape stored: {await stored.Content.ReadAsStringAsync()}");
        return "block";
    }

    /// <summary>A map row for the routes that name one. The examples are about the body, not about what is
    /// stored, so the cheapest real slug will do.</summary>
    private static async Task<string> OriginateMapAsync(HttpClient client)
    {
        var created = await client.PostAsync(
            "/api/sketch", new StringContent("{\"name\":\"documented-body\"}", Encoding.UTF8, "application/json"));
        return (await created.Content.ReadFromJsonAsync<Originated>())!.Slug;
    }

    /// <summary>A piece on that map, for the routes that address one: a spawn on a twenty-block region round
    /// (-10, -10) for a route about a room's house, a wall for one about a wall's line, a control point for a
    /// control point's setting, a destroyable for the rest.</summary>
    private static async Task<string> PieceAsync(HttpClient client, string slug, bool room, bool wall, bool point)
    {
        if (point)
        {
            var held = await client.PostAsync($"/api/map/{slug}/intent/pieces", new StringContent(
                "{\"kind\":\"controlPoint\",\"minX\":20,\"minZ\":-30,\"maxX\":21,\"maxZ\":-29}", Encoding.UTF8, "application/json"));
            return (await held.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetString()!;
        }
        if (wall)
        {
            var raised = await client.PostAsync($"/api/map/{slug}/intent/pieces", new StringContent(
                "{\"kind\":\"wall\",\"points\":[[-10,4],[-10,16]]}", Encoding.UTF8, "application/json"));
            return (await raised.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetString()!;
        }
        if (room)
        {
            var stated = await client.PutAsync($"/api/map/{slug}/intent", new StringContent(
                "{\"teams\":[{\"id\":\"red\",\"name\":\"Red\",\"color\":\"red\"}],\"spawns\":[{\"team\":\"red\","
                + "\"point\":{\"x\":-10,\"y\":12,\"z\":-10},\"protection\":[{\"points\":[[-20,-20],[0,-20],[0,0],[-20,0]]}],"
                + "\"id\":\"spawn-red\"}]}", Encoding.UTF8, "application/json"));
            if (!stated.IsSuccessStatusCode) throw new InvalidOperationException($"no room stated: {await stated.Content.ReadAsStringAsync()}");
            return "spawn-red";
        }
        var placed = await client.PostAsync($"/api/map/{slug}/intent/pieces", new StringContent(
            "{\"kind\":\"destroyable\",\"minX\":-12,\"minZ\":4,\"maxX\":-11,\"maxZ\":5}", Encoding.UTF8, "application/json"));
        return (await placed.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetString()!;
    }

    /// <summary>An approved road place on that map, for the route that takes a place over.</summary>
    private static async Task<string> PlaceAsync(HttpClient client, string slug)
    {
        var stored = await client.PutAsync($"/api/map/{slug}/places", new StringContent(
            "{\"verdict\":\"approved\",\"places\":[{\"id\":\"main-road\",\"name\":\"Main road\",\"kind\":\"road\","
            + "\"outline\":{\"type\":\"polyline\",\"vertices\":[[-0.5,-0.5,30],[6,12,30],[14,26,31]],\"radius\":2}}]}", Encoding.UTF8, "application/json"));
        if (!stored.IsSuccessStatusCode) throw new InvalidOperationException($"no place stored: {await stored.Content.ReadAsStringAsync()}");
        return "main-road";
    }

    /// <summary>A note on that map, for the routes that answer in a note's thread.</summary>
    private static async Task<string> NoteAsync(HttpClient client, string slug)
    {
        var written = await client.PostAsync($"/api/map/{slug}/notes",
            new StringContent("{\"body\":\"documented-body\",\"anchor\":{\"kind\":\"map\"}}", Encoding.UTF8, "application/json"));
        return (await written.Content.ReadFromJsonAsync<Written>())!.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private sealed record Written(long Id);

    /// <summary>The map's latest change, for the routes that name one.</summary>
    private static async Task<string> ChangeAsync(HttpClient client, string slug)
    {
        var listed = await client.GetFromJsonAsync<ChangeList>($"/api/map/{slug}/changes");
        return listed!.Changes[^1].Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private sealed record ChangeList(IReadOnlyList<Change> Changes);

    private sealed record Change(long Number);

    /// <summary>Every example sent to a route.</summary>
    public static IEnumerable<WorkedExamples.Example> Routed() =>
        WorkedExamples.All.Where(example => example.Route is not null);

    [Test]
    public async Task Every_name_is_there_once_over_all_groups()
    {
        await Assert.That(WorkedExamples.All.Count).IsGreaterThanOrEqualTo(60);
        await Assert.That(WorkedExamples.All.GroupBy(example => example.Name).Where(named => named.Count() > 1)
            .Select(named => named.Key)).IsEmpty();
    }

    [Test]
    public async Task A_file_states_a_route_or_a_shape_and_a_json_body()
    {
        await Assert.That(WorkedExamples.Of("mask/a.json", """{"summary": "s", "shape": "X", "body": {}}""").Group)
            .IsEqualTo("mask");
        foreach (var untrue in new[]
                 {
                     """{"summary": "s", "body": {}}""",
                     """{"summary": "s", "shape": "X", "route": "PUT /api/x", "body": {}}""",
                     """{"summary": "s", "shape": "X", "body": "text"}""",
                     """{"shape": "X", "body": {}}""",
                     """{"summary": "s", "shape": "X", "body": {}, "group": "mask"}""",
                 })
            await Assert.That(() => WorkedExamples.Of("mask/a.json", untrue)).Throws<FormatException>();
    }

    /// <summary>An example that names a shape is that shape: every value validates against it and every key is one
    /// it declares. A shape ending in <c>[]</c> is a list of them.</summary>
    [Test]
    public async Task An_example_is_the_shape_it_names()
    {
        var document = await DocumentAsync();
        var untrue = new List<string>();
        foreach (var example in WorkedExamples.All.Where(example => example.Shape is not null))
        {
            var list = example.Shape!.EndsWith("[]", StringComparison.Ordinal);
            if (!document.Components.Schemas.TryGetValue(example.Shape.TrimEnd('[', ']'), out var schema))
            {
                untrue.Add($"{example} names a shape the schema does not publish");
                continue;
            }
            var bodies = list
                ? System.Text.Json.JsonDocument.Parse(example.Json).RootElement.EnumerateArray().Select(each => each.GetRawText())
                : [example.Json];
            untrue.AddRange(bodies.SelectMany(body => SchemaTruth.Untrue(body, schema)).Select(said => $"{example} {said}"));
        }
        await Assert.That(untrue.Count).IsEqualTo(0).Because(string.Join(Environment.NewLine, untrue));
    }

    /// <summary>And a body sent to a route is what that route's schema says it takes — accepted is not enough,
    /// because a route that complains about a field it does not read still answers 2xx.</summary>
    [Test]
    public async Task An_example_is_what_its_route_takes()
    {
        var document = await DocumentAsync();
        var untrue = new List<string>();
        foreach (var example in Routed())
        {
            var operation = document.Paths.TryGetValue(example.Path!, out var route)
                            && route.TryGetValue(example.Verb!.ToLowerInvariant(), out var found) ? found : null;
            if (operation?.RequestBody?.Content.FirstOrDefault(entry => entry.Key.Contains("json")).Value?.Schema
                is not { } schema)
            {
                untrue.Add($"{example} is sent to a route that publishes no JSON body");
                continue;
            }
            untrue.AddRange(SchemaTruth.Untrue(example.Json, schema).Select(said => $"{example} {said}"));
        }
        await Assert.That(untrue.Count).IsEqualTo(0).Because(string.Join(Environment.NewLine, untrue));
    }

    [Test]
    public async Task The_api_description_names_no_tool_document()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var description = await client.GetStringAsync("/api/openapi/v1.json");
        await Assert.That(description).DoesNotContain("docs/tools");
    }

    private static async Task<NSwag.OpenApiDocument> DocumentAsync()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        return await NSwag.OpenApiDocument.FromJsonAsync(await client.GetStringAsync("/api/openapi/v1.json"));
    }

    private sealed record Originated(string Slug);
}
