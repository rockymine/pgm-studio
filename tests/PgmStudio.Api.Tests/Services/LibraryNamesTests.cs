using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PgmStudio.Contracts;
using PgmStudio.Data.Theme;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>
/// <see cref="Services.LibraryNames"/> through <c>PUT /map/{slug}/source</c> — a refinement naming a library row
/// instead of copying it. What is asserted is that the board holds a copy of the row with what was stated beside
/// it laid over, that the refinement the map keeps records the row and what was copied, that a name naming no
/// single row refuses the source, and that the map's state names a row that has moved on since.
///
/// <para>Runs against the <c>pgm_studio_test</c> schema, so it runs serially with the other DB suites.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class LibraryNamesTests
{
    private const string Layout = """
        {"layers":[{"id":"ground","base_y":0,"layout":{
           "shapes":[{"id":"s1","type":"rectangle","operation":"add",
                      "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}],
           "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}]}
        """;

    private const string Source = "/api/map/weirgate/source";

    private static object Body(object refinement) => new
    {
        layout = JsonDocument.Parse(Layout).RootElement,
        intent = JsonDocument.Parse("""{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"meta":{"name":"Weirgate","authors":[],"contributors":[]}}""").RootElement,
        refinement,
    };

    [Test]
    public async Task A_theme_named_from_the_library_is_copied_into_the_board_and_its_row_recorded()
    {
        using var client = await FreshAsync();
        var (_, dunes) = await LibraryAsync(client);

        var stored = await client.PutAsJsonAsync(Source, Body(new { themes = new { heath = new { library = "weir-dunes" } } }));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var layout = await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/sketch");
        await Assert.That(FirstStop(layout.GetProperty("themes").GetProperty("heath").GetProperty("paint")[0]
            .GetProperty("material"))).IsEqualTo(12);
        await Assert.That(layout.GetProperty("themeSources").GetProperty("heath").GetInt64()).IsEqualTo(dunes)
            .Because("the Sketch tool says which row a copied theme came from");
        var kept = (await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/refinement"))
            .GetProperty("themes").GetProperty("heath");
        await Assert.That(kept.GetProperty("library").GetString()).IsEqualTo("weir-dunes")
            .Because("the map keeps the name, not the copy");
        await Assert.That(kept.GetProperty("row").GetInt64()).IsEqualTo(dunes);
        await Assert.That(kept.GetProperty("hash").GetString()).IsNotNull();
    }

    /// <summary>A copied tree named with the kind that picks its shelf arrives as the recipe it is.</summary>
    [Test]
    public async Task A_copied_tree_named_from_the_library_is_copied_as_a_recipe()
    {
        using var client = await FreshAsync();
        var filed = await client.PostAsJsonAsync("/api/tree-styles", new TreeStyleSaveRequest("weir-willow", TreeForms.Copied, null, Height: 2,
            [[0, 0, 0, 17, 0], [0, 1, 0, 18, 0]], new TreeCut("weir", 1, 2, 3, DateTime.UtcNow)));
        await Assert.That(filed.IsSuccessStatusCode).IsTrue().Because(await filed.Content.ReadAsStringAsync());

        var stored = await client.PutAsJsonAsync(Source, Body(new
        {
            dressing = new
            {
                recipes = new { willow = new { library = "weir-willow", kind = "tree" } },
                pieces = new[] { new { kind = "tree", id = "w", x = 0, z = 0, seed = 1, recipe = "willow" } },
            },
        }));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var willow = (await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/sketch")).GetProperty("dressing").GetProperty("recipes").GetProperty("willow");
        await Assert.That(willow.GetProperty("kind").GetString()).IsEqualTo("blocks");
        await Assert.That(willow.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("name").GetString()!)).IsEquivalentTo(["foot", "crown"]);
    }

    [Test]
    public async Task A_name_takes_the_rows_copy_and_a_material_inside_is_named_too()
    {
        using var client = await FreshAsync();
        await LibraryAsync(client);

        var stored = await client.PutAsJsonAsync(Source, Body(new
        {
            themes = new { heath = new { library = "weir-dunes" }, scree = new { paint = new[] { new { id = "wall", material = new { library = "weir-sand" } } } } },
        }));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var themes = (await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/sketch")).GetProperty("themes");
        await Assert.That(FirstStop(themes.GetProperty("heath").GetProperty("paint")[0].GetProperty("material"))).IsEqualTo(12)
            .Because("what was not stated beside the name is the row's");
        await Assert.That(FirstStop(themes.GetProperty("scree").GetProperty("paint")[0].GetProperty("material"))).IsEqualTo(12)
            .Because("a name inside a theme stands for a material");
    }

    [Test]
    public async Task A_name_naming_no_row_refuses_the_source_and_a_name_is_read_without_case_or_by_id()
    {
        using var client = await FreshAsync();
        var (_, dunes) = await LibraryAsync(client);

        var none = await client.PutAsJsonAsync(Source, Body(new { themes = new { heath = new { library = "weir-dunez" } } }));
        var text = await none.Content.ReadAsStringAsync();
        await Assert.That((int)none.StatusCode).IsEqualTo(422).Because(text);
        var finding = JsonDocument.Parse(text).RootElement.GetProperty("findings")[0];
        await Assert.That(finding.GetProperty("rule").GetString()).IsEqualTo("SR6");
        await Assert.That(finding.GetProperty("message").GetString()).Contains("names the library entry 'weir-dunez', which");
        // The entry it was nearest to rides as the edit that names it instead.
        var edit = finding.GetProperty("suggestions")[0];
        await Assert.That(edit.GetProperty("document").GetString()).IsEqualTo("refinement");
        await Assert.That(edit.GetProperty("path").GetString()).IsEqualTo("themes.heath.library");
        await Assert.That(edit.GetProperty("op").GetString()).IsEqualTo("set");
        await Assert.That(edit.GetProperty("value").GetString()).IsEqualTo("weir-dunes");

        foreach (var named in new object[] { "WEIR-DUNES", dunes })
        {
            var stored = await client.PutAsJsonAsync(Source, Body(new { themes = new { heath = new { library = named } } }));
            await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());
        }
    }

    [Test]
    public async Task The_state_names_a_row_that_has_moved_on_and_the_next_apply_takes_it()
    {
        using var client = await FreshAsync();
        var (_, dunes) = await LibraryAsync(client);
        var body = Body(new { themes = new { heath = new { library = "weir-dunes" } } });
        await client.PutAsJsonAsync(Source, body);
        await Assert.That((await StateAsync(client)).GetProperty("behind").GetArrayLength()).IsEqualTo(0);

        var edited = await client.PutAsJsonAsync($"/api/themes/{dunes}", Dunes("weir-dunes", 24));
        await Assert.That(edited.IsSuccessStatusCode).IsTrue().Because(await edited.Content.ReadAsStringAsync());

        var behind = (await StateAsync(client)).GetProperty("behind").EnumerateArray().Single();
        await Assert.That((behind.GetProperty("path").GetString(), behind.GetProperty("kind").GetString()))
            .IsEqualTo(("themes.heath", "theme"));
        await Assert.That(behind.GetProperty("row").GetInt64()).IsEqualTo(dunes);
        var layout = await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/sketch");
        await Assert.That(FirstStop(layout.GetProperty("themes").GetProperty("heath").GetProperty("paint")[0]
            .GetProperty("material"))).IsEqualTo(12).Because("a library edit never rebuilds a stored board");

        var again = await client.PutAsJsonAsync(Source, body);
        await Assert.That(again.IsSuccessStatusCode).IsTrue().Because(await again.Content.ReadAsStringAsync());
        var edits = (await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("edits").EnumerateArray()
            .Select(edit => (edit.GetProperty("document").GetString(), edit.GetProperty("path").GetString())).ToList();
        await Assert.That(edits).Contains(("refinement", "themes.heath.hash"));
        await Assert.That((await StateAsync(client)).GetProperty("behind").GetArrayLength()).IsEqualTo(0);
    }

    /// <summary>A name on a house piece's style is a room style: the dressing holds the shell the row composes to,
    /// with what is stated beside the name laid over it, and the piece holds its key.</summary>
    [Test]
    public async Task A_house_pieces_own_style_named_from_the_library_is_the_shell_the_row_composes_to()
    {
        using var client = await FreshAsync();
        using (var scope = ApiTestFactory.Shared.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<Services.LibrarySeed>().SeedAsync();

        var stored = await client.PutAsJsonAsync(Source, Body(JsonDocument.Parse("""
            {"roomStyles": {"spawn": {"style": {"library": "brick-roofed-stone-and-dark-oak-house"}, "paint": {"library": "brick-roofed-stone-and-dark-oak-house"}}},
             "dressing": {"pieces": [{"id": "store", "kind": "house", "seed": 1, "wings": [{"corners": [[2, 2], [9, 8]]}],
                                     "recipe": {"library": "brick-roofed-stone-and-dark-oak-house", "doorway": {"height": 4}},
                                     "paint": {"library": "brick-roofed-stone-and-dark-oak-house"}}]}}
            """).RootElement));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var layout = await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/sketch");
        var spawn = layout.GetProperty("roomStyles").GetProperty("spawn");
        var store = layout.GetProperty("dressing").GetProperty("pieces")[0];
        var dressing = layout.GetProperty("dressing");
        var shell = dressing.GetProperty("recipes").GetProperty(store.GetProperty("recipe").GetString()!).GetProperty("shell");
        var paint = dressing.GetProperty("paints").GetProperty(store.GetProperty("paint").GetString()!);
        await Assert.That(shell.GetProperty("roof").GetRawText()).IsEqualTo(spawn.GetProperty("style").GetProperty("roof").GetRawText());
        await Assert.That(paint.GetRawText()).IsEqualTo(spawn.GetProperty("paint").GetRawText());
        await Assert.That(paint.GetArrayLength()).IsGreaterThan(0);
        await Assert.That(shell.GetProperty("doorway").GetProperty("height").GetInt32()).IsEqualTo(4)
            .Because("what is stated beside the name is laid over the copy");
        var kept = (await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/refinement"))
            .GetProperty("dressing").GetProperty("pieces")[0].GetProperty("recipe");
        await Assert.That(kept.GetProperty("library").GetString()).IsEqualTo("brick-roofed-stone-and-dark-oak-house");
        await Assert.That(kept.GetProperty("row").GetInt64()).IsGreaterThan(0);
    }

    [Test]
    public async Task Houses_naming_one_row_share_a_key_that_is_not_already_taken_and_the_row_is_watched()
    {
        using var client = await FreshAsync();
        using (var scope = ApiTestFactory.Shared.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<Services.LibrarySeed>().SeedAsync();
        const string named = """
            "recipe": {"library": "brick-roofed-stone-and-dark-oak-house"}, "paint": {"library": "brick-roofed-stone-and-dark-oak-house"}
            """;

        var stored = await client.PutAsJsonAsync(Source, Body(JsonDocument.Parse($$"""
            {"dressing": {"recipes": {"building": {"kind": "house", "shell": {} } },
                          "pieces": [{"id": "one", "kind": "house", "wings": [{"corners": [[-18, 2], [-11, 8]]}], {{named}} },
                                    {"id": "two", "kind": "house", "wings": [{"corners": [[2, 2], [9, 8]]}], {{named}} }]} }
            """).RootElement));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var dressing = (await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/sketch")).GetProperty("dressing");
        var keys = dressing.GetProperty("pieces").EnumerateArray()
            .Select(piece => (piece.GetProperty("recipe").GetString()!, piece.GetProperty("paint").GetString()!)).ToList();
        await Assert.That(keys).IsEquivalentTo([("building-2", "building-2"), ("building-2", "building-2")]);
        await Assert.That(dressing.GetProperty("recipes").EnumerateObject().Count()).IsEqualTo(2);
        await Assert.That((await StateAsync(client)).GetProperty("behind").GetArrayLength()).IsEqualTo(0);

        var row = (await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/refinement"))
            .GetProperty("dressing").GetProperty("pieces")[0].GetProperty("recipe").GetProperty("row").GetInt64();
        using (var scope = ApiTestFactory.Shared.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<HouseStore>().DeleteStyleAsync(row);

        var behind = (await StateAsync(client)).GetProperty("behind").EnumerateArray()
            .Select(one => one.GetProperty("path").GetString()).ToList();
        await Assert.That(behind).Contains("dressing.pieces[0].recipe").And.Contains("dressing.pieces[1].recipe");
    }

    /// <summary><b>A room style stated as a piece style is refused at its path.</b> A room style states the shell's own
    /// fields beside its name; the <c>{library, kind: house, shell}</c> a <c>dressing.recipes</c> recipe takes, stated
    /// under <c>roomStyles</c>, would lay two keys over the shell that nothing reads and build the bare row.</summary>
    [Test]
    public async Task A_room_style_stated_as_a_piece_style_is_refused_at_its_path()
    {
        using var client = await FreshAsync();
        using (var scope = ApiTestFactory.Shared.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<Services.LibrarySeed>().SeedAsync();

        var refused = await client.PutAsJsonAsync(Source, Body(JsonDocument.Parse("""
            {"roomStyles": {"spawn": {"style": {"library": "brick-roofed-stone-and-dark-oak-house", "kind": "house",
                                                "shell": {"doorway": {"height": 4}}}}}}
            """).RootElement));
        var text = await refused.Content.ReadAsStringAsync();
        await Assert.That((int)refused.StatusCode).IsEqualTo(400).Because(text);
        var finding = JsonDocument.Parse(text).RootElement.GetProperty("findings")[0];
        await Assert.That(finding.GetProperty("rule").GetString()).IsEqualTo("RQ1");
        await Assert.That(finding.GetProperty("field").GetString()).IsEqualTo("refinement.roomStyles.spawn.style.kind");

        var stated = await client.PutAsJsonAsync(Source, Body(JsonDocument.Parse("""
            {"roomStyles": {"spawn": {"style": {"library": "brick-roofed-stone-and-dark-oak-house", "doorway": {"height": 4}}}}}
            """).RootElement));
        await Assert.That(stated.IsSuccessStatusCode).IsTrue().Because(await stated.Content.ReadAsStringAsync());
        var spawn = (await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/sketch"))
            .GetProperty("roomStyles").GetProperty("spawn").GetProperty("style");
        await Assert.That(spawn.GetProperty("doorway").GetProperty("height").GetInt32()).IsEqualTo(4)
            .Because("the shell's own fields beside the name are laid over the copy");
    }

    /// <summary>A pattern, <c>weir-sand</c> — sand mottled with red sand — and a theme, <c>weir-dunes</c>, surfacing
    /// with it. The studio seeds a library of its own, so the names are ones it does not seed.</summary>
    private static async Task<(long Sand, long Dunes)> LibraryAsync(HttpClient client)
    {
        var sand = await client.PostAsJsonAsync("/api/styles",
            new { name = "weir-sand", kind = "noise", @params = Field(12) });
        await Assert.That(sand.IsSuccessStatusCode).IsTrue().Because(await sand.Content.ReadAsStringAsync());
        var sandId = (await sand.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        return (sandId, await ThemeAsync(client, "weir-dunes", 12));
    }

    private static object Dunes(string name, int block) =>
        new { name, paint = new[] { new { id = "surface", material = JsonDocument.Parse(Field(block)).RootElement, masks = new[] { new { kind = "depth", to = 1 } } } } };

    private static async Task<long> ThemeAsync(HttpClient client, string name, int block)
    {
        var theme = await client.PostAsJsonAsync("/api/themes", Dunes(name, block));
        await Assert.That(theme.IsSuccessStatusCode).IsTrue().Because(await theme.Content.ReadAsStringAsync());
        return (await theme.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
    }

    /// <summary>A field of one block mottled with its own second variant.</summary>
    private static string Field(int block) =>
        $$"""{"kind":"noise","seed":5,"scale":2,"octaves":1,"stops":[{"kind":"solid","id":{{block}},"data":0},{"kind":"solid","id":{{block}},"data":1}],"rise":3}""";

    /// <summary>The block a copied field lays first.</summary>
    private static int FirstStop(JsonElement material) =>
        material.GetProperty("stops")[0].GetProperty("id").GetInt32();

    private static Task<JsonElement> StateAsync(HttpClient client) =>
        client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/state");

    private static async Task<HttpClient> FreshAsync()
    {
        await ApiTestFactory.ResetSchemaAsync();
        return ApiTestFactory.Shared.CreateClient();
    }
}
