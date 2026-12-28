using PgmStudio.Build.Place;
using PgmStudio.Vocabulary;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PgmStudio.Api.Services;
using PgmStudio.Build.Brushes;
using PgmStudio.Minecraft;
using PgmStudio.Build.Reading;
using PgmStudio.Build;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The dressing stage's preview half: what a piece looks like, asserted by what it <em>placed</em>
/// rather than by the bytes it drew. <see cref="PgmStudio.Export.Tests.DressingScopeTests"/> is the sibling
/// for what an author placed, what the pass must leave bare, and how the map is mirrored.
/// </summary>
[NotInParallel("api-db")]
public sealed class DressingPreviewTests
{
    // A theme whose surface is grass — what flora needs underfoot to place at all, since the built-in default
    // paints nothing organic.
    private static readonly SampleTheme Grassed = SampleTheme.Stone with
    {
        Surface = new Cap(new SolidMaterial(Blocks.Grass), 1),
    };

    [Test]
    public async Task A_picture_can_be_asked_for_larger_and_a_bad_scale_costs_only_the_size()
    {
        // The same view at more pixels, so what a preview chose to show is what a caller gets more of — a
        // house section is 72x108 unasked, which is not a picture a roof idiom can be read off. A scale is
        // how the answer is looked at rather than part of the question, so one outside the range clamps and
        // one that is not a number falls back: a bad scale costs a bigger picture, never the picture.
        using var client = ApiTestFactory.Shared.CreateClient();
        async Task<(int Width, int Height)> SizeAsync(string query)
        {
            var resp = await client.PostAsync($"/api/terrain/material-preview?format=png&view=plan{query}",
                new StringContent("""{"kind":"solid","id":1,"data":0}""",
                    System.Text.Encoding.UTF8, "application/json"));
            await Assert.That(resp.StatusCode).IsEqualTo(System.Net.HttpStatusCode.OK);
            var png = await resp.Content.ReadAsByteArrayAsync();
            // IHDR's width and height, big-endian, at the fixed offset every PNG puts them
            return (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)),
                    System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
        }

