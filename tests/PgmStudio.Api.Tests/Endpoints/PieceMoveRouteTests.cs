using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>
/// <c>PATCH /map/{slug}/intent/pieces/{id}</c> — the route a drag on the sketch canvas arrives at. The
/// sketch draws the play pieces out of the stored intent, so a move has to be written back there or the
/// picture and the world build disagree about where a piece is.
///
/// <para>What the route owns rather than <c>PlayPieceMove</c> is the round trip: the stored intent is read,
/// the moved one is stored and projected the way an ordinary intent PUT is, and a refusal is answered at the
/// status that says whose fault it is — <b>404</b> where the id names no piece, <b>400</b> where the move
/// itself cannot be made.</para>
///
/// <para>Runs against the <c>pgm_studio_test</c> schema, so it runs serially with the other DB suites.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class PieceMoveRouteTests
{
    /// <summary>One team, one spawn on a ten-block region with a marker in the middle of it and a building
    /// on it — the smallest board that can answer every rule the move has.</summary>
    private const string Board = """
        {"meta":{"name":"Weirgate"},
         "teams":[{"id":"red","name":"Red","color":"red"}],
         "spawns":[{"team":"red","x":5,"z":5,
                    "protection":[{"points":[[0,0],[10,0],[10,10],[0,10]]}],
                    "house":{"wings":[{"corners":[[2,2],[7,7]]}]}}]}
        """;

    private static async Task<(HttpClient Client, string Slug)> BoardAsync()
    {
        await ApiTestFactory.ResetSchemaAsync();
        var client = ApiTestFactory.Shared.CreateClient();

        var create = await client.PostAsJsonAsync("/api/sketch", new { name = "Weirgate" });
        await Assert.That(create.IsSuccessStatusCode).IsTrue().Because(await create.Content.ReadAsStringAsync());
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;

        var stored = await client.PutAsync($"/api/map/{slug}/intent",
            new StringContent(Board, Encoding.UTF8, "application/json"));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());
        return (client, slug);
    }

    private static Task<HttpResponseMessage> MoveAsync(
        HttpClient client, string slug, string id, object body) =>
        client.PatchAsJsonAsync($"/api/map/{slug}/intent/pieces/{id}", body);

    /// <summary>The bounds the map's own <c>red-spawn</c> protection region carries, read off the region tree
    /// — the projected document rather than the intent artifact, which is what makes it a projection test.</summary>
    private static async Task<(double MinX, double MinZ, double MaxX, double MaxZ)> ProtectionAsync(
        HttpClient client, string slug)
    {
        var tree = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/regions/tree");
        // The tree nests, so the walk does: a protection region hangs under whatever contains it.
        static IEnumerable<JsonElement> Walk(JsonElement region)
        {
            yield return region;
            if (region.TryGetProperty("children", out var kids))
                foreach (var kid in kids.EnumerateArray())
                    foreach (var found in Walk(kid)) yield return found;
        }
        var region = tree.GetProperty("groups").EnumerateArray()
            .SelectMany(group => group.GetProperty("regions").EnumerateArray())
            .SelectMany(Walk)
            .First(r => r.GetProperty("id").GetString() == "red-spawn");
        var bounds = region.GetProperty("bounds");
        return (bounds.GetProperty("min_x").GetDouble(), bounds.GetProperty("min_z").GetDouble(),
                bounds.GetProperty("max_x").GetDouble(), bounds.GetProperty("max_z").GetDouble());
    }

    private static async Task<JsonElement> SpawnAsync(HttpClient client, string slug) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/intent"))
            .GetProperty("spawns").EnumerateArray().First();

    [Test]
    public async Task A_monument_of_the_maps_own_recipe_is_listed_at_the_rectangle_the_recipe_takes()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;
        const string layout = """{"layers":[],"dressing":{"recipes":{"wide":{"kind":"blocks","parts":[{"name":"body","blocks":[[-1,0,0,49,0],[0,0,0,49,0],[1,0,0,49,0]]}]}}}}""";
        var drawn = await client.PutAsync($"/api/map/{slug}/sketch", new StringContent(layout, Encoding.UTF8, "application/json"));
        await Assert.That(drawn.IsSuccessStatusCode).IsTrue().Because(await drawn.Content.ReadAsStringAsync());
        var stored = await client.PutAsync($"/api/map/{slug}/intent", new StringContent(
            """{"teams":[{"id":"red","name":"Red","color":"red"}],"destroyables":[{"id":"m","owner":"red","x":20,"z":20,"recipe":"wide"}]}""",
            Encoding.UTF8, "application/json"));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var piece = (await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/intent/pieces")).EnumerateArray()
            .Single(entry => entry.GetProperty("id").GetString() == "m");

        await Assert.That(piece.GetProperty("maxX").GetDouble() - piece.GetProperty("minX").GetDouble()).IsEqualTo(3);
    }

    [Test]
    public async Task A_rooms_house_is_set_whole_and_a_wing_it_cannot_stand_is_refused()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;

        var grown = await client.PutAsJsonAsync($"/api/map/{slug}/intent/pieces/spawn-red/house", new
        {
            house = new { wings = new object[] { new { corners = new[] { new[] { 2, 2 }, new[] { 7, 7 } } },
                                                 new { corners = new[] { new[] { 2, 8 }, new[] { 7, 9 } } } } },
        });
        await Assert.That(grown.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because("a wing 2 blocks deep is no wing");
        await Assert.That(await grown.Content.ReadAsStringAsync()).Contains("less than 3 blocks across");

        var set = await client.PutAsJsonAsync($"/api/map/{slug}/intent/pieces/spawn-red/house", new
        {
            house = new { wings = new object[] { new { corners = new[] { new[] { 2, 2 }, new[] { 5, 7 } } },
                                                 new { corners = new[] { new[] { 6, 2 }, new[] { 9, 7 } } } } },
        });
        await Assert.That(set.IsSuccessStatusCode).IsTrue().Because(await set.Content.ReadAsStringAsync());
        var wings = (await SpawnAsync(client, slug)).GetProperty("house").GetProperty("wings");
        await Assert.That(wings.GetArrayLength()).IsEqualTo(2);
        await Assert.That(wings[1].GetProperty("corners")[1][0].GetDouble()).IsEqualTo(9);
    }

    [Test]
    public async Task A_rooms_seats_are_read_as_built_and_set_with_its_house()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;
        var route = $"/api/map/{slug}/intent/pieces/spawn-red";

        var derived = await client.GetFromJsonAsync<RoomInteriorDto>($"{route}/interior");
        await Assert.That(derived!.Stated).IsFalse().Because("the house states no seats");
        await Assert.That(derived.Corner).IsEquivalentTo(new[] { 2, 2 });
        await Assert.That(derived.Floor).IsEquivalentTo(new[] { 1, 1, 5, 5 }).Because("a wall course stands round a 6-block room");
        await Assert.That(derived.Monuments[0]).IsEquivalentTo(new[] { 4, 4 }).Because("the door is on +z, and its left-hand corner is the east one");

        object House(params int[][] seats) => new
        {
            house = new { wings = new object[] { new { corners = new[] { new[] { 2, 2 }, new[] { 7, 7 } } } }, monuments = seats },
        };
        var padded = await client.PutAsJsonAsync($"{route}/house", House([1, 1], [2, 2]));
        await Assert.That(padded.IsSuccessStatusCode).IsTrue().Because("seat 1 stands on the pad, and the derived seats stand in");
        await Assert.That(await padded.Content.ReadAsStringAsync()).Contains("WX15");
        var shared = await client.PutAsJsonAsync($"{route}/house", House([1, 1], [1, 1]));
        await Assert.That(shared.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because("two seats on one cell");
        await Assert.That(await shared.Content.ReadAsStringAsync()).Contains("WX16");

        var set = await client.PutAsJsonAsync($"{route}/house", House([4, 1], [1, 1]));
        await Assert.That(set.IsSuccessStatusCode).IsTrue().Because(await set.Content.ReadAsStringAsync());
        var stated = await client.GetFromJsonAsync<RoomInteriorDto>($"{route}/interior");
        await Assert.That(stated!.Stated).IsTrue();
        await Assert.That(stated.Monuments.Select(cell => (cell[0], cell[1]))).IsEquivalentTo(new[] { (4, 1), (1, 1) });

        var missing = await client.GetAsync($"/api/map/{slug}/intent/pieces/spawn-blue/interior");
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_rooms_doors_are_set_whole_and_read_back_as_built()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;

        var read = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/intent/pieces/spawn-red/doors");
        await Assert.That(read.GetProperty("stated").GetBoolean()).IsFalse()
            .Because("the spawn states none, and opens on the wall its yaw leans into");
        await Assert.That(read.GetProperty("doors").GetArrayLength()).IsEqualTo(1);

        var outside = await client.PutAsJsonAsync($"/api/map/{slug}/intent/pieces/spawn-red/doors",
            new { doors = new[] { new { edge = "north", x = 5.5, z = -4.0 } } });
        await Assert.That(outside.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because("the point stands off the region");

        var none = await client.PutAsJsonAsync($"/api/map/{slug}/intent/pieces/spawn-red/doors", new { doors = Array.Empty<object>() });
        await Assert.That(none.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because("a room opens through at least one door");

        var set = await client.PutAsJsonAsync($"/api/map/{slug}/intent/pieces/spawn-red/doors",
            new { doors = new object[] { new { edge = "east", x = 10.0, z = 4.5 }, new { edge = "north" } } });
        await Assert.That(set.IsSuccessStatusCode).IsTrue().Because(await set.Content.ReadAsStringAsync());
        var stored = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/intent/pieces/spawn-red/doors");
        await Assert.That(stored.GetProperty("stated").GetBoolean()).IsTrue();
        await Assert.That(stored.GetProperty("doors")[0].GetProperty("edge").GetString()).IsEqualTo("east");
        await Assert.That(stored.GetProperty("doors")[0].GetProperty("z").GetDouble()).IsEqualTo(4.5);
        await Assert.That(stored.GetProperty("doors")[1].TryGetProperty("x", out var _)).IsFalse()
            .Because("a door stating no point is centred on its wall");

        var missing = await client.GetAsync($"/api/map/{slug}/intent/pieces/spawn-blue/doors");
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_moved_region_is_stored_with_the_room_seated_on_it()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;

        var moved = await MoveAsync(client, slug, "spawn-red",
            new { minX = 100, minZ = 50, maxX = 110, maxZ = 60 });
        await Assert.That(moved.IsSuccessStatusCode).IsTrue().Because(await moved.Content.ReadAsStringAsync());

        var spawn = await SpawnAsync(client, slug);
        var region = spawn.GetProperty("protection").EnumerateArray().Single();
        await Assert.That(region.GetProperty("points")[0][0].GetInt32()).IsEqualTo(100);
        await Assert.That(region.GetProperty("points")[0][1].GetInt32()).IsEqualTo(50);
        // The marker and the building travelled the same hundred and fifty blocks.
        await Assert.That(spawn.GetProperty("x").GetDouble()).IsEqualTo(105);
        await Assert.That(spawn.GetProperty("z").GetDouble()).IsEqualTo(55);
        await Assert.That(spawn.GetProperty("house").GetProperty("wings")[0].GetProperty("corners")[0][0].GetDouble()).IsEqualTo(102);
    }

    /// <summary>An id naming no piece is a subject the studio does not hold, which is a different fault
    /// from a move it cannot make: only one of them is something the caller can fix by asking differently.</summary>
    [Test]
    public async Task An_id_naming_no_piece_answers_404()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;

        var missing = await MoveAsync(client, slug, "spawn-green",
            new { minX = 0, minZ = 0, maxX = 10, maxZ = 10 });

        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await missing.Content.ReadAsStringAsync()).Contains("RQ4");
    }

    [Test]
    public async Task A_resize_is_stored_and_one_that_leaves_the_house_no_inside_answers_400_and_stores_nothing()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;

        var resized = await MoveAsync(client, slug, "spawn-red", new { minX = 0, minZ = 0, maxX = 14, maxZ = 10 });
        await Assert.That(resized.IsSuccessStatusCode).IsTrue().Because(await resized.Content.ReadAsStringAsync());

        var refused = await MoveAsync(client, slug, "spawn-red",
            new { minX = 0, minZ = 0, maxX = 3, maxZ = 10 });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.Content.ReadAsStringAsync()).Contains("no inside");

        // And the board is as the resize left it — a refused move is not a partial one.
        var region = (await SpawnAsync(client, slug)).GetProperty("protection").EnumerateArray().Single();
        await Assert.That(region.GetProperty("points")[2][0].GetInt32()).IsEqualTo(14);
    }

    /// <summary>The building is the house on the region's ground, so one carried off it stands over whatever
    /// the neighbour happens to be. <c>WX12</c> is the rule that already says so.</summary>
    [Test]
    public async Task A_building_carried_off_its_region_answers_400_under_WX12()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;

        var refused = await MoveAsync(client, slug, "spawn-red",
            new { part = "building", minX = 6, minZ = 6, maxX = 12, maxZ = 12 });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.Content.ReadAsStringAsync()).Contains("WX12");
    }

    /// <summary>The move projects, which is the whole point of routing it through the intent write rather
    /// than storing the artifact alone: the map's own regions are rewritten in the same call, so the document
    /// a server would load has the spawn region where the drag put it rather than where the plan did.</summary>
    [Test]
    public async Task A_moved_region_reaches_the_map_the_intent_projects_into()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;

        await Assert.That(await ProtectionAsync(client, slug))
            .IsEqualTo((0, 0, 10, 10));

        var moved = await MoveAsync(client, slug, "spawn-red",
            new { minX = 100, minZ = 50, maxX = 110, maxZ = 60 });
        await Assert.That(moved.IsSuccessStatusCode).IsTrue().Because(await moved.Content.ReadAsStringAsync());

        await Assert.That(await ProtectionAsync(client, slug))
            .IsEqualTo((100, 50, 110, 60));
    }

    /// <summary>A turn is asked of the same route and stored the same way: the ten-block region turns about
    /// its middle, a square, so it stands where it stood and the building on it turns.</summary>
    [Test]
    public async Task A_turn_is_stored_with_the_room_turned()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;

        var turned = await MoveAsync(client, slug, "spawn-red", new { turn = 1 });
        await Assert.That(turned.IsSuccessStatusCode).IsTrue().Because(await turned.Content.ReadAsStringAsync());

        var spawn = await SpawnAsync(client, slug);
        await Assert.That(spawn.GetProperty("protection").EnumerateArray().Single().GetProperty("points")[0][0].GetInt32())
            .IsEqualTo(0);
        await Assert.That(spawn.GetProperty("z").GetDouble()).IsEqualTo(5);
    }

    [Test]
    public async Task A_body_stating_a_rectangle_and_a_turn_answers_400()
    {
        var (client, slug) = await BoardAsync();
        using var _ = client;

        var both = await MoveAsync(client, slug, "spawn-red", new { minX = 0, minZ = 0, maxX = 10, maxZ = 10, turn = 1 });
        var neither = await MoveAsync(client, slug, "spawn-red", new { part = "building" });

        await Assert.That(both.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(neither.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    /// <summary>A build area moved on a mirrored map moves its mirror image with it.</summary>
    [Test]
    public async Task A_build_area_takes_its_image_along()
    {
        var (client, slug) = await BoardAsync();
        var stored = await client.PutAsync($"/api/map/{slug}/intent", new StringContent("""
            {"meta":{"name":"Weirgate"},
             "symmetry":{"mode":"mirror_x","centerX":50,"centerZ":50},
             "build":{"areas":[{"id":"bridge","points": [[10, 20], [20, 20], [20, 30], [10, 30]]},
                               {"id":"bridge-image","points": [[80, 20], [90, 20], [90, 30], [80, 30]]}]}}
            """, Encoding.UTF8, "application/json"));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var moved = await MoveAsync(client, slug, "bridge", new { minX = 12, minZ = 20, maxX = 22, maxZ = 30 });
        await Assert.That(moved.IsSuccessStatusCode).IsTrue().Because(await moved.Content.ReadAsStringAsync());

        var areas = (await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/intent"))
            .GetProperty("build").GetProperty("areas").EnumerateArray()
            .Select(area => (area.GetProperty("id").GetString()!, area.GetProperty("points")[0][0].GetDouble())).ToList();
        await Assert.That(areas).IsEquivalentTo(new[] { ("bridge", 12.0), ("bridge-image", 78.0) });
    }

    /// <summary>A piece added through the route arrives with its image on a mirrored sketch, answers its id, and
    /// deleting that id takes both out again.</summary>
    [Test]
    public async Task An_added_piece_and_its_image_are_stored_and_deleted_together()
    {
        var (client, slug) = await BoardAsync();
        var laid = await client.PutAsJsonAsync($"/api/map/{slug}/intent/symmetry", new SymmetryRequest(SymmetryModes.MirrorX, 50, 50));
        await Assert.That(laid.IsSuccessStatusCode).IsTrue().Because(await laid.Content.ReadAsStringAsync());

        var added = await client.PostAsJsonAsync($"/api/map/{slug}/intent/pieces",
            new { kind = "buildArea", minX = 10, minZ = 20, maxX = 20, maxZ = 30 });
        await Assert.That(added.IsSuccessStatusCode).IsTrue().Because(await added.Content.ReadAsStringAsync());
        var id = (await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

        static async Task<List<double>> AreasAsync(HttpClient client, string slug) =>
            [.. (await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/intent/pieces"))
                .EnumerateArray().Where(piece => piece.GetProperty("kind").GetString() == "buildArea")
                .Select(piece => piece.GetProperty("minX").GetDouble())];
        await Assert.That(await AreasAsync(client, slug)).IsEquivalentTo(new[] { 10.0, 80.0 });

        var deleted = await client.DeleteAsync($"/api/map/{slug}/intent/pieces/{id}");
        await Assert.That(deleted.IsSuccessStatusCode).IsTrue().Because(await deleted.Content.ReadAsStringAsync());
        await Assert.That(await AreasAsync(client, slug)).IsEmpty();

        var unknown = await client.PostAsJsonAsync($"/api/map/{slug}/intent/pieces",
            new { kind = "bridge", minX = 0, minZ = 0, maxX = 4, maxZ = 4 });
        await Assert.That((int)unknown.StatusCode).IsEqualTo(400);
    }

    /// <summary>A board whose intent states no teams — a sketch drawn from nothing — takes a spawn and a wool room
    /// through the route, each with its image, and the map then states the teams that own them.</summary>
    [Test]
    public async Task A_spawn_and_a_wool_room_are_placed_on_a_map_stating_no_teams()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = (await (await client.PostAsJsonAsync("/api/sketch", new { name = "Teamless" }))
            .Content.ReadFromJsonAsync<OriginatedDto>())!.Slug;

        foreach (var (kind, minX) in new[] { ("spawn", -80), ("woolRoom", -60) })
        {
            var added = await client.PostAsJsonAsync($"/api/map/{slug}/intent/pieces",
                new { kind, minX, minZ = 0, maxX = minX + 10, maxZ = 8 });
            await Assert.That(added.IsSuccessStatusCode).IsTrue()
                .Because($"{kind}: {await added.Content.ReadAsStringAsync()}");
        }

        var pieces = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/intent/pieces");
        await Assert.That(pieces.EnumerateArray().Count(piece => piece.GetProperty("kind").GetString() == "spawn")).IsEqualTo(2);
        await Assert.That(pieces.EnumerateArray().Count(piece => piece.GetProperty("kind").GetString() == "woolRoom")).IsEqualTo(2);
        var intent = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/intent");
        await Assert.That(intent.GetProperty("teams").GetArrayLength()).IsEqualTo(2);
    }
}
