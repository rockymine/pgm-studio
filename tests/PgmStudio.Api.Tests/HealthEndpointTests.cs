using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PgmStudio.Api.Tests;

/// <summary>Smoke test: the host boots, FastEndpoints routing is live, and /api/health responds.</summary>
[NotInParallel("api-db")]
public sealed class HealthEndpointTests
{
    [Test]
    public async Task Health_returns_ok()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var resp = await client.GetAsync("/api/health");

        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK);

        var body = await resp.Content.ReadFromJsonAsync<HealthDto>();
        await Assert.That(body).IsNotNull();
        await Assert.That(body!.Status).IsEqualTo("ok");
        await Assert.That(body.Service).IsEqualTo("pgm-studio");
    }

    [Test]
    public async Task Health_says_which_commit_runs_and_what_the_last_deploy_said()
    {
        var file = Path.GetTempFileName();
        await File.WriteAllTextAsync(file, "2026-01-01T00:00Z failed: abc, the migration failed\n");
        try
        {
            var body = await HealthWithSaysAt(file);

            await Assert.That(body.Deploy).IsEqualTo("2026-01-01T00:00Z failed: abc, the migration failed");
            await Assert.That(body.Commit).Matches("^[0-9a-f]{12}$");
            await Assert.That(body.Committed).IsNotNull();
        }
        finally { File.Delete(file); }
    }

    [Test]
    public async Task Health_says_nothing_of_a_deploy_without_the_file()
    {
        var body = await HealthWithSaysAt(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));

        await Assert.That(body.Deploy).IsNull();
    }

    private static async Task<HealthDto> HealthWithSaysAt(string file)
    {
        using var factory = ApiTestFactory.Shared.WithWebHostBuilder(builder => builder.UseSetting("Deploy:Says", file));
        using var client = factory.CreateClient();
        return (await client.GetFromJsonAsync<HealthDto>("/api/health"))!;
    }

    private sealed record HealthDto(string Status, string Service, string? Commit, DateTimeOffset? Committed, string? Deploy);
}
