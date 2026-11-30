using System.Net.Http.Json;
using System.Text.Json;

namespace PgmStudio.Api.Tests;

/// <summary>
/// <c>GET /map/{slug}/preflight</c> over a drawn map: the build-area check reads the ground the layout
/// rasterizes to, so a coast drawn short of a build zone is named there.
///
/// <para>Runs against the <c>pgm_studio_test</c> schema, so it runs serially with the other DB suites.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class PreflightsTests
{
    /// <summary>Two islands, x -30..-8 and 8..30, with a build zone at x -4..4 between them.</summary>
    private const string Layout = """
        {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},
         "layers":[{"base_y":0,"layout":{
           "shapes":[{"id":"west","type":"rectangle","operation":"add",
                      "min_x":-30,"max_x":-8,"min_z":-12,"max_z":12,"floor":0,"base_height":12},
                     {"id":"east","type":"rectangle","operation":"add",
                      "min_x":8,"max_x":30,"min_z":-12,"max_z":12,"floor":0,"base_height":12}],
           "groups":[{"id":"w","name":"W","shapeIds":["west"]},{"id":"e","name":"E","shapeIds":["east"]}]}}]}
        """;

    [Test]
    public async Task A_drawn_coast_short_of_a_build_zone_fails_the_build_area_check_with_its_gap()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var stored = await client.PutAsJsonAsync("/api/map/shortcoast/source", new
        {
            layout = JsonDocument.Parse(Layout).RootElement,
            intent = JsonDocument.Parse("""
                {"meta":{"name":"Short Coast","authors":[],"contributors":[]},
                 "build":{"mode":"void","areas":[{"minX":-4,"minZ":-12,"maxX":4,"maxZ":12}]}}
                """).RootElement,
            name = "Short Coast",
        });
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var preflight = await client.GetFromJsonAsync<JsonElement>("/api/map/shortcoast/preflight");
        var check = preflight.GetProperty("checks").EnumerateArray()
            .Single(entry => entry.GetProperty("key").GetString() == "buildzone");

        await Assert.That(check.GetProperty("status").GetString()).IsEqualTo("fail");
        await Assert.That(check.GetProperty("detail").GetString()).Contains("the void between a coast and a build region");
    }
}
