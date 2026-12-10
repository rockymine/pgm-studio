using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace PgmStudio.Api.Tests;

/// <summary>
/// <see cref="PgmStudio.Api.Services.MapExportLoader"/> — what the export is handed for a map, by what the map holds.
///
/// <para>Runs against the <c>pgm_studio_test</c> schema, so it runs serially with the other DB suites.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class MapExportLoaderTests
{
    /// <summary>A drawn board with no intent stored beside it is still a board the studio builds: the export
    /// answers with the rules it is refused on, the same as a board whose intent states nothing.</summary>
    [Test]
    public async Task A_drawn_board_that_states_no_game_is_refused_by_rule()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var create = await client.PostAsJsonAsync("/api/sketch", new { name = "No Game Stated" });
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;
        var layout = Fixtures.Compiled("two-teams-two-wools").GetProperty("layout").GetRawText();
        var stored = await client.PutAsync($"/api/map/{slug}/sketch",
            new StringContent(layout, Encoding.UTF8, "application/json"));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var export = await client.GetAsync($"/api/map/{slug}/export");
        var said = await export.Content.ReadAsStringAsync();

        await Assert.That(export.StatusCode).IsEqualTo(HttpStatusCode.Conflict).Because(said);
        await Assert.That(said).Contains("spawn");
    }
}
