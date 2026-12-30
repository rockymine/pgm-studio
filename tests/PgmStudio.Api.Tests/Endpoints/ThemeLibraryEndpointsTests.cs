using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PgmStudio.Tests;
using PgmStudio.Contracts;
using PgmStudio.Minecraft;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>The patterns and themes of the library over HTTP: saved, listed, replaced, refused and forgotten.</summary>
[NotInParallel("api-db")]
public sealed class ThemeLibraryEndpointsTests
{
    private static JsonElement Meadow => (SampleTheme.Stone with { Surface = new Cap(new SolidMaterial(Blocks.Grass)), Rim = null }).Element.GetProperty("paint");

    private static JsonElement Json(string paint) => JsonSerializer.Deserialize<JsonElement>(paint);

    [Test]
    public async Task A_theme_is_saved_read_listed_replaced_and_forgotten()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var made = (await (await client.PostAsJsonAsync("/api/themes", new PaintSaveRequest("meadow", Meadow))).Content.ReadFromJsonAsync<PaintDetail>())!;
        var read = (await client.GetFromJsonAsync<PaintDetail>($"/api/themes/{made.Id}"))!;
        await Assert.That(read.Paint.EnumerateArray().Select(rule => rule.GetProperty("id").GetString()!)).IsEquivalentTo(new[] { "fill", "wall", "surface" });
        var listed = (await client.GetFromJsonAsync<List<PaintSummary>>("/api/themes"))!.Single();
        await Assert.That(await CardPictures.SvgAsync(client, listed.Preview)).Contains(Blocks.Hex(Blocks.Grass, 0));

        var replaced = await client.PutAsJsonAsync($"/api/themes/{made.Id}", new PaintSaveRequest("meadow at dusk", Json("[]")));
        await Assert.That(replaced.StatusCode).IsEqualTo(HttpStatusCode.OK);
        read = (await client.GetFromJsonAsync<PaintDetail>($"/api/themes/{made.Id}"))!;
        await Assert.That((read.Name, read.Paint.GetArrayLength())).IsEqualTo(("meadow at dusk", 0));

        await Assert.That((await client.DeleteAsync($"/api/themes/{made.Id}")).StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((await client.GetFromJsonAsync<List<PaintSummary>>("/api/themes"))!).IsEmpty();
        await Assert.That((await client.PutAsJsonAsync("/api/themes/9999", new PaintSaveRequest("nowhere", Meadow))).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    [Arguments("null", "paint")]
    [Arguments("\"moss\"", "paint")]
    [Arguments("[null]", "paint[0]")]
    [Arguments("""[{"id":"a","material":{"kind":"solidd","id":1}}]""", "paint[0].material")]
    [Arguments("""[{"id":"a","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","of":"road"}]}]""", "paint[0].masks[0].of")]
    public async Task A_theme_a_save_refuses_is_refused_by_its_field_on_save_and_preview(string paint, string field)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        foreach (var (route, body) in new[] { ("/api/themes", $$"""{"name":"moss","paint":{{paint}} }"""), ("/api/terrain/theme-preview", $$"""{"paint":{{paint}} }""") })
        {
            var refused = await client.PostAsync(route, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because(route);
            await Assert.That(await refused.Content.ReadAsStringAsync()).Contains($"\"field\":\"{field}").Because(route);
        }
    }

    [Test]
    public async Task A_theme_previews_before_it_is_saved()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var preview = await (await client.PostAsync("/api/terrain/theme-preview", new StringContent((SampleTheme.Stone with { Wall = new SolidMaterial(Blocks.GoldBlock) }).Json, System.Text.Encoding.UTF8, "application/json")))
            .Content.ReadFromJsonAsync<ThemePreviewDto>();
        await Assert.That(preview!.Section).Contains(Blocks.Hex(Blocks.GoldBlock, 0));
    }

    [Test]
    public async Task Styles_are_browsable_by_kind_over_http()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        await client.PostAsJsonAsync("/api/styles", new StyleSaveRequest("cobble patches", "voronoi", "{\"kind\":\"voronoi\"}"));
        await CreateStyle(client, "stone and cobble", Field(Blocks.Stone, Blocks.Cobblestone));

        await Assert.That((await client.GetFromJsonAsync<List<StyleDto>>("/api/styles"))!.Count).IsEqualTo(2);
        var voronoi = await client.GetFromJsonAsync<List<StyleDto>>("/api/styles?kind=voronoi");
        await Assert.That(voronoi!.Count).IsEqualTo(1);
        await Assert.That(voronoi[0].Name).IsEqualTo("cobble patches");
    }

