using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Contracts;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>The routes of the library's houses: a form and a paint each save, read back, list with a card and draw.</summary>
[NotInParallel("api-db")]
public sealed class HouseLibraryEndpointsTests
{
    private const string Brick = """[{"id":"wall","material":{"kind":"solid","id":45},"masks":[{"kind":"blocks","parts":["wall"]}]}]""";

    private static readonly HouseStyle Hut = new() { Storeys = [new Storey { Clear = 4 }], Roof = new RoofStyle { Form = RoofForm.Hip, Pitch = 2 } };

    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);

    private static HouseStyleSaveRequest Form(string name, HouseStyle? style = null) => new(name, Json(HouseStyleJson.Serialize(style ?? Hut)));

    private static async Task<HttpClient> FreshAsync()
    {
        await ApiTestFactory.ResetSchemaAsync();
        return ApiTestFactory.Shared.CreateClient();
    }

    private static async Task<T> SavedAsync<T>(HttpClient client, string route, object request)
    {
        var answer = await client.PostAsJsonAsync($"/api/{route}", request);
        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await answer.Content.ReadAsStringAsync());
        return (await answer.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<TurnablePreviewDto> PreviewAsync(HttpClient client, HouseStyle? style = null, string? paint = null, string query = "") =>
        await SavedAsync<TurnablePreviewDto>(client, $"house-styles/preview{query}",
            new HousePreviewRequest(style is null ? null : Json(HouseStyleJson.Serialize(style)), paint is null ? null : Json(paint)));

    private static (int Low, int High, int Runs) Extent(WorldColumnsDto columns)
    {
        int low = int.MaxValue, high = int.MinValue, runs = 0;
        for (var at = 0; at < columns.Cols.Count;)
        {
            var count = columns.Cols[at + 2];
            at += 3;
            for (var run = 0; run < count; run++, at += 4, runs++)
                (high, low) = (Math.Max(high, columns.Cols[at]), Math.Min(low, columns.Cols[at + 1]));
        }
        return (low, high, runs);
    }

    [Test]
    public async Task A_form_saved_and_saved_again_from_what_was_read_loses_nothing()
    {
        using var client = await FreshAsync();
        var style = Hut with
        {
            Foundation = new Foundation { Depth = 3 },
            Storeys = [new Storey { Clear = 4, Bays = 5, Head = true, Windows = new WindowStyle { Form = WindowForm.StairLattice, Spacing = 4 } }, new Storey { Clear = 3, Border = 2, Inlay = 3 }],
            Roof = new RoofStyle { Form = RoofForm.Gable, Laid = RoofLaid.Stairs, Overhang = 2, RidgeCap = true, GableWindows = new WindowStyle { Form = WindowForm.Open, Width = 1 } },
            Porch = new PorchStyle { Depth = 2, Inset = 1, Edge = Side.West, Rail = false },
            Front = Side.East, Beams = 2,
            Doorway = new Doorway { Door = DoorMaterial.OakDoor, Width = 3, Height = 3, Head = new DoorHeadStyle { Form = DoorHeadForm.Arched } },
        };

        var saved = await SavedAsync<HouseStyleDetail>(client, "house-styles", Form("stone-house", style));
        var read = (await client.GetFromJsonAsync<HouseStyleDetail>($"/api/house-styles/{saved.Id}"))!;
        await Assert.That((await client.PutAsJsonAsync($"/api/house-styles/{saved.Id}", read)).StatusCode).IsEqualTo(HttpStatusCode.OK);
        var after = (await client.GetFromJsonAsync<HouseStyleDetail>($"/api/house-styles/{saved.Id}"))!;

        await Assert.That(HouseStyleJson.Serialize(HouseStyleJson.Deserialize(after.Style.GetRawText()))).IsEqualTo(HouseStyleJson.Serialize(style));
        await Assert.That((after.Name, after.Footprint, after.Seeded)).IsEqualTo(("stone-house", HouseFootprints.Default, false));
    }

    [Test]
    public async Task A_paint_reads_back_with_what_each_rule_paints_and_lists_with_a_picture()
    {
        using var client = await FreshAsync();

        var saved = await SavedAsync<HousePaintDetail>(client, "house-paints", new HousePaintSaveRequest("red brick", Json(Brick)));
        var read = (await client.GetFromJsonAsync<HousePaintDetail>($"/api/house-paints/{saved.Id}"))!;
        var listed = (await client.GetFromJsonAsync<List<HousePaintSummary>>("/api/house-paints"))!.Single();

        await Assert.That(read.Paint[0].GetProperty("material").GetProperty("id").GetInt32()).IsEqualTo(45);
        await Assert.That(string.Join("|", read.Paints)).IsEqualTo("house: wall");
        await Assert.That((await client.GetAsync(CardPictures.RouteOf(listed.Preview))).Content.Headers.ContentType!.MediaType).IsEqualTo("image/png");
    }

    [Test]
    public async Task The_card_of_a_paint_is_drawn_on_the_form_of_its_name()
    {
        using var client = await FreshAsync();
        async Task<string> CardAsync() => (await client.GetFromJsonAsync<List<HousePaintSummary>>("/api/house-paints"))!.Single().Preview;
        await SavedAsync<HousePaintDetail>(client, "house-paints", new HousePaintSaveRequest("stone-hut", Json(Brick)));
        var onSample = await CardAsync();

        await SavedAsync<HouseStyleDetail>(client, "house-styles", Form("Stone-hut"));

        await Assert.That(await CardAsync()).IsNotEqualTo(onSample);
    }

    [Test]
    public async Task The_card_of_a_form_follows_the_footprint_its_row_states()
    {
        using var client = await FreshAsync();
        async Task<string> CardAsync() => (await client.GetFromJsonAsync<List<HouseStyleSummary>>("/api/house-styles"))!.Single().Preview;
        var saved = await SavedAsync<HouseStyleDetail>(client, "house-styles", Form("stone-hut"));
        var square = await CardAsync();

        await client.PutAsJsonAsync($"/api/house-styles/{saved.Id}", Form("stone-hut") with { Footprint = HouseFootprints.Long });

        await Assert.That(await CardAsync()).IsNotEqualTo(square);
    }

    [Test]
    public async Task A_preview_draws_the_form_in_oak_and_the_paint_over_it()
    {
        using var client = await FreshAsync();
        var (brick, oak) = (Blocks.Hex(Blocks.Bricks, 0), Blocks.Hex(Blocks.Planks, 0));

        var bare = await PreviewAsync(client, Hut);
        var painted = await PreviewAsync(client, Hut, Brick);

        await Assert.That(bare.Columns.Palette).Contains(oak);
        await Assert.That(bare.Columns.Palette).DoesNotContain(brick);
        await Assert.That(painted.Columns.Palette).Contains(brick);
        await Assert.That(Extent(painted.Columns).High).IsEqualTo(Extent(bare.Columns).High);
        await Assert.That((await PreviewAsync(client, null, Brick)).Columns.Palette).Contains(brick);
    }

    [Test]
    public async Task The_part_a_preview_names_cuts_the_house()
    {
        using var client = await FreshAsync();

        var whole = Extent((await PreviewAsync(client, Hut)).Columns);
        var roof = Extent((await PreviewAsync(client, Hut, query: $"?part={RoomParts.Roof}")).Columns);
        var floor = Extent((await PreviewAsync(client, Hut, query: $"?part={RoomParts.Floor}")).Columns);

        await Assert.That(roof.Low).IsGreaterThan(floor.High);
        await Assert.That((floor.Low, roof.High)).IsEqualTo((whole.Low, whole.High));
    }

    [Test]
    public async Task Every_door_offered_is_one_an_attacker_can_pass()
    {
        using var client = await FreshAsync();

        var doors = await client.GetFromJsonAsync<List<DoorOptionDto>>("/api/house-styles/doors") ?? [];

        await Assert.That(doors.Select(door => door.Slug)).IsEquivalentTo(new[] { "air", "web", "stained-glass", "stained-glass-pane", "oak-door" });
        foreach (var door in doors)
        {
            await Assert.That(DoorMaterials.TryParse(door.Slug, out var material)).IsTrue();
            await Assert.That(material == DoorMaterial.Air || DoorMaterials.Of(material) is { Opens: true } or { FilterId: not null }).IsTrue();
        }
    }

    [Test]
    public async Task A_form_named_for_a_place_is_a_complaint_and_the_words_are_served()
    {
        using var client = await FreshAsync();

        var saved = await SavedAsync<JsonElement>(client, "house-styles", Form("showcase-hall"));
        var words = (await client.GetFromJsonAsync<HouseNameWordsDto>("/api/house-styles/name-words"))!;

        await Assert.That(saved.GetProperty("warnings").EnumerateArray().Select(finding => finding.GetProperty("rule").GetString()!)).IsEquivalentTo([HouseStyleRules.LibraryName]);
        await Assert.That(words.Buildings).Contains("hall");
        await Assert.That(words.Describing).DoesNotContain("showcase");
    }

    [Test]
    [Arguments("house-styles")]
    [Arguments("house-paints")]
    public async Task An_unknown_row_is_a_404_and_a_name_twice_a_409(string route)
    {
        using var client = await FreshAsync();
        object request = route == "house-styles" ? Form("stone-hut") : new HousePaintSaveRequest("stone-hut", Json(Brick));
        await SavedAsync<JsonElement>(client, route, request);

        await Assert.That((await client.GetAsync($"/api/{route}/404")).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        object other = route == "house-styles" ? Form("wood-hut") : new HousePaintSaveRequest("wood", Json(Brick));
        await Assert.That((await client.PutAsJsonAsync($"/api/{route}/404", other)).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That((await client.PostAsJsonAsync($"/api/{route}", request)).StatusCode).IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    [Arguments("[null]", "paint[0]")]
    [Arguments("\"moss\"", "paint")]
    [Arguments("null", "paint")]
    [Arguments("2.5", "paint")]
    [Arguments("""[{"id":"steep","material":{"kind":"solid","id":48},"masks":[{"kind":"slope","from":1}]}]""", "paint[0]")]
    public async Task A_paint_a_save_refuses_is_refused_by_its_field(string paint, string field)
    {
        using var client = await FreshAsync();

        var saved = await client.PostAsync("/api/house-paints", new StringContent($$"""{"name":"moss","paint":{{paint}}}""", System.Text.Encoding.UTF8, "application/json"));

        await Assert.That(saved.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await saved.Content.ReadAsStringAsync()).Contains($"\"field\":\"{field}");
        if (paint is not "null")
            await Assert.That((await client.PostAsJsonAsync("/api/house-styles/preview", new HousePreviewRequest(Paint: Json(paint)))).StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    [Arguments("null", "style")]
    [Arguments("\"hut\"", "style")]
    [Arguments("""{"storeys":[]}""", "style.storeys")]
    [Arguments("""{"storeys":[null]}""", "style.storeys[0]")]
    [Arguments("""{"beams":null}""", "style.beams")]
    [Arguments("""{"beams":2.5}""", "style.beams")]
    [Arguments("""{"roof":{"form":"onion"}}""", "style.roof.form")]
    public async Task A_form_that_cannot_be_read_is_refused_by_its_field(string style, string field)
    {
        using var client = await FreshAsync();

        var saved = await client.PostAsync("/api/house-styles", new StringContent($$"""{"name":"stone-hut","style":{{style}}}""", System.Text.Encoding.UTF8, "application/json"));

        await Assert.That(saved.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await saved.Content.ReadAsStringAsync()).Contains($"\"field\":\"{field}\"");
    }
}
