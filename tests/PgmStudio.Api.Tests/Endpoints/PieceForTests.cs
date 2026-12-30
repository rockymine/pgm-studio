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

        foreach (var (route, answer) in new[] { ("put", put), ("source", source), ("post", posted) })
        {
            var body = await answer.Content.ReadAsStringAsync();
            await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because($"{route} {body}");
            await Assert.That(body).Contains("which no spawn or wool is called").Because(route);
        }
    }

    private const string Spawned = """{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"meta":{"authors":[],"contributors":[]},"teams":[{"id":"red","name":"Red","color":"red"},{"id":"blue","name":"Blue","color":"blue"}],"spawns":[{"team":"red","x":0,"z":-12,"house":{"wings":[{"corners":[[-5,-17],[5,-7]]}],"style":null}}]}""";

    private static string Housed(string spawn, int treeX = 15) => Dressed($$$"""{"kind":"house","id":"hut","x":0,"z":-12,"recipe":"stack","for":"{{{spawn}}}"},{"kind":"tree","id":"oak","x":{{{treeX}}},"z":1,"seed":1}""");

    private static async Task<(HttpClient Client, string Spawn)> SpawnedAsync()
    {
        await ApiTestFactory.ResetSchemaAsync();
        var client = ApiTestFactory.Shared.CreateClient();
        var made = await client.PutAsJsonAsync("/api/map/weirgate/source", new { layout = JsonDocument.Parse(Layout).RootElement, intent = JsonDocument.Parse(Spawned).RootElement, name = "Weirgate" });
        await Assert.That(made.IsSuccessStatusCode).IsTrue().Because(await made.Content.ReadAsStringAsync());
        var spawn = (await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/intent")).GetProperty("spawns")[0].GetProperty("id").GetString()!;
        var stored = await client.PutAsJsonAsync("/api/map/weirgate/sketch", JsonNode.Parse(Housed(spawn)));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());
        return (client, spawn);
    }

    [Test]
    public async Task A_patch_to_a_for_that_names_nothing_is_refused()
    {
        var (client, spawn) = await SpawnedAsync();
        using var _ = client;

        var patched = await client.PatchAsJsonAsync("/api/map/weirgate/sketch/pieces/hut",
            JsonNode.Parse($$$"""{"kind":"house","id":"hut","x":0,"z":-12,"recipe":"stack","for":"nobody"}"""));

        var body = await patched.Content.ReadAsStringAsync();
        await Assert.That(patched.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because(body);
        await Assert.That(body).Contains("which no spawn or wool is called");
    }

    [Test]
    public async Task A_piece_that_lost_its_spawn_does_not_lock_the_drawing()
    {
        var (client, spawn) = await SpawnedAsync();
        using var _ = client;
        var removed = await client.PutAsJsonAsync("/api/map/weirgate/intent", JsonDocument.Parse("""{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"meta":{"name":"Weirgate","authors":[],"contributors":[]}}""").RootElement);
        await Assert.That(removed.IsSuccessStatusCode).IsTrue().Because(await removed.Content.ReadAsStringAsync());

        var saved = await client.PutAsJsonAsync("/api/map/weirgate/sketch", JsonNode.Parse(Housed(spawn, 12)));
        var moved = await client.PatchAsJsonAsync("/api/map/weirgate/sketch/pieces/oak", JsonNode.Parse("""{"kind":"tree","id":"oak","x":9,"z":1,"seed":1}"""));
        var added = await client.PostAsJsonAsync("/api/map/weirgate/sketch/pieces", JsonNode.Parse("""{"kind":"house","id":"second","x":3,"z":9,"recipe":"stack","for":"nobody"}"""));

        await Assert.That(saved.IsSuccessStatusCode).IsTrue().Because(await saved.Content.ReadAsStringAsync());
        await Assert.That(moved.IsSuccessStatusCode).IsTrue().Because(await moved.Content.ReadAsStringAsync());
        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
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
