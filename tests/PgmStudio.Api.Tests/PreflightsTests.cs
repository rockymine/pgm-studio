using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using System.Net.Http.Json;
using System.Text.Json;

namespace PgmStudio.Api.Tests;

/// <summary>
/// <c>GET /map/{slug}/preflight</c> over a drawn map: the criteria read the built world, so a coast drawn short of
/// a build zone is named once.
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
        var findings = preflight.GetProperty("findings").EnumerateArray().ToList();
        var slits = findings.Where(finding => finding.GetProperty("name").GetString() == "no void slit").ToList();

        await Assert.That(slits.Count).IsEqualTo(1);
        await Assert.That(slits[0].GetProperty("message").GetString()).Contains("void up to");
        await Assert.That(findings.Select(finding => finding.GetProperty("name").GetString())).DoesNotContain("gap between coast and zone")
            .Because("the criterion alone asks a drawn map");
    }

    [Test]
    public async Task The_pre_flight_counts_the_goals_the_map_xml_holds()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var stored = await client.PutAsJsonAsync("/api/map/oneside/source", new
        {
            layout = JsonDocument.Parse(Layout).RootElement,
            intent = JsonDocument.Parse("""
                {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
                 "teams":[{"id":"red","name":"Red","color":"red"},{"id":"blue","name":"Blue","color":"blue"}],
                 "spawns":[{"team":"red","point":{"x":-26,"y":13,"z":0},"yaw":0}],
                 "controlPoints":[{"name":"East Barrow","anchor":{"x":16,"y":0,"z":0}}]}
                """).RootElement,
            name = "One Side",
        });
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var preflight = await client.GetFromJsonAsync<JsonElement>("/api/map/oneside/preflight");

        await Assert.That(preflight.GetProperty("log").EnumerateArray().First().GetString()).StartsWith("Written: 2 teams · 2 control points");
    }

    /// <summary>Two islands with a wool on one and its capturing team, with the wool's monument, over the void.</summary>
    private const string OverVoid = """
        {"teams":[{"id":"red","name":"Red","color":"red"},{"id":"blue","name":"Blue","color":"blue"}],
         "spawns":[{"team":"red","point":{"x":-20,"y":13,"z":60},"yaw":0}],
         "wools":[{"owner":"blue","color":"blue","spawn":{"x":20,"y":13,"z":0}}]}
        """;

    [Test]
    public async Task The_pre_flight_refuses_what_the_export_refuses()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var stored = await client.PutAsJsonAsync("/api/map/overvoid/source", new
        {
            layout = JsonDocument.Parse(Layout).RootElement, intent = JsonDocument.Parse(OverVoid).RootElement, name = "Over Void",
        });
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var preflight = await client.GetFromJsonAsync<JsonElement>("/api/map/overvoid/preflight");
        var export = await (await client.GetAsync("/api/map/overvoid/xml")).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(preflight.GetProperty("exportReady").GetBoolean()).IsFalse();
        var refusals = Refusing(preflight);
        await Assert.That(refusals.Select(finding => finding.Name)).Contains("wool monument over ground");
        await Assert.That(refusals).IsEquivalentTo(Refusing(export));
        await Assert.That(export.GetProperty("error").GetString()).IsEqualTo($"refused by {string.Join("; ", refusals.Select(finding => finding.Name).Distinct())}");
    }

    [Test]
    public async Task The_pre_flight_lists_what_the_criteria_read_and_the_build_name()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var stored = await client.PutAsJsonAsync("/api/map/named/source", new
        {
            layout = JsonDocument.Parse(Layout.Replace("\"floor\":0,\"height\":12}]", """
                "floor":0,"height":12},{"id":"tower","type":"rectangle","operation":"add",
                "min_x":-30,"max_x":-20,"min_z":-12,"max_z":-4,"floor":0,"height":24}]
                """, StringComparison.Ordinal)).RootElement, name = "Named",
            intent = JsonDocument.Parse(OverVoid.Replace("\"z\":60", "\"z\":0", StringComparison.Ordinal)).RootElement,
        });
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var preflight = Said(await client.GetFromJsonAsync<JsonElement>("/api/map/named/preflight"));
        var criteria = Said(await client.GetFromJsonAsync<JsonElement>("/api/map/named/criteria"));

        await Assert.That(criteria.Any(finding => finding.Severity is null)).IsTrue();
        await Assert.That(criteria.Except(preflight)).IsEmpty();
    }

    [Test]
    public async Task A_board_too_large_to_build_is_refused_in_the_pre_flight_too()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var huge = Layout.Replace("\"max_x\":30", "\"max_x\":900000", StringComparison.Ordinal);
        var stored = await client.PutAsJsonAsync("/api/map/huge/source", new
        {
            layout = JsonDocument.Parse(Layout).RootElement, intent = JsonDocument.Parse(OverVoid).RootElement, name = "Huge",
        });
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());
        await using (var db = new PgmDb(PgmDataOptions.ForConnectionString(ApiTestFactory.ConnectionString)))
            await new MapArtifactStore(db).SaveAsync((await new MapRepository(db).GetBySlugAsync("huge"))!.Id, ArtifactKind.SketchLayoutJson, System.Text.Encoding.UTF8.GetBytes(huge));

        var preflight = await client.GetFromJsonAsync<JsonElement>("/api/map/huge/preflight");

        await Assert.That(Refusing(preflight).Select(finding => finding.Name)).IsEquivalentTo(["board too large"]);
        await Assert.That(preflight.GetProperty("unasked")[0].GetProperty("subjects").EnumerateArray().Select(subject => subject.GetString()!)).Contains("the built map");
    }

    private static List<(string Name, string Subject, string? Severity)> Said(JsonElement answer) =>
        [.. answer.GetProperty("findings").EnumerateArray().Select(finding => (finding.GetProperty("name").GetString()!,
            finding.TryGetProperty("subjects", out var subjects) ? subjects[0].GetString()! : "", finding.TryGetProperty("severity", out var severity) ? severity.GetString() : null))];

    private static List<(string Name, string? Message)> Refusing(JsonElement answer) =>
        [.. answer.GetProperty("findings").EnumerateArray()
            .Where(finding => finding.TryGetProperty("severity", out var severity) && severity.GetString() == "refusal")
            .Select(finding => (finding.GetProperty("name").GetString()!, finding.GetProperty("message").GetString()))];
}
