using System.Text.Json.Nodes;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The dressing's own half of the map surface: a placement is a resource with an id, so a caller adds, edits
/// or removes one without holding the board it stands on — the shape the objectives already answer in.
///
/// <para>The routes exist for what they publish as much as for what they do. A body typed as
/// <c>PlacedPiece</c> puts the six kinds, their knobs and their recipes in <c>/api/openapi/v1.json</c>, which
/// is where an agent is told to look before it asks for something the studio cannot do.</para>
///
/// <para>Runs against the <c>pgm_studio_test</c> schema, so it runs serially with the other DB suites.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class SketchPieceEndpointsTests
{
    private static Task<HttpClient> BoardAsync() => SketchBoard.FreshAsync();

    private static string Pieces => "/api/map/dressed/sketch/pieces";

    private static async Task<string> AddAsync(HttpClient client, object piece)
    {
        var resp = await client.PostAsJsonAsync(Pieces, piece);
        await Assert.That(resp.IsSuccessStatusCode).IsTrue().Because(await resp.Content.ReadAsStringAsync());
        return (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
    }

    private static async Task<JsonElement> ListAsync(HttpClient client) =>
        await client.GetFromJsonAsync<JsonElement>(Pieces);

    /// <summary>A placement is added, listed and addressed without the caller ever sending the layout it
    /// lives in — which is the whole of what the route is for.</summary>
    [Test]
    public async Task A_piece_is_placed_and_read_back_without_the_board()
    {
        using var client = await BoardAsync();

        await Assert.That((await ListAsync(client)).GetProperty("pieces").GetArrayLength()).IsEqualTo(0);

        var id = await AddAsync(client, new { kind = "tree", x = 10, z = -14, seed = 7 });
        await Assert.That(id).IsEqualTo("tree-1");

        var pieces = (await ListAsync(client)).GetProperty("pieces");
        await Assert.That(pieces.GetArrayLength()).IsEqualTo(1);
        await Assert.That(pieces[0].GetProperty("kind").GetString()).IsEqualTo("tree");
        await Assert.That(pieces[0].GetProperty("x").GetInt32()).IsEqualTo(10);
    }

    /// <summary>Every write is against the stored document, so placements accumulate rather than replacing
    /// each other — the fault a partial write is most likely to have.</summary>
    [Test]
    public async Task Placements_accumulate_across_writes()
    {
        using var client = await BoardAsync();

        await AddAsync(client, new { kind = "tree", x = 1, z = 1, seed = 1 });
        await AddAsync(client, new { kind = "boulder", x = 2, z = 2, seed = 2 });
        await AddAsync(client, new { kind = "tree", x = 3, z = 3, seed = 3 });

        var ids = (await ListAsync(client)).GetProperty("pieces").EnumerateArray()
            .Select(piece => piece.GetProperty("id").GetString()!).ToList();
        await Assert.That(ids).IsEquivalentTo(new[] { "tree-1", "boulder-1", "tree-2" });
    }

    [Test]
    public async Task A_channel_states_how_wide_it_is_and_a_pool_need_not_state_its_shallows()
    {
        using var client = await BoardAsync();
        double[][] line = [[0, 0], [9, 0]], ring = [[0, 0], [9, 0], [9, 9]];

        var narrow = await client.PostAsJsonAsync(Pieces, new { kind = "fluid", outline = new { type = "polyline", vertices = line } });
        await Assert.That(narrow.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await narrow.Content.ReadAsStringAsync()).Contains("outline.radius");

        await AddAsync(client, new { kind = "fluid", outline = new { type = "polyline", vertices = line, radius = 3, ends = "round" } });
        await AddAsync(client, new { kind = "fluid", shape = "pool", outline = new { type = "polygon", vertices = ring } });
    }

    /// <summary>An edit keeps the placement's position in the pass's order, and a removal takes only the one
    /// addressed.</summary>
    [Test]
    public async Task A_piece_is_edited_in_place_and_removed_by_id()
    {
        using var client = await BoardAsync();
        await AddAsync(client, new { kind = "tree", x = 1, z = 1, seed = 1 });
        await AddAsync(client, new { kind = "boulder", x = 2, z = 2, seed = 2 });
        await AddAsync(client, new { kind = "chest", x = 3, z = 3 });

        var patched = await client.PatchAsJsonAsync($"{Pieces}/boulder-1",
            new { kind = "boulder", x = 40, z = 40, seed = 9 });
        await Assert.That(patched.IsSuccessStatusCode).IsTrue().Because(await patched.Content.ReadAsStringAsync());

        var after = (await ListAsync(client)).GetProperty("pieces");
        await Assert.That(after[1].GetProperty("id").GetString()).IsEqualTo("boulder-1");
        await Assert.That(after[1].GetProperty("x").GetInt32()).IsEqualTo(40);

        var deleted = await client.DeleteAsync($"{Pieces}/tree-1");
        await Assert.That(deleted.IsSuccessStatusCode).IsTrue();

        var left = (await ListAsync(client)).GetProperty("pieces").EnumerateArray()
            .Select(piece => piece.GetProperty("id").GetString()!).ToList();
        await Assert.That(left).IsEquivalentTo(new[] { "boulder-1", "chest-1" });
    }

    /// <summary>An id no placement holds is a 404 rather than a silent no-op, so a client editing against a
    /// stale document is told rather than left believing the edit landed.</summary>
    [Test]
    public async Task An_id_that_names_no_placement_is_not_found()
    {
        using var client = await BoardAsync();
        await AddAsync(client, new { kind = "tree", x = 1, z = 1, seed = 1 });

        var patched = await client.PatchAsJsonAsync($"{Pieces}/tree-9", new { kind = "tree", x = 2, z = 2 });
        await Assert.That(patched.StatusCode).IsEqualTo(HttpStatusCode.NotFound);

        var deleted = await client.DeleteAsync($"{Pieces}/tree-9");
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    /// <summary>A placement naming a recipe the map's registry holds wears that recipe, with no default shell
    /// minted beside it.</summary>
    [Test]
    public async Task A_placement_naming_a_recipe_the_map_holds_wears_it()
    {
        using var client = await BoardAsync();
        var layout = JsonNode.Parse(await client.GetStringAsync("/api/map/dressed/sketch"))!.AsObject();
        layout["dressing"] = JsonNode.Parse("""{"recipes":{"hipped":{"kind":"house","shell":{"roof":{"form":"hip"}}}},"pieces":[]}""");
        var stored = await client.PutAsJsonAsync("/api/map/dressed/sketch", layout);
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        await AddAsync(client, new { kind = "house", seed = 1, recipe = "hipped", wings = new[] { new { corners = new[] { new[] { -12, -12 }, new[] { -6, -6 } } } } });
        await AddAsync(client, new { kind = "house", seed = 2, recipe = "hipped", wings = new[] { new { corners = new[] { new[] { 4, 4 }, new[] { 10, 10 } } } } });

        var listed = await ListAsync(client);
        var styles = listed.GetProperty("pieces").EnumerateArray()
            .Select(piece => piece.GetProperty("recipe").GetString()!).ToList();
        await Assert.That(styles).IsEquivalentTo(new[] { "hipped", "hipped" });
        var keys = listed.GetProperty("recipes").EnumerateObject().Select(entry => entry.Name).ToList();
        await Assert.That(keys).IsEquivalentTo(new[] { "hipped" });
    }

    [Test]
    public async Task Every_kind_of_piece_is_listed_and_taken_back_as_listed()
    {
        using var client = await BoardAsync();
        var layout = JsonNode.Parse(await client.GetStringAsync("/api/map/dressed/sketch"))!.AsObject();
        layout["dressing"] = JsonNode.Parse("""
            {"recipes":{"stack":{"kind":"blocks","parts":[{"name":"body","blocks":[[0,0,0,35,14]]}]},
                        "oak":{"kind":"tree"},"rock":{"kind":"boulder"},"hipped":{"kind":"house","shell":{"roof":{"form":"hip"}}}},
             "pieces":[
               {"kind":"tree","id":"grown","x":-15,"z":-15,"recipe":"oak"},
               {"kind":"tree","id":"copied","x":-9,"z":-15,"recipe":"stack","mirrors":false},
               {"kind":"boulder","id":"rolled","x":-3,"z":-15,"recipe":"rock"},
               {"kind":"boulder","id":"stacked","x":3,"z":-15,"recipe":"stack"},
               {"kind":"house","id":"drawn","recipe":"hipped","wings":[{"corners":[[-14,-8],[-8,-2]]}]},
               {"kind":"house","id":"placed","x":9,"z":-8,"recipe":"stack"},
               {"kind":"object","id":"cart","x":14,"z":-15,"recipe":"stack","height":{"over":2}},
               {"kind":"bridge","id":"span","x":17,"z":-15,"recipe":"stack"},
               {"kind":"object","id":"arrow","recipe":"stack","for":"goal marker"},
               {"kind":"object","id":"mat","recipe":"stack","for":"spawn point"},
               {"kind":"chest","id":"loot","x":14,"z":-8},
               {"kind":"cloud","id":"puff","x":0,"z":-18,"height":{"at":40}},
               {"kind":"fluid","id":"pond","shape":"pool","outline":{"type":"polygon","vertices":[[-6,-6],[0,-6],[0,-2]]}}]}
            """);
        var stored = await client.PutAsJsonAsync("/api/map/dressed/sketch", layout);
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var listed = await client.GetAsync(Pieces);
        await Assert.That(listed.IsSuccessStatusCode).IsTrue().Because(await listed.Content.ReadAsStringAsync());
        var before = (await ListAsync(client)).GetProperty("pieces").EnumerateArray().ToList();
        await Assert.That(before.Count).IsEqualTo(13);
        await Assert.That(await client.GetStringAsync("/api/map/dressed/sketch")).DoesNotContain("statedKind");
        await Assert.That(await client.GetStringAsync("/api/openapi/v1.json")).DoesNotContain("statedKind");

        foreach (var piece in before)
        {
            var sent = await client.PatchAsJsonAsync($"{Pieces}/{piece.GetProperty("id").GetString()}", piece);
            await Assert.That(sent.IsSuccessStatusCode).IsTrue().Because($"{piece} {await sent.Content.ReadAsStringAsync()}");
        }
        var after = (await ListAsync(client)).GetProperty("pieces");
        await Assert.That(after.GetRawText()).IsEqualTo(JsonSerializer.Serialize(before));
    }

    /// <summary>A key the registry holds no recipe under is refused naming the field, the answer every read
    /// of the document gives, rather than stored as the default recipe under a fresh key.</summary>
    [Test]
    public async Task A_placement_naming_a_recipe_the_map_does_not_hold_is_refused()
    {
        using var client = await BoardAsync();

        var resp = await client.PostAsJsonAsync(Pieces, new { kind = "boulder", x = 2, z = 2, seed = 2, recipe = "granite-9" });

        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var finding = (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("findings")[0];
        await Assert.That(finding.GetProperty("field").GetString()).IsEqualTo("recipe");
        await Assert.That(finding.GetProperty("message").GetString()).Contains("granite-9");
        await Assert.That((await ListAsync(client)).GetProperty("pieces").GetArrayLength()).IsEqualTo(0);
    }

    /// <summary>A kind the reader does not know is refused where it is posted, naming the field and every
    /// kind there is — the answer that makes the surface discoverable from a refusal as well as a schema.</summary>
    [Test]
    public async Task An_unknown_kind_is_refused_and_names_the_kinds()
    {
        using var client = await BoardAsync();

        var resp = await client.PostAsJsonAsync(Pieces, new { kind = "gazebo", x = 1, z = 1 });
        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);

        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var finding = body.GetProperty("findings")[0];
        await Assert.That(finding.GetProperty("rule").GetString()).IsEqualTo("RQ1");
        await Assert.That(finding.GetProperty("field").GetString()).IsEqualTo("kind");
        await Assert.That(finding.GetProperty("message").GetString()).Contains("boulder");
    }
}
