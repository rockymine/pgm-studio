using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace PgmStudio.Api.Tests;

/// <summary>
/// <c>GET</c> and <c>PUT /map/{slug}/places</c>: the map's places stored as they were sent, each write a change in
/// the map's history naming the places document, and a document that cannot be drawn or names a piece the map
/// lacks refused before anything is stored. Runs against the <c>pgm_studio_test</c> schema, so it runs serially
/// with the other DB suites.
/// </summary>
[NotInParallel("api-db")]
public sealed class PlacesEndpointsTests
{
    private const string Board = """
        {"meta":{"name":"Weirgate"},
         "teams":[{"id":"red","name":"Red","color":"red","size":8}],
         "spawns":[{"team":"red","point":{"x":5,"y":12,"z":5},
                    "protection":[{"points":[[0,0],[10,0],[10,10],[0,10]]}]}]}
        """;

    private const string Places = """
        {"places":[{"id":"home","name":"Home","outline":{"type":"rectangle","min_x":0,"min_z":0,"max_x":10,"max_z":10},"holds":"spawn-red"},
                   {"id":"track","name":"Hill track","outline":{"type":"polyline","vertices":[[5,10],[5,40],[20,60]],"radius":2}}]}
        """;

    private static async Task<(HttpClient Client, string Slug)> BoardAsync()
    {
        await ApiTestFactory.ResetSchemaAsync();
        var client = ApiTestFactory.Shared.CreateClient();
        var create = await client.PostAsJsonAsync("/api/sketch", new { name = "Weirgate" });
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;
        var stored = await client.PutAsync($"/api/map/{slug}/intent", new StringContent(Board, Encoding.UTF8, "application/json"));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());
        return (client, slug);
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string slug, string json, string query = "") =>
        client.PutAsync($"/api/map/{slug}/places{query}", new StringContent(json, Encoding.UTF8, "application/json"));

    [Test]
    public async Task Places_are_stored_and_read_back_as_a_change_in_the_history()
    {
        var (client, slug) = await BoardAsync();
        var empty = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/places");
        await Assert.That(empty.EnumerateObject().Any()).IsFalse();

        var put = await PutAsync(client, slug, Places, "?note=the%20first%20plan");
        await Assert.That(put.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await put.Content.ReadAsStringAsync());

        var read = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/places");
        await Assert.That(read.GetProperty("places").GetArrayLength()).IsEqualTo(2);
        await Assert.That(read.GetProperty("places")[0].GetProperty("holds").GetString()).IsEqualTo("spawn-red");

        var changes = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/changes");
        var last = changes.GetProperty("changes").EnumerateArray().Last();
        await Assert.That(last.GetProperty("documents").EnumerateArray().Select(word => word.GetString()!))
            .IsEquivalentTo(new[] { "places" });
        await Assert.That(last.GetProperty("note").GetString()).IsEqualTo("the first plan");
    }

    [Test]
    public async Task A_place_that_cannot_be_drawn_or_holds_no_piece_is_refused()
    {
        var (client, slug) = await BoardAsync();
        foreach (var (body, field) in new[]
        {
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polygon","vertices":[[0,0],[4,0]]}}]}""", "places[0].outline.vertices"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"blob","vertices":[[0,0]]}}]}""", "places[0].outline.type"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"point","vertices":[[0,0]]},"reach":2},{"id":"a","name":"B","outline":{"type":"point","vertices":[[1,1]]},"reach":2}]}""", "places[1].id"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"point","vertices":[[0,0]]},"reach":2,"holds":"core-blue"}]}""", "places[0].holds"),
            ("""{"places":[],"verdict":"maybe"}""", "verdict"),
        })
        {
            var put = await PutAsync(client, slug, body);
            var text = await put.Content.ReadAsStringAsync();
            await Assert.That(put.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because(text);
            await Assert.That(text).Contains(field);
        }
        var read = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/places");
        await Assert.That(read.EnumerateObject().Any()).IsFalse().Because("a refused write stores nothing");
    }

    [Test]
    public async Task A_kind_and_a_height_come_back_as_they_were_sent_and_a_place_without_them_states_neither()
    {
        var (client, slug) = await BoardAsync();
        const string stated = """
            {"places":[{"id":"road","name":"Road","outline":{"type":"polyline","vertices":[[-0.5,-0.5,30],[6,12,30],[14,26,31.5]],"radius":2},"kind":"road"},
                       {"id":"forecourt","name":"Forecourt","outline":{"type":"polygon","vertices":[[-60,22],[-30,18],[-10,24]]},"kind":"flat","floor":30},
                       {"id":"wool-a","name":"Wool room A","outline":{"type":"rectangle","min_x":-62,"min_z":112,"max_x":-52,"max_z":121},"kind":"room","floor":50},
                       {"id":"middle","name":"Middle","outline":{"type":"point","vertices":[[0,30,2]]},"reach":2},
                       {"id":"track","name":"Hill track","outline":{"type":"polyline","vertices":[[5,10],[5,40]],"radius":2}}]}
            """;
        var put = await PutAsync(client, slug, stated);
        await Assert.That(put.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await put.Content.ReadAsStringAsync());

        var places = (await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/places")).GetProperty("places");
        await Assert.That(places[0].GetProperty("kind").GetString()).IsEqualTo("road");
        await Assert.That(places[0].GetProperty("outline").GetProperty("vertices")[2][2].GetDouble()).IsEqualTo(31.5);
        await Assert.That(places[1].GetProperty("floor").GetDouble()).IsEqualTo(30);
        await Assert.That(places[2].GetProperty("kind").GetString()).IsEqualTo("room");
        await Assert.That(places[3].GetProperty("outline").GetProperty("vertices")[0].GetArrayLength()).IsEqualTo(3);
        await Assert.That(places[4].TryGetProperty("kind", out _)).IsFalse();
        await Assert.That(places[4].TryGetProperty("floor", out _)).IsFalse();
        await Assert.That(places[4].GetProperty("outline").GetProperty("vertices")[0].GetArrayLength()).IsEqualTo(2);

        var typed = await client.GetFromJsonAsync<PgmStudio.Vocabulary.PlacesDocument>($"/api/map/{slug}/places");
        await Assert.That(typed!.Places![1].Floor).IsEqualTo(30);
        await Assert.That(typed.Places[4].Kind).IsNull();
        await Assert.That(typed.Places[4].Floor).IsNull();
    }

    [Test]
    public async Task A_kind_or_a_height_that_does_not_fit_its_place_is_refused()
    {
        var (client, slug) = await BoardAsync();
        foreach (var (body, field) in new[]
        {
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polyline","vertices":[[0,0],[4,0]],"radius":2},"kind":"village"}]}""", "places[0].kind"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polygon","vertices":[[0,0],[4,0],[4,4]]},"kind":"road"}]}""", "places[0].kind"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"point","vertices":[[0,0]]},"reach":2,"kind":"flat"}]}""", "places[0].kind"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polyline","vertices":[[0,0],[4,0]],"radius":2},"floor":30}]}""", "places[0].floor"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polygon","vertices":[[0,0,30],[4,0,30],[4,4,30]]}}]}""", "places[0].outline.vertices"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polyline","vertices":[[0,0,30],[4,0]],"radius":2}}]}""", "places[0].outline.vertices"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polygon","vertices":[[0,0],null,[4,4]]}}]}""", "places[0].outline.vertices"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polyline","vertices":[[0,0],[4,0]]}}]}""", "places[0].outline.radius"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"ellipse","center_x":0,"center_z":0,"radius":0}}]}""", "places[0].outline.radius"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"ellipse","center_x":0,"center_z":0,"radius":5},"reach":2}]}""", "places[0].reach"),
            ("""{"places":[{"id":"a","name":"A","shape":"point","points":[[0,0]]}]}""", "places[0].outline"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polygon","vertices":[[0,0],[1e999,0],[4,4]]}}]}""", "places[0].outline.vertices"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polygon","vertices":[[0,0],[4,0],[4,4]],"controls":{"0":{"out":[1e999,2]}}}}]}""", "places[0].outline.controls"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"rectangle","min_x":0,"min_z":0,"max_x":1e999,"max_z":4}}]}""", "places[0].outline.max_x"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"ellipse","center_x":1e999,"center_z":0,"radius":4}}]}""", "places[0].outline.center_x"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"ellipse","center_x":0,"center_z":0,"radius":1e999}}]}""", "places[0].outline.radius"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"point","vertices":[[0,0,30,1]]},"reach":2}]}""", "places[0].outline.vertices"),
            ("""{"places":[{"id":"a","name":"A","outline":{"type":"polygon","vertices":[[0,0],[4,0],[4,4]]},"floor":Infinity}]}""", "RQ1"),
        })
        {
            var put = await PutAsync(client, slug, body);
            var text = await put.Content.ReadAsStringAsync();
            await Assert.That(put.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because(text);
            await Assert.That(text).Contains(field).Because(body);
            await Assert.That(text).Contains("RQ1").Because(body);
        }
        var read = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/places");
        await Assert.That(read.EnumerateObject().Any()).IsFalse().Because("a refused write stores nothing");
    }

    [Test]
    public async Task A_place_holds_one_thread_and_a_note_on_its_ground_is_tagged_with_it()
    {
        var (client, slug) = await BoardAsync();
        var put = await PutAsync(client, slug, Places);
        await Assert.That(put.IsSuccessStatusCode).IsTrue().Because(await put.Content.ReadAsStringAsync());

        var pinned = await client.PostAsJsonAsync($"/api/map/{slug}/notes",
            new { body = "Is the hill tall enough?", anchor = new { kind = "place", place = "home" } });
        await Assert.That(pinned.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await pinned.Content.ReadAsStringAsync());

        var second = await client.PostAsJsonAsync($"/api/map/{slug}/notes",
            new { body = "And the east face?", anchor = new { kind = "place", place = "home" } });
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Conflict).Because("a place holds one thread");
        await Assert.That(await second.Content.ReadAsStringAsync()).Contains("RQ5");

        var nowhere = await client.PostAsJsonAsync($"/api/map/{slug}/notes",
            new { body = "Here?", anchor = new { kind = "place", place = "the-abbey" } });
        await Assert.That(nowhere.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);

        var camera = new { x = 5, y = 30, z = 5, yaw = 0, pitch = 60, fov = 70 };
        var onGround = await client.PostAsJsonAsync($"/api/map/{slug}/notes", new
        {
            body = "This block.",
            anchor = new
            {
                kind = "point", viewId = "above", viewName = "Above", camera, width = 640, height = 360,
                marks = new[] { new { x = 320, y = 180 } }, ground = new { x = 4, y = 12, z = 6 },
            },
        });
        var written = await onGround.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(onGround.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(written.ToString());
        await Assert.That(written.GetProperty("anchor").GetProperty("place").GetString()).IsEqualTo("home")
            .Because("the block it names is inside the box the place is drawn as");
    }

    private const string Planned = """
        {"verdict":"approved","places":[
           {"id":"main-road","name":"Main road","outline":{"type":"polyline","vertices":[[2,5,12],[20,5,16],[40,5,16]],"radius":2},"kind":"road"},
           {"id":"vault","name":"Vault","outline":{"type":"rectangle","min_x":50,"min_z":0,"max_x":58,"max_z":8},"kind":"room","floor":4},
           {"id":"steps","name":"Steps","outline":{"type":"rectangle","min_x":44,"min_z":0,"max_x":50,"max_z":8},"kind":"stair","floor":4}]}
        """;

    private const string Ground = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":60,"max_z":20,"height":10}],
           "groups":[]}}]}
        """;

    private static Task<HttpResponseMessage> TakeOverAsync(HttpClient client, string slug, string place, string body = "{}") =>
        client.PostAsync($"/api/map/{slug}/places/{place}/shape", new StringContent(body, Encoding.UTF8, "application/json"));

    [Test]
    public async Task An_approved_place_is_taken_over_as_a_shape_of_the_layout_under_its_own_id()
    {
        var (client, slug) = await BoardAsync();
        var drawn = await client.PutAsync($"/api/map/{slug}/sketch", new StringContent(Ground, Encoding.UTF8, "application/json"));
        await Assert.That(drawn.IsSuccessStatusCode).IsTrue().Because(await drawn.Content.ReadAsStringAsync());
        await PutAsync(client, slug, Planned);

        var taken = await TakeOverAsync(client, slug, "main-road", """{"floor": 8}""");
        await Assert.That(taken.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await taken.Content.ReadAsStringAsync());
        await Assert.That((await taken.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()).IsEqualTo("main-road");

        var shape = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/sketch/shapes/main-road");
        await Assert.That(shape.GetProperty("type").GetString()).IsEqualTo("polyline");
        await Assert.That(shape.GetProperty("height_mode").GetString()).IsEqualTo("level");
        await Assert.That(shape.GetProperty("anchor_heights").EnumerateArray().Select(height => height.GetDouble()))
            .IsEquivalentTo(new double[] { 5, 9, 9 });

        var again = await TakeOverAsync(client, slug, "main-road", """{"floor": 8}""");
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await again.Content.ReadAsStringAsync()).Contains("RQ5");
    }

    [Test]
    public async Task A_place_that_is_not_approved_a_stair_and_an_id_no_place_has_are_turned_away()
    {
        var (client, slug) = await BoardAsync();
        await client.PutAsync($"/api/map/{slug}/sketch", new StringContent(Ground, Encoding.UTF8, "application/json"));

        await PutAsync(client, slug, Planned.Replace("\"approved\"", "\"changes\""));
        var early = await TakeOverAsync(client, slug, "main-road");
        await Assert.That(early.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await early.Content.ReadAsStringAsync()).Contains("approved");

        await PutAsync(client, slug, Planned);
        var stair = await TakeOverAsync(client, slug, "steps");
        await Assert.That(stair.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await stair.Content.ReadAsStringAsync()).Contains("entry");

        var enclosure = await TakeOverAsync(client, slug, "vault");
        await Assert.That(enclosure.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await enclosure.Content.ReadAsStringAsync());
        var vault = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/sketch/shapes/vault");
        await Assert.That(vault.GetProperty("operation").GetString()).IsEqualTo("enclose");
        await Assert.That(vault.GetProperty("type").GetString()).IsEqualTo("polygon");

        await Assert.That((await TakeOverAsync(client, slug, "nowhere")).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }
}
