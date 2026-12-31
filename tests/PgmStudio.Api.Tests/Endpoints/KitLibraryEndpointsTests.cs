using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Theme;

namespace PgmStudio.Api.Tests;

/// <summary>The kit library: a save PGM cannot read is refused, a seeded row is not changed, and a refinement
/// naming a kit copies it into the map's intent.</summary>
[NotInParallel("api-db")]
public sealed class KitLibraryEndpointsTests
{
    private const string Kit = """{"id":"archer","items":[{"slot":0,"material":"bow"}],"effects":[{"type":"night vision"}]}""";

    [Test]
    [Arguments("""{"id":"archer","items":[{"material":"stone swrod"}]}""")]
    [Arguments("""{"id":"archer","itmes":[]}""")]
    [Arguments("""{"items":[{"material":"bow"}]}""")]
    public async Task A_kit_PGM_cannot_read_is_refused(string kit)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var refused = await client.PostAsJsonAsync("/api/kits", new SavedKitSaveRequest("archer", kit));
        await Assert.That((int)refused.StatusCode).IsEqualTo(400);
    }

    [Test]
    public async Task A_saved_kit_is_listed_with_its_stacks()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var saved = await client.PostAsJsonAsync("/api/kits", new SavedKitSaveRequest("archer", Kit));
        await Assert.That(saved.IsSuccessStatusCode).IsTrue().Because(await saved.Content.ReadAsStringAsync());
        var detail = await saved.Content.ReadFromJsonAsync<SavedKitDetail>();
        var listed = await client.GetFromJsonAsync<List<SavedKitSummary>>("/api/kits");
        await Assert.That(listed!.Single(row => row.Id == detail!.Id).Stacks).IsEqualTo(1);
    }

    [Test]
    public async Task A_stored_kit_with_a_field_no_longer_known_is_still_listed()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<KitStore>().CreateAsync(
            new PgmStudio.Data.Schema.LibraryKitRow { Name = "old", Kit = """{"id":"old","gone":1,"items":[{"material":"bow"}]}""" });

        var listed = await client.GetFromJsonAsync<List<SavedKitSummary>>("/api/kits");
        await Assert.That(listed!.Single(row => row.Name == "old").Stacks).IsEqualTo(1);
    }

    [Test]
    public async Task A_seeded_kit_is_not_changed()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<LibrarySeed>().SeedAsync();
        var seeded = (await scope.ServiceProvider.GetRequiredService<KitStore>().ListAsync()).First();

        var changed = await client.PutAsJsonAsync($"/api/kits/{seeded.Id}", new SavedKitSaveRequest(seeded.Name, Kit));
        await Assert.That((int)changed.StatusCode).IsEqualTo(409);
    }

    [Test]
    public async Task A_kit_named_from_the_library_is_copied_into_the_map_under_the_id_beside_it()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var saved = await client.PostAsJsonAsync("/api/kits", new SavedKitSaveRequest("archer", Kit));
        await Assert.That(saved.IsSuccessStatusCode).IsTrue().Because(await saved.Content.ReadAsStringAsync());

        var stored = await client.PutAsJsonAsync("/api/map/weirgate/source",
            Body(new { kits = new[] { new { library = "archer", id = "spawn-kit" } } }));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var intent = await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/intent");
        var kit = intent.GetProperty("kits")[0];
        await Assert.That(kit.GetProperty("id").GetString()).IsEqualTo("spawn-kit");
        await Assert.That(kit.GetProperty("items")[0].GetProperty("material").GetString()).IsEqualTo("bow");
    }

    private static object Body(object refinement) => new
    {
        layout = JsonDocument.Parse("""
            {"layers":[{"id":"ground","base_y":0,"layout":{
               "shapes":[{"id":"s1","type":"rectangle","operation":"add",
                          "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}],
               "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}]}
            """).RootElement,
        intent = JsonDocument.Parse("""{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"meta":{"name":"Weirgate","authors":[],"contributors":[]}}""").RootElement,
        refinement,
    };
}
