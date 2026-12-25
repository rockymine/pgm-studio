using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Schema;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>
/// Replacing a map, and originating one from a world, is one write: where any part of it fails the database is
/// as it was before. A failure is made with a database trigger, so it lands at a stated write.
/// </summary>
[NotInParallel("api-db")]
public sealed class ReplaceInOneWriteTests
{
    private const string Source = "/api/map/weirgate/source";

    private const string Places = """
        {"places":[{"id":"track","name":"Track","outline":{"type":"polyline","vertices":[[-10,0],[10,0]],"radius":2}}]}
        """;

    private static object Body(int height, string? name = "Weirgate", string metaName = "Weirgate") => new
    {
        layout = JsonDocument.Parse(
            """{"layers":[{"base_y":0,"layout":{"shapes":[{"id":"s1","type":"rectangle","operation":"add","min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":HEIGHT}],"groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}]}"""
                .Replace("HEIGHT", height.ToString())).RootElement,
        intent = JsonDocument.Parse(
            """{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"meta":{"name":"NAME","authors":[{"name":"Opus 5"}],"contributors":[]}}"""
                .Replace("NAME", metaName)).RootElement,
        places = JsonDocument.Parse(Places).RootElement,
        name,
    };

    private static async Task<HttpClient> StoredAsync()
    {
        await ApiTestFactory.ResetSchemaAsync();
        var client = ApiTestFactory.Shared.CreateClient();
        var stored = await client.PutAsJsonAsync(Source, Body(12));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());
        return client;
    }

    /// <summary>Every map row and what hangs off one, as text: two equal texts are the same stored maps.</summary>
    private static async Task<string> StoredMapsAsync()
    {
        await using var db = new PgmDb(PgmDataOptions.ForConnectionString(ApiTestFactory.ConnectionString));
        var said = new StringBuilder();
        foreach (var map in await db.Maps.OrderBy(m => m.Id).ToListAsync())
            said.AppendLine($"map {map.Id} {map.Slug} {map.Name} {map.Revision} {map.Progress}");
        foreach (var artifact in await db.Artifacts.OrderBy(a => a.MapId).ThenBy(a => a.Kind).ToListAsync())
            said.AppendLine($"document {artifact.MapId} {artifact.Kind} {artifact.Revision} "
                + Convert.ToHexString(SHA256.HashData(artifact.Data)));
        said.AppendLine($"authors {await db.Authors.CountAsync()}");
        said.AppendLine($"teams {await db.Teams.CountAsync()}");
        said.AppendLine($"segments {await db.Segments.CountAsync()}");
        said.AppendLine($"changes {await db.MapChanges.CountAsync()}");
        return said.ToString();
    }

    /// <summary>Make every insert of this map artifact kind do <paramref name="statement"/> while the answer is
    /// held.</summary>
    private static async Task<IAsyncDisposable> OnSaveOfAsync(string kind, string statement)
    {
        await DropTriggerAsync();
        await ApiTestFactory.ExecuteAsync(
            $"CREATE TRIGGER on_save BEFORE INSERT ON map_artifact FOR EACH ROW "
            + $"BEGIN IF NEW.kind = '{kind}' THEN {statement}; END IF; END");
        return new Trigger();
    }

    private static Task DropTriggerAsync() => ApiTestFactory.ExecuteAsync("DROP TRIGGER IF EXISTS on_save");

    private sealed class Trigger : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() => await DropTriggerAsync();
    }

    private const string Fail = "SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'broken'";

    [Test]
    [Arguments(ArtifactKind.RefinementJson)]
    [Arguments(ArtifactKind.SketchLayoutJson)]
    [Arguments(ArtifactKind.MapIntentJson)]
    public async Task A_write_that_fails_leaves_the_map_it_would_replace(string kind)
    {
        using var client = await StoredAsync();
        var before = await StoredMapsAsync();

        await using (await OnSaveOfAsync(kind, Fail))
        {
            var answered = await client.PutAsJsonAsync(Source, Body(16));
            await Assert.That(answered.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        }

        await Assert.That(await StoredMapsAsync()).IsEqualTo(before);
    }

    [Test]
    public async Task A_caller_that_hangs_up_leaves_the_map_it_would_replace()
    {
        using var client = await StoredAsync();
        var before = await StoredMapsAsync();

        await using (await OnSaveOfAsync(ArtifactKind.MapIntentJson, "DO SLEEP(3)"))
        {
            using var hangUp = new CancellationTokenSource(TimeSpan.FromSeconds(1.5));
            await Assert.That(async () => await client.PutAsJsonAsync(Source, Body(16), hangUp.Token))
                .Throws<OperationCanceledException>();
            // The server runs on after the caller left; give it past the sleep to finish.
            await Task.Delay(TimeSpan.FromSeconds(5));
        }

        await Assert.That(await StoredMapsAsync()).IsEqualTo(before);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_name_too_long_is_refused_before_anything_is_touched(bool inRequest)
    {
        using var client = await StoredAsync();
        var before = await StoredMapsAsync();
        var tooLong = new string('w', 256);

        var answered = await client.PutAsJsonAsync(Source,
            inRequest ? Body(16, name: tooLong) : Body(16, name: null, metaName: tooLong));

        await Assert.That(answered.StatusCode).IsEqualTo(HttpStatusCode.BadRequest)
            .Because(await answered.Content.ReadAsStringAsync());
        var finding = (await answered.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("findings")[0];
        await Assert.That(finding.GetProperty("field").GetString()).IsEqualTo(inRequest ? "name" : "intent.meta.name");
        await Assert.That(await StoredMapsAsync()).IsEqualTo(before);
    }

    [Test]
    public async Task A_replacement_that_lands_keeps_the_history_and_counts_on()
    {
        using var client = await StoredAsync();

        var answered = await client.PutAsJsonAsync(Source, Body(16));

        await Assert.That(answered.IsSuccessStatusCode).IsTrue().Because(await answered.Content.ReadAsStringAsync());
        await Assert.That((await answered.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("replaced").GetBoolean())
            .IsTrue();
        await using var db = new PgmDb(PgmDataOptions.ForConnectionString(ApiTestFactory.ConnectionString));
        await Assert.That((await db.Maps.SingleAsync()).Revision).IsGreaterThan(1);
        await Assert.That(await db.MapChanges.CountAsync()).IsEqualTo(2);
    }

    /// <summary>Sources stored side by side under slugs of their own all land: one write as long as this one must
    /// not lock out another map.</summary>
    [Test]
    public async Task Maps_replaced_side_by_side_all_land()
    {
        using var client = await StoredAsync();
        for (var round = 0; round < 4; round++)
        {
            var answered = await Task.WhenAll(Enumerable.Range(0, 8)
                .Select(n => client.PutAsJsonAsync($"/api/map/side-{n}/source", Body(12 + round, name: $"Side {n}"))));
            foreach (var one in answered)
                await Assert.That(one.IsSuccessStatusCode).IsTrue().Because(await one.Content.ReadAsStringAsync());
        }
    }

    [Test]
    public async Task A_world_import_that_fails_leaves_no_map()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var url = WorldUrlImportTests.Serve("/broken.zip", top: 4);

        await using (await OnSaveOfAsync(ArtifactKind.MapConfigJson, "DO SLEEP(3)"))
        {
            using var hangUp = new CancellationTokenSource(TimeSpan.FromSeconds(1.5));
            await Assert.That(async () => await client.PostAsJsonAsync("/api/map/import-url",
                new { url, slug = "broken" }, hangUp.Token)).Throws<OperationCanceledException>();
            await Task.Delay(TimeSpan.FromSeconds(5));
        }

        await using var db = new PgmDb(PgmDataOptions.ForConnectionString(ApiTestFactory.ConnectionString));
        await Assert.That(await db.Maps.CountAsync()).IsEqualTo(0);
    }
}
