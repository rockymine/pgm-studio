using System.Reflection;
using FastEndpoints;

namespace PgmStudio.Api.Endpoints;

/// <summary>Answers that the studio is up, with the version that runs.</summary>
[Operation(Area.Studio, "Say the studio is up and which version runs")]
public sealed class HealthEndpoint(IConfiguration configuration) : EndpointWithoutRequest<HealthResponse>
{
    private const string DefaultSays = "/var/lib/pgm-studio-deploy/says";

    private static readonly string? Commit = CommitOf(typeof(HealthEndpoint).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    public override void Configure()
    {
        Get("/health");
    }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(new HealthResponse { Commit = Commit, Deploy = Says() }, ct);

    private static string? CommitOf(string? version)
    {
        if (version?.Split('+') is not [_, var commit]) return null;
        return commit[..Math.Min(commit.Length, 12)];
    }

    private string? Says()
    {
        try { return File.ReadAllText(configuration["Deploy:Says"] ?? DefaultSays).Trim(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }
}

/// <summary>What a liveness probe reads: that something answered, and that it was this something.</summary>
public sealed class HealthResponse
{
    /// <summary>Always <c>ok</c>.</summary>
    public string Status { get; init; } = "ok";

    /// <summary>Which service answered.</summary>
    public string Service { get; init; } = "pgm-studio";

    /// <summary>The first twelve letters of the commit that was built, or null.</summary>
    public string? Commit { get; init; }

    /// <summary>What the last deploy said, with its time, or null off a deployed server.</summary>
    public string? Deploy { get; init; }
}
