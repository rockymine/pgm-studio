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
        {"layers":[{"base_y":0,"layout":{
           "shapes":[{"id":"west","type":"rectangle","operation":"add",
                      "min_x":-30,"max_x":-8,"min_z":-12,"max_z":12,"floor":0,"height":12},
                     {"id":"east","type":"rectangle","operation":"add",
                      "min_x":8,"max_x":30,"min_z":-12,"max_z":12,"floor":0,"height":12}],
           "groups":[{"id":"w","name":"W","shapeIds":["west"]},{"id":"e","name":"E","shapeIds":["east"]}]}}]}
        """;

    [Test]
    public async Task A_drawn_coast_short_of_a_build_zone_is_named_with_its_gap()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var stored = await client.PutAsJsonAsync("/api/map/shortcoast/source", new
        {
            layout = JsonDocument.Parse(Layout).RootElement,
            intent = JsonDocument.Parse("""
                {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"meta":{"name":"Short Coast","authors":[],"contributors":[]},
                 "build":{"mode":"void","areas":[{"points": [[-4, -12], [4, -12], [4, 12], [-4, 12]]}]}}
                """).RootElement,
            name = "Short Coast",
        });
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var preflight = await client.GetFromJsonAsync<JsonElement>("/api/map/shortcoast/preflight");
        var gaps = preflight.GetProperty("findings").EnumerateArray()
            .Where(finding => finding.TryGetProperty("rule", out var rule) && rule.GetString() == "EZ2").ToList();

        await Assert.That(gaps.Count).IsGreaterThan(0);
        await Assert.That(gaps[0].GetProperty("message").GetString()).Contains("the void between a coast and a build region");
    }
}
