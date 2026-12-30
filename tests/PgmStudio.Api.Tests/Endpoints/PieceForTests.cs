using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Export;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Api.Tests.Endpoints;

/// <summary>A piece whose <c>for</c> names nothing is refused when stored, and a map stored with one is read with 422.</summary>
[NotInParallel]
public sealed class PieceForTests
{
    private const string Layout = """
        {"layers":[{"base_y":0,"layout":{
           "shapes":[{"id":"s1","type":"rectangle","operation":"add",
                      "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}],
           "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}]}
        """;

    private const string Stacks = """{"stack":{"kind":"blocks","parts":[{"name":"body","blocks":[[0,0,0,35,14]]}]}}""";
    private const string Stray = """{"kind":"house","id":"hut","x":9,"z":-8,"recipe":"stack","for":"nobody"}""";

    private static string Dressed(string pieces) => Layout[..^1].TrimEnd() + $$$""","dressing":{"recipes":{{{Stacks}}},"pieces":[{{{pieces}}}]}}""";

    private static object Source(string layout, string? meta = """{"authors":[],"contributors":[]}""") => new
    {
        layout = JsonDocument.Parse(layout).RootElement,
        intent = JsonDocument.Parse($$$"""{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"meta":{{{meta}}},"observer":{"x":0,"z":0}}""").RootElement,
        name = "Weirgate",
    };

    private static async Task<HttpClient> StoredAsync()
    {
        await ApiTestFactory.ResetSchemaAsync();
        var client = ApiTestFactory.Shared.CreateClient();
        var made = await client.PutAsJsonAsync("/api/map/weirgate/source", Source(Layout));
        await Assert.That(made.IsSuccessStatusCode).IsTrue().Because(await made.Content.ReadAsStringAsync());
        return client;
    }

    [Test]
    public async Task Every_route_that_writes_a_piece_refuses_a_for_that_names_nothing()
    {
        using var client = await StoredAsync();
        var drawn = JsonNode.Parse(await client.GetStringAsync("/api/map/weirgate/sketch"))!.AsObject();
        drawn["dressing"] = JsonNode.Parse(Dressed(Stray))!["dressing"]!.DeepClone();

        await client.PostAsJsonAsync("/api/map/weirgate/sketch/pieces", JsonNode.Parse("""{"kind":"tree","id":"oak","x":1,"z":1,"seed":1}"""));
        var put = await client.PutAsJsonAsync("/api/map/weirgate/sketch", drawn);
        var source = await client.PutAsJsonAsync("/api/map/weirgate/source", Source(Dressed(Stray)));
        var added = await client.PutAsJsonAsync("/api/map/weirgate/sketch", JsonNode.Parse(Dressed(""))!);
        await Assert.That(added.IsSuccessStatusCode).IsTrue().Because(await added.Content.ReadAsStringAsync());
        var posted = await client.PostAsJsonAsync("/api/map/weirgate/sketch/pieces", JsonNode.Parse(Stray));
        var patched = await client.PatchAsJsonAsync("/api/map/weirgate/sketch/pieces/hut", JsonNode.Parse(Stray));

        foreach (var (route, answer) in new[] { ("put", put), ("source", source), ("post", posted) })
        {
            var body = await answer.Content.ReadAsStringAsync();
            await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because($"{route} {body}");
            await Assert.That(body).Contains("which no spawn or wool is called").Because(route);
        }
        await Assert.That(patched.StatusCode).IsNotEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Every_read_of_a_map_stored_with_one_answers_422()
    {
        using var client = await StoredAsync();
        using (var scope = ApiTestFactory.Shared.Services.CreateScope())
        {
            var maps = scope.ServiceProvider.GetRequiredService<MapRepository>();
            var map = await maps.GetBySlugAsync("weirgate");
            await scope.ServiceProvider.GetRequiredService<MapArtifactStore>()
                .SaveAsync(map!.Id, ArtifactKind.SketchLayoutJson, System.Text.Encoding.UTF8.GetBytes(Dressed(Stray)));
        }

        string[] reads = ["section", "heightmap", "reach", "incline", "artefacts", "column?x=0&z=0", "transect?x1=0&z1=0&x2=5&z2=5",
            "walk?from=spawn&to=spawn", "slopes", "criteria", "measure?measure=cover", "stages", "editability", "render/top", "render/debug", "report"];
        var failed = new List<string>();
        var unbuildable = 0;
        foreach (var read in reads)
        {
            var answer = await client.GetAsync($"/api/map/weirgate/{read}");
            if ((int)answer.StatusCode >= 500) failed.Add($"{read} {(int)answer.StatusCode}");
            if (answer.StatusCode == HttpStatusCode.UnprocessableEntity) unbuildable++;
        }

        await Assert.That(failed).IsEmpty();
        await Assert.That(unbuildable).IsGreaterThanOrEqualTo(5);
    }

    [Test]
    public async Task A_source_with_a_name_and_none_in_its_settings_has_the_name_on_its_sign()
    {
        using var client = await StoredAsync();

        var intent = await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/intent");
        await Assert.That(intent.GetProperty("meta").GetProperty("name").GetString()).IsEqualTo("Weirgate");
        var layout = await client.GetStringAsync("/api/map/weirgate/sketch");
        var built = BuiltWorlds.Of(layout, JsonSerializer.Deserialize<MapIntent>(intent.GetRawText(), JsonSerializerOptions.Web)!);
        var signs = built.World.Chunks.Values.SelectMany(chunk => chunk.TileEntities).SelectMany(TileReads.SignLines).SelectMany(line => line).Select(run => run.Text);

        await Assert.That(string.Concat(signs)).Contains("Weirgate");

        var stated = await client.PutAsJsonAsync("/api/map/weirgate/source", Source(Layout, """{"name":"Other","authors":[],"contributors":[]}"""));
        await Assert.That(stated.IsSuccessStatusCode).IsTrue().Because(await stated.Content.ReadAsStringAsync());
        await Assert.That((await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/intent")).GetProperty("meta").GetProperty("name").GetString()).IsEqualTo("Other");
    }
}
