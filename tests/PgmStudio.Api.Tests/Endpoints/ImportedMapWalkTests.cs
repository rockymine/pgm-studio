using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace PgmStudio.Api.Tests;

/// <summary>A map read from a world ships that world, so nothing walks it: its pre-flight raises no walk finding and the
/// walk reads answer that there is no drawn map.</summary>
[NotInParallel("api-db")]
public sealed class ImportedMapWalkTests
{
    /// <summary>A 16 × 16 platform with red spawning on it and blue far out over the void.</summary>
    private static async Task<HttpClient> ImportedAsync()
    {
        await ApiTestFactory.ResetSchemaAsync();
        if (Directory.Exists(ApiTestFactory.ImportRoot)) Directory.Delete(ApiTestFactory.ImportRoot, recursive: true);
        var client = ApiTestFactory.Shared.CreateClient();
        var imported = await client.PostAsJsonAsync("/api/map/import-url",
            new { url = WorldUrlImportTests.Serve("/apart.zip", top: 4), slug = "apart" });
        await Assert.That(imported.IsSuccessStatusCode).IsTrue().Because(await imported.Content.ReadAsStringAsync());
        var stated = await client.PutAsync("/api/map/apart/intent", new StringContent("""
            {"meta":{"name":"Apart","authors":[],"contributors":[]},
             "teams":[{"id":"red","name":"Red","color":"red"},{"id":"blue","name":"Blue","color":"blue"}],
             "spawns":[{"team":"red","x":5,"z":5,"height":{"at":5},"turn":0},{"team":"blue","x":90,"z":5,"height":{"at":5},"turn":0}]}
            """, Encoding.UTF8, "application/json"));
        await Assert.That(stated.IsSuccessStatusCode).IsTrue().Because(await stated.Content.ReadAsStringAsync());
        return client;
    }

    [Test]
    public async Task The_pre_flight_of_an_imported_map_raises_no_walk_finding_and_places_its_spawns()
    {
        var client = await ImportedAsync();

        var preflight = await client.GetFromJsonAsync<JsonElement>("/api/map/apart/preflight");

        var rules = preflight.GetProperty("findings").EnumerateArray().Select(finding => finding.GetProperty("rule").GetString()).ToList();
        foreach (var rule in (string[])["EX1", "EZ1", "OB39"]) await Assert.That(rules).DoesNotContain(rule);
        await Assert.That(preflight.GetProperty("traversability").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(preflight.GetProperty("places").EnumerateArray().Count(place => place.GetProperty("kind").GetString() == "spawn"))
            .IsEqualTo(2);
    }

    [Test]
    [Arguments("traversability")]
    [Arguments("kit-reach")]
    [Arguments("coverage")]
    public async Task A_walk_read_of_an_imported_map_answers_that_no_drawn_map_is_there(string read)
    {
        var client = await ImportedAsync();

        var response = await client.GetAsync($"/api/map/apart/{read}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("SK6");
    }
}