    [Test]
    public async Task A_style_carries_the_picture_it_is_browsed_by()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var stack = TerrainThemeJson.Serialize(new BandedMaterial(new BandStack(
            [new Band(new SolidMaterial(Blocks.Grass), 1), new Band(new SolidMaterial(Blocks.Dirt), 2)])));
        await client.PostAsJsonAsync("/api/styles", new StyleSaveRequest("meadow top", MaterialKind.Banded, stack));

        var styles = await client.GetFromJsonAsync<List<StyleDto>>("/api/styles");
        // A stack is browsed by its section view, which is where its layers are — both blocks have to be in it.
        var card = await CardPictures.SvgAsync(client, styles![0].Preview);
        await Assert.That(card).Contains(Blocks.Hex(Blocks.Grass, 0));
        await Assert.That(card).Contains(Blocks.Hex(Blocks.Dirt, 0));
    }

    private static async Task<long> CreateStyle(HttpClient client, string name, TerrainMaterial material)
        => (await (await client.PostAsJsonAsync("/api/styles", new StyleSaveRequest(
            name, Materials.KindOf(material), TerrainThemeJson.Serialize(material))))
            .Content.ReadFromJsonAsync<StyleDto>())!.Id;

    /// <summary>A field of two blocks — the smallest thing that is a pattern rather than a block.</summary>
    private static TerrainMaterial Field(int one, int other)
        => new PlainStops(3, 2, 1, [new SolidMaterial(one), new SolidMaterial(other)]);

    [Test]
    public async Task A_single_block_is_not_saved_as_a_pattern()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        foreach (var block in new TerrainMaterial[] { new SolidMaterial(Blocks.Stone), new LaidLogMaterial(Blocks.Log, 1) })
        {
            var refused = await client.PostAsJsonAsync("/api/styles", new StyleSaveRequest(
                "one block", Materials.KindOf(block), TerrainThemeJson.Serialize(block)));
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
            var why = await refused.Content.ReadFromJsonAsync<RefusalDto>();
            await Assert.That(why!.Findings.Select(finding => finding.Rule)).Contains("LB1");
        }
        await Assert.That((await client.GetFromJsonAsync<List<StyleDto>>("/api/styles"))!.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_pattern_the_library_holds_is_not_saved_twice_and_the_refusal_names_it()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var held = await CreateStyle(client, "stone and cobble", Field(Blocks.Stone, Blocks.Cobblestone));
        var refused = await client.PostAsJsonAsync("/api/styles", new StyleSaveRequest(
            "the same again", MaterialKind.Noise, TerrainThemeJson.Serialize(Field(Blocks.Stone, Blocks.Cobblestone))));
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        var why = await refused.Content.ReadFromJsonAsync<RefusalDto>();
        await Assert.That(why!.Findings.Single().Rule).IsEqualTo("LB3");
        await Assert.That(why.Findings.Single().SubjectIds).Contains("stone and cobble");

        // Saving the pattern over itself is an edit, not a second copy.
        var renamed = await client.PutAsJsonAsync($"/api/styles/{held}", new StyleSaveRequest(
            "cobbled stone", MaterialKind.Noise, TerrainThemeJson.Serialize(Field(Blocks.Stone, Blocks.Cobblestone))));
        await Assert.That(renamed.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

}
