using PgmStudio.Export;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PgmStudio.Api.Services;
using PgmStudio.Build.Reading;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The house-style gate, asked on every road a layout can be stored through.
///
/// <para><b>The invariant is the road, not the rule.</b> <c>HouseStyleValidation</c> has its own tests; what
/// this holds is that a board cannot reach the world without passing them, whichever way it was authored — the
/// plain PUT a person uses, and the one-call load a headless author stores through. A rule wired to one of the
/// two is a rule half the maps never meet.</para>
///
/// <para>Runs against the <c>pgm_studio_test</c> schema, so it runs serially with the other DB suites.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class MaterialCheckTests
{
    /// <summary>A board whose wool room has a door head of planks — which <c>HS1</c> refuses, since a door head is
    /// a stair.</summary>
    private const string PlankHead = """
        {"layers":[{"base_y":0,"layout":{
           "shapes":[{"id":"s1","type":"rectangle","operation":"add",
                      "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}],
           "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}],
         "roomStyles":{"wool":{"doorway":{"head":{"form":"arched","block":5}}}}}
        """;

    /// <summary>The same fault on a placed building instead of a bound shell. A prop carries its shell as a
    /// snapshot, so this style is the one the export would stamp.</summary>
    private const string PlankHeadProp = """
        {"layers":[{"base_y":0,"layout":{
           "shapes":[{"id":"s1","type":"rectangle","operation":"add",
                      "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}],
           "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}],
         "dressing":{"props":[{"kind":"house","id":"byre","wings":[{"corners":[[0,0],[6,6]]}],
                               "style":{"doorway":{"head":{"form":"arched","block":5}}}}]}}
        """;

    private const string Clean = """
        {"layers":[{"base_y":0,"layout":{
           "shapes":[{"id":"s1","type":"rectangle","operation":"add",
                      "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}],
           "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}]}
        """;

    private static StringContent Body(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<string> RefusedAsync(HttpResponseMessage resp)
    {
        await Assert.That((int)resp.StatusCode).IsEqualTo(400).Because(await resp.Content.ReadAsStringAsync());
        var refusal = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return refusal.GetProperty("findings")[0].GetProperty("rule").GetString()!;
    }

    [Test]
    public async Task Every_road_to_a_stored_layout_asks_the_same_gate()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        await client.PostAsJsonAsync("/api/sketch", new { name = "Gate", slug = "gate" });

        // 1 · the plain PUT — the road a person takes
        await Assert.That(await RefusedAsync(
            await client.PutAsync("/api/map/gate/sketch", Body(PlankHead)))).IsEqualTo("HS1");

        // 2 · the source — the road a headless author stores a whole map through
        var loaded = await client.PutAsJsonAsync("/api/map/gate-two/source", new
        {
            layout = JsonDocument.Parse(PlankHead).RootElement,
            intent = JsonDocument.Parse("""{"meta":{"name":"Gate Two"}}""").RootElement,
            name = "Gate Two",
        });
        await Assert.That(await RefusedAsync(loaded)).IsEqualTo("HS1");

        // and the map it would have made is not there
        var maps = await client.GetFromJsonAsync<JsonElement>("/api/maps");
        await Assert.That(maps.EnumerateArray().Any(m => m.GetProperty("slug").GetString() == "gate-two")).IsFalse();
    }

    /// <summary>A placed building's shell is a house style and is read as one. Nothing else opens it:
    /// <c>HouseProp.Check</c> reads wings and joints and never the style it carries.</summary>
    [Test]
    public async Task A_placed_buildings_own_shell_is_checked_too()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        await client.PostAsJsonAsync("/api/sketch", new { name = "Dressed", slug = "dressed" });

        var resp = await client.PutAsync("/api/map/dressed/sketch", Body(PlankHeadProp));
        await Assert.That(await RefusedAsync(resp)).IsEqualTo("HS1");

        var refusal = await (await client.PutAsync("/api/map/dressed/sketch", Body(PlankHeadProp)))
            .Content.ReadFromJsonAsync<JsonElement>();
        var finding = refusal.GetProperty("findings")[0];
        // the prop is named, since a board carries many and "doorway" alone does not say which
        await Assert.That(finding.GetProperty("field").GetString()).Contains("dressing.props[0].style");
        await Assert.That(finding.GetProperty("subjects")[0].GetString()).IsEqualTo("byre");
    }

    /// <summary>Beams stated as null, where the style is bound. On a building's recipe the dressing reader
    /// refuses it (<c>DR-DOC</c>); on a bound room style the export would otherwise fall back to the built-in
    /// shell, so the gate refuses it as unreadable (<c>RQ1</c>). Both name the path, and the gate's finding
    /// proposes the block of -1 that says "no beams" as an edit.</summary>
    [Test]
    [Arguments("""
        {"layers":[{"base_y":0,"layout":{"shapes":[{"id":"s1","type":"rectangle","operation":"add",
           "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}]}}],
         "dressing":{"props":[{"kind":"house","id":"byre","wings":[{"corners":[[0,0],[6,6]]}],"style":"bothy"}],
                     "styles":{"bothy":{"kind":"house","shell":{"beams":null}}}}}
        """, "DR-DOC", "shell.beams")]
    [Arguments("""
        {"layers":[{"base_y":0,"layout":{"shapes":[{"id":"s1","type":"rectangle","operation":"add",
           "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}]}}],
         "roomStyles":{"wool":{"beams":null}}}
        """, "RQ1", "roomStyles.wool.beams")]
    public async Task Beams_stated_as_null_are_refused_where_the_style_is_bound(
        string layout, string rule, string field)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        await client.PostAsJsonAsync("/api/sketch", new { name = "Beams", slug = "beams" });

        var resp = await client.PutAsync("/api/map/beams/sketch", Body(layout));
        var text = await resp.Content.ReadAsStringAsync();
        await Assert.That((int)resp.StatusCode).IsEqualTo(400).Because(text);
        var finding = JsonDocument.Parse(text).RootElement.GetProperty("findings")[0];
        await Assert.That(finding.GetProperty("rule").GetString()).IsEqualTo(rule);
        await Assert.That(finding.GetProperty("field").GetString()).IsEqualTo(field);
        await Assert.That(finding.GetProperty("message").GetString()).EndsWith("is stated as null");
        if (rule == "RQ1")
            await Assert.That(finding.GetProperty("suggestions")[0].GetProperty("value").GetRawText()).IsEqualTo("{\"block\":-1}");
    }

    /// <summary>A style in the shape it had when its floor, ceiling and wall were each one block, where the style
    /// is bound: a part holding a material instead of its courses is refused by its path, on a building's recipe
    /// (<c>DR-DOC</c>) and on a bound room style (<c>RQ1</c>), where it was answered with a 500.</summary>
    [Test]
    [Arguments("""
        {"layers":[{"base_y":0,"layout":{"shapes":[{"id":"s1","type":"rectangle","operation":"add",
           "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}]}}],
         "dressing":{"props":[{"kind":"house","id":"byre","wings":[{"corners":[[0,0],[6,6]]}],"style":"bothy"}],
                     "styles":{"bothy":{"kind":"house","shell":{"wall":{"kind":"solid","id":4}}}}}}
        """, "DR-DOC", "shell.wall")]
    [Arguments("""
        {"layers":[{"base_y":0,"layout":{"shapes":[{"id":"s1","type":"rectangle","operation":"add",
           "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}]}}],
         "roomStyles":{"wool":{"floor":{"kind":"solid","id":5},"ceiling":{"kind":"solid","id":5},
                               "wall":{"kind":"solid","id":4}}}}
        """, "RQ1", "roomStyles.wool.wall")]
    public async Task A_part_written_as_a_material_is_refused_where_the_style_is_bound(
        string layout, string rule, string field)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        await client.PostAsJsonAsync("/api/sketch", new { name = "Retired", slug = "retired" });

        var resp = await client.PutAsync("/api/map/retired/sketch", Body(layout));
        var text = await resp.Content.ReadAsStringAsync();
        await Assert.That((int)resp.StatusCode).IsEqualTo(400).Because(text);
        var finding = JsonDocument.Parse(text).RootElement.GetProperty("findings")[0];
        await Assert.That(finding.GetProperty("rule").GetString()).IsEqualTo(rule);
        await Assert.That(finding.GetProperty("field").GetString()).IsEqualTo(field);
        await Assert.That(finding.GetProperty("message").GetString()).EndsWith("has no `stack`");
    }

    /// <summary>A wool room raised on stilts over a plank plate — <c>HS10</c>, a complaint, since the house
    /// stands either way and only the ground under it is lidded.</summary>
    private const string StiltsOnAFloor = """
        {"layers":[{"base_y":0,"layout":{
           "shapes":[{"id":"s1","type":"polygon","operation":"add","floor":8,"height":12,
                      "vertices":[[-20,-20],[20,-20],[20,20],[-20,20]]}],
           "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}],
         "roomStyles":{"wool":{
           "foundation":{"plate":{"stack":{"bands":[{"material":{"kind":"solid","id":5,"data":1},"thickness":1}],
                                           "ending":"handOver"},"extent":1}},
           "storeys":[{"wall":{"stack":{"bands":[{"material":{"kind":"solid","id":0,"data":0},"thickness":4}],
                                        "ending":"handOver"},"extent":4}}]}}}
        """;

    /// <summary>A complaint on the stored board rides a partial write's 200 and the write lands: the edit reads
    /// back and the layout's revision moves. The partial routes answer for the whole document, so what the
    /// gate complains about is reported on every one of them and refuses none.</summary>
    [Test]
    public async Task A_complaint_on_the_board_rides_a_partial_write_and_the_write_lands()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        await client.PostAsJsonAsync("/api/sketch", new { name = "Stilts", slug = "stilts" });

        var put = await client.PutAsync("/api/map/stilts/sketch", Body(StiltsOnAFloor));
        await Assert.That(put.IsSuccessStatusCode).IsTrue().Because(await put.Content.ReadAsStringAsync());
        var before = put.Headers.ETag!.Tag;

        var added = await client.PostAsync("/api/map/stilts/sketch/shapes/s1/vertices",
            Body("""{"after":0,"x":0,"z":-24}"""));
        await Assert.That(added.IsSuccessStatusCode).IsTrue().Because(await added.Content.ReadAsStringAsync());
        await Assert.That(added.Headers.TryGetValues("Pgm-Warnings", out var warnings)).IsTrue();
        await Assert.That(string.Join(" ", warnings!)).Contains("HS10");
        await Assert.That(added.Headers.ETag?.Tag).IsNotNull().And.IsNotEqualTo(before);

        var shape = await client.GetFromJsonAsync<JsonElement>("/api/map/stilts/sketch/shapes/s1");
        await Assert.That(shape.GetProperty("vertices").GetArrayLength()).IsEqualTo(5);
    }

    /// <summary>A board with no styles at all passes every road — the gate reports what is there and never
    /// asks for a house.</summary>
    [Test]
    public async Task A_board_carrying_no_house_passes()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        await client.PostAsJsonAsync("/api/sketch", new { name = "Bare", slug = "bare" });

        var put = await client.PutAsync("/api/map/bare/sketch", Body(Clean));
        await Assert.That(put.IsSuccessStatusCode).IsTrue().Because(await put.Content.ReadAsStringAsync());
    }

    // ── a material the store keeps is one the painter can read ──────────────────────────────────────────

    private const string Cell = """{"kind":"cell","seed":3,"cellSize":4,"jitter":1,"warp":0,"palette":[{"kind":"solid","id":1,"data":0}],"rise":null}""";

    private static string MaterialLayout(string shapeMaterial, string paint = "", string modifiers = "") => $$$"""
        { {{{paint}}}{{{modifiers}}}
         "layers":[{"id":"ground","base_y":0,"layout":{
           "shapes":[{"id":"rim","type":"rectangle","operation":"add","min_x":-20,"max_x":20,"min_z":-20,"max_z":20,
                      "floor":8,"height":12{{{shapeMaterial}}}}],
           "groups":[{"id":"i","name":"I","shapeIds":["rim"]}]}}]}
        """;

    [Test]
    public async Task A_null_where_a_material_states_a_number_is_refused_at_its_path()
    {
        var refused = MaterialCheck.Check(MaterialLayout($",\"material\":{Cell}"), LayoutReading.Document).Refusals.ToList();
        await Assert.That(refused.Select(finding => finding.Rule)).Contains("RQ1");
        await Assert.That(refused.Single(finding => finding.Rule == "RQ1").Field)
            .IsEqualTo("layers.ground.shapes.rim.material.rise");
    }

    [Test]
    public async Task A_paint_rule_and_a_waters_bed_are_held_to_the_same_reading()
    {
        var painted = MaterialCheck.Check(MaterialLayout("", paint: $"\"paint\":[{{\"material\":{Cell}}}],"),
            LayoutReading.Document).Refusals;
        await Assert.That(painted.Single().Field).IsEqualTo("paint[0].material.rise");

        var bedded = MaterialCheck.Check(MaterialLayout("",
            modifiers: $"\"modifiers\":[{{\"id\":\"r\",\"op\":\"river\",\"bed_material\":{Cell}}}],"),
            LayoutReading.Document).Refusals;
        await Assert.That(bedded.Single().Field).IsEqualTo("modifiers[0].bed_material.rise");
    }

    [Test]
    [Arguments("""{"fill":{"material":{"kind":"solid","id":1}}}""", "themes.orchard.fill")]
    [Arguments("""{"wall":{"kind":"solidd","id":1}}""", "themes.orchard.wall.kind")]
    [Arguments("""{"surface":{"kind":"solid","id":2}}""", "themes.orchard.surface")]
    [Arguments("""{"rim":{"depth":1}}""", "themes.orchard.rim")]
    [Arguments("\"meadow\"", "themes.orchard")]
    public async Task A_theme_the_painter_cannot_read_is_refused_at_its_member(string theme, string field)
    {
        var refused = MaterialCheck.Check($$"""{"themes":{"orchard":{{theme}}},"layers":[]}""", LayoutReading.Document).Refusals.Single();
        await Assert.That((refused.Rule, refused.Field)).IsEqualTo(("RQ1", field));
    }

    [Test]
    public async Task A_biome_that_is_a_number_is_refused_with_the_kinds_it_takes()
    {
        var refused = MaterialCheck.Check("""{"biome":35,"layers":[]}""", LayoutReading.Document).Refusals.Single();
        await Assert.That((refused.Rule, refused.Field)).IsEqualTo(("RQ1", "biome"));
        await Assert.That(refused.Message).Contains("noise");
    }

    [Test]
    public async Task A_theme_with_its_rim_off_and_no_material_passes() =>
        await Assert.That(MaterialCheck.Check("""{"themes":{"orchard":{"rim":{"enabled":false}}},"layers":[]}""", LayoutReading.Document).Refuses)
            .IsFalse();

    [Test]
    public async Task A_material_that_states_its_numbers_passes()
    {
        var cell = Cell.Replace("\"rise\":null", "\"rise\":2");
        await Assert.That(MaterialCheck.Check(MaterialLayout($",\"material\":{cell}"), LayoutReading.Document).Refuses)
            .IsFalse();
    }
}
