using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Api.Endpoints;

namespace PgmStudio.Api.Tests;

/// <summary>
/// An accepted body says nothing about whether it does anything, so the paint rules of the mask and outline
/// examples are built on one ground, flat, sloped and wet, and each has to take some blocks and leave some.
/// </summary>
[NotInParallel("api-db")]
public sealed class ExampleEffectTests
{
    [Test]
    public async Task The_test_ground_is_flat_on_one_side_and_climbs_on_the_other()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await OriginateAsync(client);

        using var built = JsonDocument.Parse(await BuiltAsync(client, slug, null));
        var tops = Tops(built.RootElement.GetProperty("cols").EnumerateArray().Select(each => each.GetInt32()).ToList());

        await Assert.That(tops.Where(top => top.Key.X is < -28 or > -24 && top.Key.X < 0).Select(top => top.Value).Distinct().Count())
            .IsEqualTo(1);
        await Assert.That(tops[(31, 0)] - tops[(0, 0)]).IsGreaterThan(10);
    }

    /// <summary>The highest course of every column of a column answer.</summary>
    private static Dictionary<(int X, int Z), int> Tops(IReadOnlyList<int> cols)
    {
        var tops = new Dictionary<(int X, int Z), int>();
        for (var at = 0; at < cols.Count; at += 3 + cols[at + 2] * 4)
            tops[(cols[at], cols[at + 1])] = Enumerable.Range(0, cols[at + 2]).Max(run => cols[at + 3 + run * 4]);
        return tops;
    }

    private const string Ground = """
        { "layers": [ { "id": "ground", "base_y": 0, "layout": { "shapes": [
            { "id": "flat", "type": "polygon", "operation": "add", "vertices": [[-32, -20], [0, -20], [0, 20], [-32, 20]], "height": 4 },
            { "id": "ramp", "type": "polygon", "operation": "add", "floor": 0,
              "vertices": [[0, -20], [32, -20], [32, 20], [0, 20]], "anchor_heights": [4, 20, 20, 4] }
          ] } } ],
          "dressing": { "pieces": [ { "id": "stream", "kind": "fluid", "depth": 2,
              "outline": { "type": "polyline", "vertices": [[-26, -16], [-26, 16]], "radius": 2 } } ] } }
        """;

    [Test]
    [MethodDataSource(nameof(PaintRules))]
    public async Task A_mask_or_outline_takes_some_blocks_and_leaves_some(WorkedExamples.Example example)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await OriginateAsync(client);

        var rule = JsonNode.Parse(example.Json)!.AsObject();
        var everywhere = rule.DeepClone().AsObject();
        everywhere.Remove("masks");
        everywhere.Remove("outline");

        var bare = await BuiltAsync(client, slug, null);
        var painted = await BuiltAsync(client, slug, rule);
        await Assert.That(painted).IsNotEqualTo(bare).Because($"{example} paints nothing");
        await Assert.That(painted).IsNotEqualTo(await BuiltAsync(client, slug, everywhere))
            .Because($"{example} paints everything a rule with no mask and no outline does");
    }

    [Test]
    [Arguments("rough-edge", "rough")]
    [Arguments("tapered-ends", "ends")]
    public async Task A_word_of_an_outline_changes_what_is_painted(string name, string word)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await OriginateAsync(client);

        var rule = JsonNode.Parse(Named(name).Json)!.AsObject();
        var plain = rule.DeepClone().AsObject();
        plain["outline"]!.AsObject().Remove(word);

        await Assert.That(await BuiltAsync(client, slug, rule)).IsNotEqualTo(await BuiltAsync(client, slug, plain));
    }

    [Test]
    public async Task The_bend_example_bends_the_edge_it_names()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await OriginateAsync(client);
        var stored = await client.PutAsync($"/api/map/{slug}/sketch", new StringContent(Ground, Encoding.UTF8, "application/json"));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue();
        var before = await client.GetStringAsync($"/api/map/{slug}/sketch/shapes/flat");

        var bent = await client.PostAsync($"/api/map/{slug}/sketch/shapes/flat/bend",
            new StringContent(Named("bend-one-edge").Json, Encoding.UTF8, "application/json"));
        await Assert.That(bent.IsSuccessStatusCode).IsTrue().Because(await bent.Content.ReadAsStringAsync());

        await Assert.That(await client.GetStringAsync($"/api/map/{slug}/sketch/shapes/flat")).IsNotEqualTo(before);
    }

    public static IEnumerable<WorkedExamples.Example> PaintRules() =>
        WorkedExamples.All.Where(example => example.Group is "mask" or "outline" or "look" && example.Shape == "PaintRuleJson");

    private static WorkedExamples.Example Named(string name) => WorkedExamples.All.Single(example => example.Name == name);

    private static async Task<string> BuiltAsync(HttpClient client, string slug, JsonObject? rule)
    {
        var layout = JsonNode.Parse(Ground)!.AsObject();
        if (rule is not null) layout["paint"] = new JsonArray(rule.DeepClone());
        var built = await client.PostAsync($"/api/map/{slug}/sketch/columns",
            new StringContent(layout.ToJsonString(), Encoding.UTF8, "application/json"));
        if (!built.IsSuccessStatusCode) throw new InvalidOperationException($"not built: {await built.Content.ReadAsStringAsync()}");
        return await built.Content.ReadAsStringAsync();
    }

    private static async Task<string> OriginateAsync(HttpClient client)
    {
        var created = await client.PostAsync("/api/sketch", new StringContent("{\"name\":\"example\"}", Encoding.UTF8, "application/json"));
        var slug = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;
        var stated = await client.PutAsync($"/api/map/{slug}/intent",
            new StringContent("{\"symmetry\":{\"mode\":\"none\"}}", Encoding.UTF8, "application/json"));
        if (!stated.IsSuccessStatusCode) throw new InvalidOperationException($"no intent stored: {await stated.Content.ReadAsStringAsync()}");
        return slug;
    }
}
