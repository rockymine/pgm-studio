namespace PgmStudio.Contracts;

/// <summary>What a liveness probe reads: that something answered, and that it was this something.</summary>
public sealed class HealthResponse
{
    /// <summary>Always <c>ok</c>.</summary>
    public string Status { get; init; } = "ok";

    /// <summary>Which service answered.</summary>
    public string Service { get; init; } = "pgm-studio";

    /// <summary>The first twelve letters of the commit that was built, or null.</summary>
    public string? Commit { get; init; }

    /// <summary>When that commit was made, or null.</summary>
    public DateTimeOffset? Committed { get; init; }

    /// <summary>What the last deploy said, with its time, or null off a deployed server.</summary>
    public string? Deploy { get; init; }
}
