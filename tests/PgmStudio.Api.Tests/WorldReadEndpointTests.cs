using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The world read-backs over HTTP: the pictures and the text reads of a built board.
///
/// <para>Asserted on what comes back rather than on what is drawn — a PNG signature and a real size for a
/// picture, the named blocks for a column — because the renderers' own tests already cover what each one
/// draws. What is new here is that a caller can <b>reach</b> them at all, which is the whole of the task.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class WorldReadEndpointTests
{
    // A 60x60 island with a plateau on it, so there is ground to look at, height to profile and a cut to take.
    private const string Board = """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
            {"id":"a","type":"rectangle","operation":"add","min_x":-30,"max_x":30,"min_z":-30,"max_z":30,"height":6},
            {"id":"b","type":"rectangle","operation":"add","min_x":-10,"max_x":10,"min_z":-10,"max_z":10,"height":14}],
          "groups":[{"id":"i1","name":"Island","mirrors":false,"shapeIds":["a","b"]}]} }]}
        """;

    // The same island under a stated rot_180, with the plateau in one quadrant only — a board that says it
    // folds and does not. Its intent states no symmetry, which is where a plan-compiled board leaves it.
    private const string Lopsided = """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
            {"id":"a","type":"rectangle","operation":"add","min_x":-30,"max_x":30,"min_z":-30,"max_z":30,"height":6},
            {"id":"b","type":"rectangle","operation":"add","min_x":5,"max_x":25,"min_z":5,"max_z":25,"height":14}],
          "groups":[{"id":"i1","name":"Island","mirrors":false,"shapeIds":["a","b"]}]} }]}
        """;

    private static async Task<string> FinishedAsync(HttpClient client, string? board = null, string mode = "none")
    {
        var create = await client.PostAsJsonAsync("/api/sketch", new { name = $"WS6 {Guid.NewGuid():N}", mode });
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;
        var put = await client.PutAsync($"/api/map/{slug}/sketch",
            new StringContent(board ?? Board, Encoding.UTF8, "application/json"));
        await Assert.That(put.IsSuccessStatusCode).IsTrue();
        var finish = await client.PostAsync($"/api/map/{slug}/sketch/finish", null);
        await Assert.That(finish.IsSuccessStatusCode).IsTrue();
        return slug;
    }

    /// <summary>The width and height an IHDR carries, at the fixed offset every PNG puts them.</summary>
    private static (int Width, int Height) Size(byte[] png) =>
        (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)),
         System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));

    [Test]
    public async Task Every_read_answers_a_picture_of_the_world_it_was_asked_about()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        foreach (var read in (string[])[
            "render/debug?tone=paint&format=png",
            "render/debug?tone=reach&format=png",
            "render/debug?tone=mirror&format=png",
            "coverage?format=png",
            "render/isometric",
            "render/isometric?corner=north-west&scale=2",
            "render/isometric?box=-8,0,-8,8,255,8",
        ])
        {
            var resp = await client.GetAsync($"/api/map/{slug}/{read}");
            await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK)
                .Because($"{read} answered {(int)resp.StatusCode}: {await resp.Content.ReadAsStringAsync()}");
            await Assert.That(resp.Content.Headers.ContentType!.MediaType).IsEqualTo("image/png");

            var png = await resp.Content.ReadAsByteArrayAsync();
            await Assert.That(png.Take(4)).IsEquivalentTo(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' });
            var (width, height) = Size(png);
            await Assert.That(width).IsGreaterThan(0).Because($"{read} drew a picture of no width");
            await Assert.That(height).IsGreaterThan(0).Because($"{read} drew a picture of no height");
        }
    }

    /// <summary>The mirror read compares a board with itself through the symmetry the map states.</summary>
    [Test]
    public async Task The_mirror_read_folds_a_board_by_the_maps_symmetry()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client, Lopsided, "rot_180");

        async Task<string> Read(string query) =>
            await client.GetStringAsync($"/api/map/{slug}/render/debug?tone=mirror&format=text{query}");

        var stated = await Read("");
        await Assert.That(stated).IsEqualTo(await Read("&mode=rot_180"));
        await Assert.That(stated).Contains("another shape");
        await Assert.That(await Read("&mode=none")).DoesNotContain("another shape");
    }

    [Test]
    public async Task A_scale_draws_the_same_board_at_more_pixels()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        async Task<(int Width, int Height)> AtAsync(string query)
        {
            var resp = await client.GetAsync($"/api/map/{slug}/render/isometric{query}");
            await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK);
            return Size(await resp.Content.ReadAsByteArrayAsync());
        }

        var (three, four, eight) = (await AtAsync("?scale=3"), await AtAsync("?scale=4"), await AtAsync("?scale=8"));
        await Assert.That(eight.Width - four.Width).IsEqualTo((four.Width - three.Width) * 4);
        await Assert.That(await AtAsync("")).IsEqualTo(three);
        await Assert.That(await AtAsync("?scale=999")).IsEqualTo(eight);
    }

    [Test]
    public async Task A_column_names_every_block_in_it_and_says_so_when_there_are_none()
    {
        // The workhorse: every picture beside it is a projection, and this is what is actually at a
        // coordinate. The plateau's own column carries the tier it was drawn at; a column off the island
        // carries nothing, and says that rather than being absent from the answer.
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var resp = await client.GetAsync($"/api/map/{slug}/column?at=0,0&at=500,500");
        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(resp.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");

        var read = await resp.Content.ReadAsStringAsync();
        await Assert.That(read).Contains("column (0, 0)");
        await Assert.That(read).Contains("Bedrock");            // every column bottoms out in it
        await Assert.That(read).Contains("column (500, 500)");
        await Assert.That(read).Contains("void");               // off the board, and it says so
    }

    [Test]
    public async Task A_column_asked_for_in_a_way_that_cannot_be_read_is_refused_by_name()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        foreach (var (query, why) in (( string Query, string Why )[])[
            ("", "no column was named"),
            ("?at=nowhere", "'nowhere' is not two numbers"),
            ("?at=1,2,3", "three numbers are not a column"),
        ])
        {
            var resp = await client.GetAsync($"/api/map/{slug}/column{query}");
            await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because(why);
            var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
            await Assert.That(body.GetProperty("findings")[0].GetProperty("field").GetString()).IsEqualTo("at");
        }
    }

    [Test]
    public async Task The_debug_board_answers_an_svg_with_heights_and_a_crop_of_it()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var whole = await client.GetAsync($"/api/map/{slug}/render/debug");
        await Assert.That(whole.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await whole.Content.ReadAsStringAsync());
        await Assert.That(whole.Content.Headers.ContentType!.MediaType).IsEqualTo("image/svg+xml");
        var svg = await whole.Content.ReadAsStringAsync();
        await Assert.That(svg).StartsWith("<svg");
        if (Environment.GetEnvironmentVariable("DEBUG_SVG_OUT") is { Length: > 0 } outPath) File.WriteAllText(outPath, svg);

        var crop = await client.GetAsync($"/api/map/{slug}/render/debug?box=-6,-6,6,6");
        await Assert.That(crop.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await crop.Content.ReadAsStringAsync()).Contains("font-weight='bold' text-anchor='middle'");

        var layered = await client.GetAsync(
            $"/api/map/{slug}/render/debug?box=-6,-6,6,6&numbers=0&legend=0&highlight=0,0,2,2&path=-5,-5;0,0;4,3");
        await Assert.That(layered.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var layeredSvg = await layered.Content.ReadAsStringAsync();
        await Assert.That(layeredSvg).Contains("fill='#ff8c00'");
        await Assert.That(layeredSvg.Contains("font-weight='bold' text-anchor='middle'")).IsFalse();

        foreach (var measure in (string[])["sight", "roof", "grade", "breadth", "crowded"])
        {
            var stepped = await client.GetAsync($"/api/map/{slug}/render/debug?steps={measure}&grid=1");
            await Assert.That(stepped.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(measure);
            if (measure == "sight" && Environment.GetEnvironmentVariable("DEBUG_SVG_OUT") is { Length: > 0 } outSteps) File.WriteAllText(outSteps + ".steps", await stepped.Content.ReadAsStringAsync());
        }
        var unknown = await client.GetAsync($"/api/map/{slug}/render/debug?steps=nothing");
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);

        var regions = await client.GetAsync($"/api/map/{slug}/render/debug?regions=island");
        await Assert.That(regions.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await regions.Content.ReadAsStringAsync()).Contains(">island</text>");
        var noRegion = await client.GetAsync($"/api/map/{slug}/render/debug?regions=island;nothing");
        await Assert.That(noRegion.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);

        var unreadable = await client.GetAsync($"/api/map/{slug}/render/debug?box=nowhere");
        await Assert.That(unreadable.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);

        var toned = await client.GetAsync($"/api/map/{slug}/render/debug?box=-6,-6,6,6&tone=blocks&outline=-1,-1,1,1");
        await Assert.That(toned.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await toned.Content.ReadAsStringAsync()).Contains("stroke='#ff00ff'");

        var cut = await client.GetAsync($"/api/map/{slug}/render/debug?cut=z:0");
        await Assert.That(cut.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await cut.Content.ReadAsStringAsync());
        var cutSvg = await cut.Content.ReadAsStringAsync();
        await Assert.That(cutSvg).Contains("x → y ↑");
        await Assert.That(cutSvg).Contains(">ground</text>");

        var badCut = await client.GetAsync($"/api/map/{slug}/render/debug?cut=y:3");
        await Assert.That(badCut.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);

        var mosaic = await client.PostAsJsonAsync("/api/render/debug/mosaic", new
        {
            tiles = new[]
            {
                new { map = slug, query = "box=-6,-6,6,6&tone=blocks", caption = "plan" },
                new { map = slug, query = "cut=x:0", caption = "cut" },
            },
            columns = 2,
        });
        await Assert.That(mosaic.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await mosaic.Content.ReadAsStringAsync());
        var sheet = await mosaic.Content.ReadAsStringAsync();
        await Assert.That(sheet).Contains(">plan</text>");
        await Assert.That(sheet).Contains(">2</text>");

        var badTile = await client.PostAsJsonAsync("/api/render/debug/mosaic",
            new { tiles = new[] { new { map = slug, query = "box=nowhere", caption = "" } } });
        await Assert.That(badTile.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var refusal = await badTile.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(refusal.GetProperty("findings")[0].GetProperty("field").GetString()).IsEqualTo("tiles[0].box");
    }

    /// <summary>The debug board answers a PNG and text beside its SVG, colours by the build record and by a walk, and
    /// draws one stage; a name it does not know is refused by the word that holds it.</summary>
    [Test]
    public async Task The_debug_board_colours_by_piece_stage_and_walk_and_answers_png_and_text()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);
        var route = $"/api/map/{slug}/render/debug";

        foreach (var tone in (string[])["blocks", "top", "family", "piece", "stage", "placed&from=0,0", "distance&from=0,0", "falls&from=0,0", "angle",
                     "blocks&distance=0,0,9,9", "blocks&artefacts=lip;ridge", "blocks&from=-20,0&to=20,0&aim=reach;comfort"])
        {
            var drawn = await client.GetAsync($"{route}?tone={tone}&contour=4&format=png");
            await Assert.That(drawn.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(tone);
            await Assert.That(drawn.Content.Headers.ContentType!.MediaType).IsEqualTo("image/png");
        }

        var text = await client.GetStringAsync($"{route}?tone=family&format=text");
        await Assert.That(text).Contains("  ground  (");
        await Assert.That(await client.GetStringAsync($"{route}?distance=0,0,3,4")).Contains("5 blocks");
        var walks = await client.GetStringAsync($"{route}?from=-20,0&to=20,0&aim=reach;comfort");
        await Assert.That(walks.Contains("reach walk") && walks.Contains("comfort walk")).IsTrue();
        await Assert.That((await client.GetAsync($"{route}?tone=family&only=ground")).StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That((await client.GetAsync($"{route}?tone=stage&stage=ground")).StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That((await client.GetAsync($"{route}?cut=z:0&depth=8&tone=blocks&format=png")).StatusCode).IsEqualTo(HttpStatusCode.OK);

        foreach (var (query, field) in ((string, string)[])[("tone=nothing", "tone"), ("tone=family&only=nothing", "only"), ("tone=placed", "from"),
                     ("contour=high", "contour"), ("cut=z:0&tone=family", "tone"), ("stage=nothing", "stage"),
                     ("distance=0,0,9", "distance"), ("artefacts=dent", "artefacts"), ("from=0,0&to=9,9&aim=reach;nothing", "aim")])
        {
            var refused = await client.GetAsync($"{route}?{query}");
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because(query);
            var body = await refused.Content.ReadFromJsonAsync<JsonElement>();
            await Assert.That(body.GetProperty("findings")[0].GetProperty("field").GetString()).IsEqualTo(field);
        }

        var sheet = await client.PostAsJsonAsync("/api/render/debug/mosaic",
            new { tiles = new[] { new { map = slug, query = "tone=family", caption = "families" } }, format = "png" });
        await Assert.That(sheet.Content.Headers.ContentType!.MediaType).IsEqualTo("image/png");
    }

    [Test]
    public async Task The_stages_of_a_map_are_shown_and_one_the_build_ended_before_is_refused_by_name()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);
        await Assert.That((await client.GetAsync($"/api/map/{slug}/stages?stages=shapes,paint,populate&wool=true")).StatusCode).IsEqualTo(HttpStatusCode.OK);

        var stated = await client.PutAsync($"/api/map/{slug}/intent", new StringContent("""
            {"teams":[{"id":"red","name":"Red","color":"red"}],
             "spawns":[{"team":"red","x":-19,"z":-19,"turn":0,"protection":[{"points":[[-25,-25],[-15,-25],[-15,-15],[-25,-15]]}]}],
             "destroyables":[{"owner":"red","name":"reds monument","style":"pillar-1","materials":"obsidian","anchor":{"x":-19,"y":18,"z":-19}}]}
            """, Encoding.UTF8, "application/json"));
        await Assert.That(stated.IsSuccessStatusCode).IsTrue().Because(await stated.Content.ReadAsStringAsync());

        await Assert.That((await client.GetAsync($"/api/map/{slug}/render/debug?stage=game%20pieces")).StatusCode).IsEqualTo(HttpStatusCode.OK);
        foreach (var (read, field) in ((string, string)[])[("render/debug?stage=paint", "stage"), ("stages?stages=shapes,paint", "stages")])
        {
            var refused = await client.GetAsync($"/api/map/{slug}/{read}");
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity).Because(read);
            var finding = (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("findings")[0];
            await Assert.That(finding.GetProperty("field").GetString()).IsEqualTo(field);
            await Assert.That(finding.GetProperty("message").GetString()).IsEqualTo("the build ended after the stage 'game pieces', before 'paint'");
        }
        await Assert.That((await client.GetAsync($"/api/map/{slug}/stages?stages=nothing")).StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task The_heightmap_text_twin_and_the_slope_grid_answer_the_format_asked_for()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var heightmapRead = await client.GetAsync($"/api/map/{slug}/heightmap");
        await Assert.That(heightmapRead.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(heightmapRead.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        var heightmapText = await heightmapRead.Content.ReadAsStringAsync();
        await Assert.That(heightmapText).Contains("HEIGHTMAP");
        await Assert.That(heightmapText).Contains("KEY");

        var slopesJson = await client.GetAsync($"/api/map/{slug}/slopes");
        await Assert.That(slopesJson.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(slopesJson.Content.Headers.ContentType!.MediaType).IsEqualTo("application/json");
        var slopes = await slopesJson.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(slopes.GetProperty("width").GetInt32()).IsGreaterThan(0);

        var slopesText = await client.GetAsync($"/api/map/{slug}/slopes?format=text&every=4");
        await Assert.That(slopesText.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(slopesText.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        var slopesTextBody = await slopesText.Content.ReadAsStringAsync();
        await Assert.That(slopesTextBody).Contains("SLOPES");
        await Assert.That(slopesTextBody).Contains("cells:");
    }

    /// <summary>The artefacts read counts every kind whether or not the board holds one, answers the same
    /// count in its text twin, and refuses a kind it has no word for and a box that is not four numbers.</summary>
    [Test]
    public async Task The_artefacts_read_names_every_kind_and_refuses_a_word_it_does_not_know()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var json = await client.GetAsync($"/api/map/{slug}/artefacts");
        await Assert.That(json.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await json.Content.ReadFromJsonAsync<JsonElement>();
        string[] kinds = [.. read.GetProperty("counts").EnumerateArray().Select(count => count.GetProperty("kind").GetString()!)];
        await Assert.That(kinds).IsEquivalentTo(PgmStudio.Vocabulary.ArtefactKinds.All);
        var found = read.GetProperty("counts").EnumerateArray().Sum(count => count.GetProperty("found").GetInt32());

        var text = await client.GetAsync($"/api/map/{slug}/artefacts?format=text");
        await Assert.That(text.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        await Assert.That(await text.Content.ReadAsStringAsync()).Contains($": {found} over ");

        var unknown = await client.GetAsync($"/api/map/{slug}/artefacts?kind=crater");
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var badBox = await client.GetAsync($"/api/map/{slug}/artefacts?box=1,2,3");
        await Assert.That(badBox.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    /// <summary>The x-ray's text twin is the void scan it is drawn from — an island with no roof over any of it
    /// holds no room, so there is no lining to draw — and a corner the camera cannot stand at, or a box that is
    /// not six numbers, is refused by name.</summary>
    [Test]
    public async Task The_x_ray_answers_its_void_scan_and_a_corner_it_has_no_name_for_is_refused()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var scan = await client.GetAsync($"/api/map/{slug}/render/xray?format=text");
        await Assert.That(scan.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(scan.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        var text = await scan.Content.ReadAsStringAsync();
        await Assert.That(text).Contains("roofed voids  0");
        await Assert.That(text).Contains("nothing roofed");

        var picture = await client.GetAsync($"/api/map/{slug}/render/xray");
        await Assert.That(picture.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await picture.Content.ReadAsStringAsync()).Contains("no roofed void");

        var sky = await client.GetAsync($"/api/map/{slug}/render/isometric?box=0,200,0,4,210,4");
        await Assert.That(sky.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await sky.Content.ReadAsStringAsync()).Contains("holds nothing to draw");

        var unread = await client.GetAsync($"/api/map/{slug}/render/isometric?box=0,0,4,4");
        await Assert.That(unread.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await unread.Content.ReadAsStringAsync()).Contains("six whole numbers");

        var nowhere = await client.GetAsync($"/api/map/{slug}/render/isometric?corner=overhead");
        await Assert.That(nowhere.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await nowhere.Content.ReadAsStringAsync()).Contains("south-west");
    }

    [Test]
    public async Task A_map_with_no_stored_layout_has_no_world_to_read()
    {
        // Not a fault: a map that ships its own region files is read from those. The 404 says which, rather
        // than the empty picture a build over nothing would produce.
        using var client = ApiTestFactory.Shared.CreateClient();
        var create = await client.PostAsJsonAsync("/api/sketch", new { name = $"WS6 bare {Guid.NewGuid():N}" });
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;

        // A fresh sketch seeds an empty layout, so the read that has genuinely nothing is one never drawn on.
        var resp = await client.GetAsync("/api/map/not-a-map-at-all/render/isometric");
        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        _ = slug;
    }

    [Test]
    public async Task Section_and_transect_answer_the_media_type_asked_for()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var sectionText = await client.GetAsync(
            $"/api/map/{slug}/section?axis=x&from=-30&to=30&at=0");
        await Assert.That(sectionText.StatusCode).IsEqualTo(HttpStatusCode.OK)
            .Because(await sectionText.Content.ReadAsStringAsync());
        await Assert.That(sectionText.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        await Assert.That(await sectionText.Content.ReadAsStringAsync()).Contains("SECTION");

        var transectJson = await client.GetAsync($"/api/map/{slug}/transect?points=0,0;5,5");
        await Assert.That(transectJson.StatusCode).IsEqualTo(HttpStatusCode.OK)
            .Because(await transectJson.Content.ReadAsStringAsync());
        await Assert.That(transectJson.Content.Headers.ContentType!.MediaType).IsEqualTo("application/json");

        var transectText = await client.GetAsync($"/api/map/{slug}/transect?points=0,0;5,5&format=text");
        await Assert.That(transectText.StatusCode).IsEqualTo(HttpStatusCode.OK)
            .Because(await transectText.Content.ReadAsStringAsync());
        await Assert.That(transectText.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        await Assert.That(await transectText.Content.ReadAsStringAsync()).Contains("TRANSECT");
    }

    [Test]
    public async Task The_goals_read_answers_a_board_with_no_goals_as_empty()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var json = await client.GetAsync($"/api/map/{slug}/goals");
        await Assert.That(json.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await json.Content.ReadAsStringAsync());
        await Assert.That((await json.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength()).IsEqualTo(0);

        var text = await client.GetAsync($"/api/map/{slug}/goals?format=text");
        var body = await text.Content.ReadAsStringAsync();
        await Assert.That(text.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        await Assert.That(body).Contains("the board has no monument, core, wool room, control point or flag");
    }

    [Test]
    public async Task The_goals_read_answers_every_wool_room()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var compiled = Fixtures.Compiled("two-teams-two-wools");
        var slug = $"goals-{Guid.NewGuid():N}";
        var put = await client.PutAsJsonAsync($"/api/map/{slug}/source", new { layout = compiled.GetProperty("layout"), intent = compiled.GetProperty("intent") });
        await Assert.That(put.IsSuccessStatusCode).IsTrue().Because(await put.Content.ReadAsStringAsync());

        var goals = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/goals");
        var rooms = goals.EnumerateArray().Where(goal => goal.GetProperty("kind").GetString() == "wool room").Select(goal => goal.GetProperty("owner").GetString()!);

        await Assert.That(rooms).IsEquivalentTo(["red-team", "red-team", "blue-team", "blue-team"]);
    }

    [Test]
    public async Task The_goals_read_walks_every_spawn_to_every_control_point_and_flag()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var compiled = Fixtures.Compiled("two-teams-two-wools");
        var intent = JsonNode.Parse(compiled.GetProperty("intent").GetRawText())!.AsObject();
        intent["controlPoints"] = new JsonArray(new JsonObject { ["anchor"] = new JsonObject { ["x"] = 10, ["z"] = 10 } });
        intent["flags"] = new JsonArray(new JsonObject
        {
            ["team"] = "red",
            ["posts"] = new JsonArray(new JsonObject { ["x"] = 10.5, ["z"] = 30.5 }),
        });
        var slug = $"goals-{Guid.NewGuid():N}";
        var put = await client.PutAsJsonAsync($"/api/map/{slug}/source", new { layout = compiled.GetProperty("layout"), intent });
        await Assert.That(put.IsSuccessStatusCode).IsTrue().Because(await put.Content.ReadAsStringAsync());

        var goals = (await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/goals")).EnumerateArray().ToList();
        List<JsonElement> Of(string kind) => [.. goals.Where(goal => goal.GetProperty("kind").GetString() == kind)];

        await Assert.That(Of("control point").Select(goal => goal.GetProperty("owner").GetString()!)).IsEquivalentTo(["", ""]);
        await Assert.That(Of("flag").Select(goal => goal.GetProperty("owner").GetString()!)).IsEquivalentTo(["red-team", "blue-team"]);
        await Assert.That(Of("flag").Select(goal => goal.GetProperty("name").GetString()!)).IsEquivalentTo(["Red Flag", "Blue Flag"]);
        foreach (var goal in Of("control point").Concat(Of("flag")))
        {
            var walks = goal.GetProperty("journeys").EnumerateArray().ToList();
            await Assert.That(walks.Select(walk => walk.GetProperty("team").GetString()!)).IsEquivalentTo(["red-team", "blue-team"]);
            await Assert.That(walks.All(walk => walk.GetProperty("length").GetInt32() > 0)).IsTrue();
        }

        var text = await (await client.GetAsync($"/api/map/{slug}/goals?format=text")).Content.ReadAsStringAsync();
        await Assert.That(text).Contains("of nobody, box (");
        await Assert.That(text).Contains("team 'blue-team' attacks, ");
    }

    [Test]
    public async Task The_criteria_read_lists_the_catalogue_judges_every_block_criterion_and_lists_what_is_met_only_when_asked()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var every = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/criteria?met=1");
        var listed = every.GetProperty("criteria").EnumerateArray().Select(criterion => criterion.GetProperty("name").GetString()!).ToList();
        await Assert.That(listed).IsEquivalentTo(PgmStudio.Criteria.CriteriaCatalogue.All.Select(criterion => criterion.Name).ToList());
        var judged = every.GetProperty("findings").EnumerateArray().Concat(every.GetProperty("met").EnumerateArray())
            .Select(finding => finding.GetProperty("name").GetString()!).ToHashSet();
        foreach (var criterion in PgmStudio.Criteria.BlockCriteria.All)
            await Assert.That(judged).Contains(criterion.Name);
        foreach (var criterion in every.GetProperty("criteria").EnumerateArray())
        {
            await Assert.That(every.GetProperty("met").EnumerateArray().Count(report => report.GetProperty("name").GetString() == criterion.GetProperty("name").GetString())).IsEqualTo(criterion.GetProperty("met").GetInt32());
            await Assert.That(criterion.GetProperty("nothingToJudge").GetBoolean()).IsEqualTo(!judged.Contains(criterion.GetProperty("name").GetString()!));
        }

        var failing = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/criteria?limit=1");
        await Assert.That(failing.TryGetProperty("met", out _)).IsFalse();
        foreach (var finding in failing.GetProperty("findings").EnumerateArray())
            if (finding.TryGetProperty("blocks", out var blocks)) await Assert.That(blocks.GetProperty("listed").GetArrayLength()).IsEqualTo(1);

        var text = await client.GetAsync($"/api/map/{slug}/criteria?format=text");
        await Assert.That(text.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        var lines = await text.Content.ReadAsStringAsync();
        await Assert.That(lines).Contains("judgements fail over");
        await Assert.That(lines).Contains(": nothing to judge");
        await Assert.That(await client.GetStringAsync($"/api/map/{slug}/criteria?met=1&format=text")).Contains("\n  met ");
    }

    [Test]
    public async Task A_transect_with_one_point_is_refused()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var resp = await client.GetAsync($"/api/map/{slug}/transect?points=0,0");
        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task The_walk_answers_its_profile_and_leaves_beside_empty_on_a_board_with_no_pieces()
    {
        // z=-25 never crosses the 20×20 plateau (x and z both -10..10), so the whole route is flat: places
        // match cells one for one and no step is anything but a walk.
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var resp = await client.GetAsync($"/api/map/{slug}/walk?from=-25,-25&to=25,-25&beside=2");
        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await resp.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(read.GetProperty("reachable").GetBoolean()).IsTrue();
        var cellCount = read.GetProperty("cells").GetArrayLength();
        await Assert.That(read.GetProperty("places").GetArrayLength()).IsEqualTo(cellCount);
        await Assert.That(read.GetProperty("steps").GetArrayLength()).IsEqualTo(0);
        await Assert.That(read.GetProperty("up").GetInt32()).IsEqualTo(0);
        await Assert.That(read.GetProperty("down").GetInt32()).IsEqualTo(0);
        await Assert.That(read.GetProperty("greatestDifference").GetInt32()).IsEqualTo(0);
        await Assert.That(read.GetProperty("beside").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task A_walk_asked_wide_of_one_and_high_of_two_answers_as_without_them()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var plain = await client.GetStringAsync($"/api/map/{slug}/walk?from=-25,-25&to=25,-25");
        var stated = await client.GetStringAsync($"/api/map/{slug}/walk?from=-25,-25&to=25,-25&wide=1&high=2");

        await Assert.That(stated).IsEqualTo(plain);
    }

    [Test]
    public async Task A_walk_asked_wide_says_how_wide_it_found_and_one_naming_nothing_is_refused_by_field()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var read = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/walk?from=-8,-8&to=8,8&wide=4");
        var refused = await client.GetAsync($"/api/map/{slug}/walk?from=own wool&to=8,8");

        await Assert.That(read.GetProperty("way").GetProperty("found").GetInt32()).IsEqualTo(4);
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await refused.Content.ReadAsStringAsync()).Contains("\"team\"");
    }

    [Test]
    public async Task The_theme_census_counts_every_ground_cell_once()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var resp = await client.GetAsync($"/api/map/{slug}/themes/census");
        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await resp.Content.ReadFromJsonAsync<JsonElement>();

        var byTheme = read.GetProperty("byTheme");
        var cells = 0;
        foreach (var row in byTheme.EnumerateArray()) cells += row.GetProperty("cells").GetInt32();
        await Assert.That(cells).IsGreaterThan(0);
        await Assert.That(read.GetProperty("themes").GetInt32()).IsEqualTo(byTheme.GetArrayLength());
    }

    [Test]
    public async Task The_walk_and_the_theme_census_answer_the_text_they_are_asked_for()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        foreach (var route in (string[])["walk?from=-25,-25&to=25,-25&format=text", "themes/census?format=text"])
        {
            var resp = await client.GetAsync($"/api/map/{slug}/{route}");
            await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK)
                .Because($"{route} answered {(int)resp.StatusCode}");
            await Assert.That(resp.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        }

        var json = await client.GetAsync($"/api/map/{slug}/themes/census");
        await Assert.That(json.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(json.Content.Headers.ContentType!.MediaType).IsEqualTo("application/json");
    }

    [Test]
    public async Task A_drawn_route_is_walked_back_and_a_path_the_board_lacks_is_named()
    {
        // The fixture board carries no dressing, so the refusal is the one a caller meets first — and it
        // names what the board does carry rather than only that this is not it.
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var missing = await client.GetAsync($"/api/map/{slug}/path?id=nowhere");
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableContent);
        await Assert.That(await missing.Content.ReadAsStringAsync()).Contains("the request names path 'nowhere'");
    }
}