        var (width, height) = await SizeAsync("");
        await Assert.That(await SizeAsync("&scale=4")).IsEqualTo((width * 4, height * 4));
        // past the ceiling, and not a number at all
        await Assert.That(await SizeAsync("&scale=99")).IsEqualTo((width * 8, height * 8));
        await Assert.That(await SizeAsync("&scale=nope")).IsEqualTo((width, height));
    }

    [Test]
    public async Task A_view_the_preview_does_not_draw_is_refused_by_naming_the_ones_it_does()
    {
        // The names in the sentence are the array the schema publishes as the view enum, so a caller reading
        // the document and a caller reading a refusal are told the same set.
        using var client = ApiTestFactory.Shared.CreateClient();
        var resp = await client.PostAsync("/api/terrain/theme-preview?format=png&view=elevation",
            new StringContent("""{"paint":[]}""", System.Text.Encoding.UTF8, "application/json"));

        await Assert.That(resp.StatusCode).IsEqualTo(System.Net.HttpStatusCode.BadRequest);
        var body = await resp.Content.ReadAsStringAsync();
        foreach (var view in PgmStudio.Api.Services.StylePreview.ThemePngViews)
            await Assert.That(body).Contains(view);
    }

    [Test]
    public async Task A_material_preview_can_be_asked_for_as_a_png()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var resp = await client.PostAsync("/api/terrain/material-preview?format=png&view=section",
            new StringContent("""{"kind":"solid","id":1,"data":0}""", System.Text.Encoding.UTF8, "application/json"));

        await Assert.That(resp.StatusCode).IsEqualTo(System.Net.HttpStatusCode.OK);
        await Assert.That(resp.Content.Headers.ContentType!.MediaType).IsEqualTo("image/png");
        var bytes = await resp.Content.ReadAsByteArrayAsync();
        await Assert.That(bytes.Take(4)).IsEquivalentTo(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' });
    }

    [Test]
    public async Task A_piece_is_re_centred_on_the_sample_so_a_card_shows_it_wherever_it_was_placed()
    {
        // A tree placed at (900, -400) on a real map must still be the thing in the middle of its own card.
        TreePiece Oak(int x, int z) => new() { X = x, Z = z, Seed = 5, Style = new TreeStyle { Species = "oak" } };

        await Assert.That(Blocked(Oak(900, -400))).IsEqualTo(Blocked(Oak(0, 0)));
    }

    [Test]
    public async Task A_piece_resting_on_a_named_layer_is_still_drawn_on_the_sample()
    {
        // Every piece placed on the canvas names the storey it rests on; the sample patch has one ground and no
        // storeys, so the preview of a placed tree must not strand it on a layer the patch lacks.
        TreePiece Oak(string? layer) => new() { X = 4, Z = 23, Seed = 5, Layer = layer, Style = new TreeStyle { Species = "oak" } };

        await Assert.That(Blocked(Oak("ground"))).IsEqualTo(Blocked(Oak(null)));
    }

    [Test]
    public async Task A_picture_is_taken_over_what_stands_so_a_boulder_is_boxed_lower_than_a_tree()
    {
        var boulder = DressingPreview.Standing(new BoulderPiece { Seed = 3, Style = new BoulderStyle { Size = 3 } }, SampleTheme.Stone.Paint);
        var tree = DressingPreview.Standing(new TreePiece { Seed = 5, Style = new TreeStyle { Species = "spruce", Height = 24 } }, SampleTheme.Stone.Paint);

        await Assert.That(tree.Box.Height).IsGreaterThan(boulder.Box.Height);
    }

    private static string Blocked(PlacedPiece piece)
    {
        var (world, box) = DressingPreview.Standing(piece, SampleTheme.Stone.Paint);
        return string.Join(',', box.Blocks().Select(at => world.GetBlock(at.X, at.Y, at.Z)));
    }

    [Test]
    public async Task A_species_is_a_silhouette_and_not_a_colour()
    {
        // The inverse claim, and the reason the two pickers are two pickers: the species cards must differ in
        // shape, or six of them are one tree wearing six palettes.
        var species = DressingPreview.SpeciesCards(PictureSprites.Flat);

        await Assert.That(species.Select(card => card.Svg).Distinct().Count())
            .IsGreaterThan(4);
    }

    [Test]
    public async Task Every_picker_offers_exactly_what_the_pass_can_build()
    {
        // The cards are the real algorithm at card size, so a picker can never promise a look the export does
        // not produce — which is only true if every option actually draws something.
        var forms = DressingPreview.BoulderFormCards(new BoulderPiece { Seed = 3, Style = new BoulderStyle { Size = 3 } }, PictureSprites.Flat);
        var species = DressingPreview.SpeciesCards(PictureSprites.Flat);

        await Assert.That(forms.Select(card => card.Key)).IsEquivalentTo(PgmStudio.Vocabulary.BoulderForms.All);
        await Assert.That(species.Select(card => card.Key)).IsEquivalentTo(PlantPalette.Species.Select(row => row.Name));

        foreach (var card in forms.Concat(species))
        {
            await Assert.That(card.Svg).Contains("<img");
            await Assert.That(card.Label).IsNotEmpty();
        }
    }

    // ── what the pass places, and where a thing may stand ──────────────────────────────────────────

    private const string Board = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"a","type":"rectangle","operation":"add","min_x":-60,"max_x":60,"min_z":-60,"max_z":60,"height":10}],
          "groups":[{"id":"i1","name":"Ground","mirrors":false,"shapeIds":["a"]}]} }],
         "paint":[{"id":"p1","label":"path","outline":{"type":"polyline","vertices":[[-40,0],[40,0]],"radius":2},
                   "material":{"kind":"solid","id":13}}]}
        """;

    private static async Task<string> MapAsync(HttpClient client)
    {
        var create = await client.PostAsJsonAsync("/api/sketch", new { name = $"TS81 {Guid.NewGuid():N}", mode = "none" });
        return (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;
    }

    private static Task<HttpResponseMessage> PostDressingAsync(HttpClient client, string slug, string query = "") =>
        client.PostAsync($"/api/map/{slug}/sketch/dressing{query}",
            new StringContent(Board, Encoding.UTF8, "application/json"));

    [Test]
    public async Task A_piece_the_pass_cannot_seat_is_a_decline_among_the_warnings()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await MapAsync(client);
        var board = Board.Replace("\"paint\":[", """
            "dressing":{"recipes":{"rock":{"kind":"boulder","form":"round","size":4}},
              "pieces":[{"kind":"boulder","id":"off","x":90,"z":90,"recipe":"rock"}]},
            "paint":[
            """, StringComparison.Ordinal);

        var resp = await client.PostAsync($"/api/map/{slug}/sketch/dressing", new StringContent(board, Encoding.UTF8, "application/json"));
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(resp.IsSuccessStatusCode).IsTrue().Because(body.ToString());
        await Assert.That(body.GetProperty("warnings").EnumerateArray().Any(finding =>
            finding.GetProperty("severity").GetString() == "decline" && finding.GetProperty("subjects")[0].GetString() == "off")).IsTrue().Because(body.GetProperty("warnings").ToString());
        await Assert.That(resp.Headers.Contains("Pgm-Warnings")).IsTrue();
    }

    [Test]
    public async Task Format_text_answers_one_row_for_each_piece_and_the_tally()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await MapAsync(client);

        var resp = await PostDressingAsync(client, slug, "?format=text");
        await Assert.That(resp.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");

        var text = await resp.Content.ReadAsStringAsync();
        await Assert.That(text).StartsWith("path p1  image 0");
        await Assert.That(text).Contains("placed 1, declined 0");
    }

    private static Task<HttpResponseMessage> PostPlacementAsync(HttpClient client, string slug, string query) =>
        client.PostAsync($"/api/map/{slug}/sketch/placement{query}",
            new StringContent(Board, Encoding.UTF8, "application/json"));

    private static async Task<JsonElement> PlacedAsync(HttpClient client, string slug, string query)
    {
        var resp = await PostPlacementAsync(client, slug, query);
        await Assert.That(resp.IsSuccessStatusCode).IsTrue().Because(await resp.Content.ReadAsStringAsync());
        return await resp.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static char At(JsonElement answer, int x, int z)
    {
        var bounds = answer.GetProperty("bounds");
        int minX = (int)bounds.GetProperty("min_x").GetDouble(), minZ = (int)bounds.GetProperty("min_z").GetDouble();
        return answer.GetProperty("rows")[z - minZ].GetString()![x - minX];
    }

    private static string? RuleAt(JsonElement answer, int x, int z)
    {
        var mark = At(answer, x, z);
        return mark == '.' ? null : answer.GetProperty("lines").EnumerateArray()
            .Single(line => line.GetProperty("letter").GetString() == mark.ToString()).GetProperty("rule").GetString();
    }

    [Test]
    public async Task The_question_says_where_a_kind_may_stand_and_which_rule_refuses_the_rest()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await MapAsync(client);

        var boulders = await PlacedAsync(client, slug, "?for=boulder&width=3");
        await Assert.That(boulders.GetProperty("kind").GetString()).IsEqualTo("boulder");
        await Assert.That(boulders.GetProperty("stands").GetInt32()).IsGreaterThan(0);
        await Assert.That(RuleAt(boulders, -1, -1)).IsNull().Because("a boulder may stand on the road");

        var trees = await PlacedAsync(client, slug, "?for=tree");
        await Assert.That(RuleAt(trees, -1, -1)).IsEqualTo("piece back from road");
        var road = trees.GetProperty("lines").EnumerateArray().Single(line => line.GetProperty("rule").GetString() == "piece back from road");
        await Assert.That(road.GetProperty("lines").EnumerateArray().Select(line => line.GetProperty("id").GetString()!)).Contains("piece back from road");
    }

    [Test]
    public async Task A_tree_stands_nowhere_on_a_board_with_no_soil_painted_on_it()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await MapAsync(client);

        var trees = await PlacedAsync(client, slug, "?for=tree");

        await Assert.That(trees.GetProperty("stands").GetInt32()).IsEqualTo(0);
        await Assert.That(RuleAt(trees, 0, 40)).IsEqualTo("tree on soil");
    }

    [Test]
    public async Task A_goals_marker_refuses_the_columns_round_its_anchor()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await MapAsync(client);

        var intent = await client.PutAsync($"/api/map/{slug}/intent", new StringContent("""
            {"destroyables":[{"owner":"red","name":"reds monument","style":"pillar-1","materials":"obsidian",
                              "anchor":{"x":30,"y":8,"z":30}}]}
            """, Encoding.UTF8, "application/json"));
        await Assert.That(intent.IsSuccessStatusCode).IsTrue().Because(await intent.Content.ReadAsStringAsync());

        await Assert.That(RuleAt(await PlacedAsync(client, slug, "?for=boulder"), 36, 30)).IsEqualTo("piece off goal marker");
    }

    [Test]
    public async Task A_footprint_wider_than_the_gap_it_is_asked_about_stands_in_fewer_columns()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await MapAsync(client);

        var one = await PlacedAsync(client, slug, "?for=house&width=1");
        var wide = await PlacedAsync(client, slug, "?for=house&width=20");

        await Assert.That(wide.GetProperty("stands").GetInt32()).IsLessThan(one.GetProperty("stands").GetInt32());
    }

    [Test]
    public async Task The_question_answers_text_and_refuses_a_word_that_names_nothing()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await MapAsync(client);

        var text = await PostPlacementAsync(client, slug, "?for=boulder&format=text");
        await Assert.That(text.Content.Headers.ContentType!.MediaType).IsEqualTo("text/plain");
        var body = await text.Content.ReadAsStringAsync();
        await Assert.That(body).StartsWith("PLACEMENT  boulder (boulder), footprint 1x1, 6 courses over the ground");
        await Assert.That(body).Contains("KEY  . it may stand");

        var nonsense = await PostPlacementAsync(client, slug, "?for=obelisk");
        await Assert.That((int)nonsense.StatusCode).IsEqualTo(422);
        await Assert.That(await nonsense.Content.ReadAsStringAsync()).Contains("boulder");
        await Assert.That((int)(await PostPlacementAsync(client, slug, "")).StatusCode).IsEqualTo(422);
    }

}
