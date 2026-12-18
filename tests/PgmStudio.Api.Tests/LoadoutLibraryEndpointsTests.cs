using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Theme;

namespace PgmStudio.Api.Tests;

/// <summary>The chest loadout library: a save holding a stack no chest can hold is refused, a seeded row is not
/// changed, and a refinement naming a loadout copies its stacks into the board.</summary>
[NotInParallel("api-db")]
public sealed class LoadoutLibraryEndpointsTests
{
    private const string Stacks = """[{"item":"minecraft:arrow","count":64}]""";

    [Test]
    public async Task A_loadout_with_a_stack_no_chest_holds_is_refused()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var refused = await client.PostAsJsonAsync("/api/loadouts",
            new LoadoutSaveRequest("quiver", """[{"item":"minecraft:arrow","count":64,"slot":27}]"""));
        await Assert.That((int)refused.StatusCode).IsEqualTo(400);

        var saved = await client.PostAsJsonAsync("/api/loadouts", new LoadoutSaveRequest("quiver", Stacks));
        await Assert.That(saved.IsSuccessStatusCode).IsTrue().Because(await saved.Content.ReadAsStringAsync());
        var detail = await saved.Content.ReadFromJsonAsync<LoadoutDetail>();
        var listed = await client.GetFromJsonAsync<List<LoadoutSummary>>("/api/loadouts");
        await Assert.That(listed!.Single(row => row.Id == detail!.Id).Stacks).IsEqualTo(1);
    }

    [Test]
    public async Task A_seeded_loadout_is_not_changed()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<LibrarySeed>().SeedAsync();
        var seeded = (await scope.ServiceProvider.GetRequiredService<LoadoutStore>().ListAsync()).First();

        var changed = await client.PutAsJsonAsync($"/api/loadouts/{seeded.Id}", new LoadoutSaveRequest(seeded.Name, Stacks));
        await Assert.That((int)changed.StatusCode).IsEqualTo(409);
    }

    [Test]
    public async Task A_loadout_named_from_the_library_is_copied_into_the_board()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var saved = await client.PostAsJsonAsync("/api/loadouts", new LoadoutSaveRequest("quiver", Stacks));
        await Assert.That(saved.IsSuccessStatusCode).IsTrue().Because(await saved.Content.ReadAsStringAsync());

        var stored = await client.PutAsJsonAsync(Source, Body(new { loadouts = new { defense = new { library = "quiver" } } }));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var layout = await client.GetFromJsonAsync<JsonElement>("/api/map/weirgate/sketch");
        var defense = layout.GetProperty("loadouts").GetProperty("defense");
        await Assert.That(defense[0].GetProperty("item").GetString()).IsEqualTo("minecraft:arrow");
    }

    [Test]
    public async Task A_board_stating_a_loadout_for_no_chest_role_is_refused()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var stored = await client.PutAsJsonAsync(Source, Body(new { loadouts = new { attic = Array.Empty<object>() } }));
        await Assert.That((int)stored.StatusCode).IsEqualTo(400);
        await Assert.That(await stored.Content.ReadAsStringAsync()).Contains("loadouts.attic");
    }

    private const string Source = "/api/map/weirgate/source";

    private static object Body(object refinement) => new
    {
        layout = JsonDocument.Parse("""
            {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},
             "layers":[{"id":"ground","base_y":0,"layout":{
               "shapes":[{"id":"s1","type":"rectangle","operation":"add",
                          "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}],
               "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}]}
            """).RootElement,
        intent = JsonDocument.Parse("""{"meta":{"name":"Weirgate","authors":[],"contributors":[]}}""").RootElement,
        refinement,
    };
}
