using System.Globalization;
using System.Reflection;
using FastEndpoints;
using PgmStudio.Contracts;

namespace PgmStudio.Api.Endpoints;

/// <summary>Answers that the studio is up, with the version that runs.</summary>
[Operation(Area.Studio, "Say the studio is up and which version runs")]
public sealed class HealthEndpoint(IConfiguration configuration) : EndpointWithoutRequest<HealthResponse>
{
    private const string DefaultSays = "/var/lib/pgm-studio-deploy/says";

    private static readonly string? Commit = CommitOf(typeof(HealthEndpoint).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    private static readonly DateTimeOffset? Committed = DateOf(typeof(HealthEndpoint).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(entry => entry.Key == "CommitDate")?.Value);

    public override void Configure()
    {
        Get("/health");
    }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(new HealthResponse { Commit = Commit, Committed = Committed, Deploy = Says() }, ct);

    private static string? CommitOf(string? version)
    {
        if (version?.Split('+') is not [_, var commit]) return null;
        return commit[..Math.Min(commit.Length, 12)];
    }

    private static DateTimeOffset? DateOf(string? stamped) =>
        DateTimeOffset.TryParse(stamped, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private string? Says()
    {
        try { return File.ReadAllText(configuration["Deploy:Says"] ?? DefaultSays).Trim(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }
}
