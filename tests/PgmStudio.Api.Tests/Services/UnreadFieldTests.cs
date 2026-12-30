using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace PgmStudio.Api.Tests;

/// <summary>
/// A field a document does not have is refused at its place on every write of the two documents an author or an
/// agent posts, the sketch layout and the intent, and a document read whole goes through.
/// </summary>
[NotInParallel("api-db")]
public sealed class UnreadFieldTests
{
    /// <summary>A board of one rectangle, in the shape the sketch bridge writes: renamed fields
    /// (<c>min_x</c>), a raw-JSON dressing and a theme registry whose entries are the author's own words.
    /// None of those is a name the layout record carries, and none of them is unread.</summary>
    private const string Layout = """
        {"setup":{"bbox":{"min_x":-60,"max_x":60,"min_z":-40,"max_z":40}},
         "themes":{"meadow":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1}},
           {"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":1},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]}},
         "mapTheme":"meadow",
         "dressing":{"pieces":[{"kind":"tree","x":3,"z":4}]},
         "layers":[{"id":"L1","name":"base","base_y":0,"layout":{
           "shapes":[{"id":"s1","type":"rectangle","operation":"add",
                      "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}],
           "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}]}
        """;

    private const string Intent = """
        {"maxPlayers":12,"spawns":[],"islandTeams":{"i":"red"},
         "meta":{"name":"read whole","authors":["rockymine"]}}
        """;


    [Test]
    public async Task A_document_read_whole_goes_through()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await OriginateAsync(client);

        await Taken(await client.PutAsync($"/api/map/{slug}/sketch", Json(Layout)), "PUT sketch");
        await Taken(await client.PutAsync($"/api/map/{slug}/intent", Json(Intent)), "PUT intent");
    }

    /// <summary>The board that was actually lost: a rectangle stating the corner-and-extent keys the studio
    /// does not have, which rasterizes to nothing.</summary>
    [Test]
    public async Task A_rectangle_keyed_by_extent_is_refused_field_by_field()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await OriginateAsync(client);

        var layout = Layout.Replace(
            """ "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,""", """ "x":-20,"z":-20,"w":40,"h":40,""");

        var fields = await Refused(await client.PutAsync($"/api/map/{slug}/sketch", Json(layout)), "PUT sketch");
        await Assert.That(fields).IsEquivalentTo([
            "layers[0].layout.shapes[0].x", "layers[0].layout.shapes[0].z",
            "layers[0].layout.shapes[0].w", "layers[0].layout.shapes[0].h",
        ]);
    }

    /// <summary>And a part of the document written one level too deep, which is the same loss with no
    /// misspelling in it — the name is right and the place is not.</summary>
    [Test]
    public async Task A_part_written_one_level_too_deep_is_refused_by_its_path()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await OriginateAsync(client);

        var layout = Layout.Replace("\"groups\":[", "\"modifiers\":[],\"groups\":[");

        await Assert.That(await Refused(await client.PutAsync($"/api/map/{slug}/sketch", Json(layout)), "PUT sketch"))
            .IsEquivalentTo(["layers[0].layout.modifiers"]);
    }

    [Test]
    public async Task A_relief_at_the_root_of_a_layout_is_refused()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await OriginateAsync(client);

        var layout = Layout.Replace("\"layers\":[", "\"relief\":{\"i\":{\"base\":6}},\"layers\":[");

        await Assert.That(await Refused(await client.PutAsync($"/api/map/{slug}/sketch", Json(layout)), "PUT sketch"))
            .IsEquivalentTo(["relief"]);
    }

    [Test]
    public async Task A_misspelled_intent_slice_is_refused()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await OriginateAsync(client);

        await Assert.That(await Refused(
                await client.PutAsync($"/api/map/{slug}/intent", Json(Intent.Replace("\"spawns\"", "\"spawnz\""))),
                "PUT intent"))
            .IsEquivalentTo(["spawnz"]);
    }

    /// <summary>The paths a refused write names.</summary>
    private static async Task<IReadOnlyList<string>> Refused(HttpResponseMessage response, string route)
    {
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest)
            .Because($"{route} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return [.. body.GetProperty("findings").EnumerateArray().Select(finding => finding.GetProperty("field").GetString()!)];
    }

    private static async Task Taken(HttpResponseMessage response, string route) =>
        await Assert.That(response.IsSuccessStatusCode).IsTrue()
            .Because($"{route} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

    private static async Task<string> OriginateAsync(HttpClient client) =>
        (await (await client.PostAsJsonAsync("/api/sketch", new { name = "unread fields" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
}
