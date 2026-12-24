namespace PgmStudio.Export.Authors.Composition;

/// <summary>Where a compose attempt ends.</summary>
public enum AttemptStage
{
    /// <summary>No boxes fit the team's land.</summary>
    Boxes,

    /// <summary>A box takes no form.</summary>
    Forms,

    /// <summary>A wool room has no space for its redstone line.</summary>
    Rooms,

    /// <summary>The land built lies outside the budget.</summary>
    Land,

    /// <summary>No crossing fits the front.</summary>
    Crossing,

    /// <summary>The board fails the gate.</summary>
    Gate,
}

/// <summary>One dropped compose attempt.</summary>
/// <param name="Request">The board asked for.</param>
/// <param name="Attempt">Its number, from 0.</param>
/// <param name="Stage">Where it ended.</param>
/// <param name="Rule">The rule the gate cites, or null.</param>
/// <param name="Says">What was read, in words, or null.</param>
/// <param name="Subjects">The things named.</param>
public sealed record RejectRecord(ComposeRequest Request, int Attempt, AttemptStage Stage, string? Rule = null, string? Says = null, IReadOnlyList<string>? Subjects = null);

/// <summary>Takes every attempt a compose run drops.</summary>
public interface IComposeRejectSink
{
    /// <summary>Takes one dropped attempt.</summary>
    void Reject(RejectRecord record);
}
