namespace PgmStudio.Vocabulary;

/// <summary>Why a team does not walk to a place it has to reach.</summary>
public static class WalkCauses
{
    /// <summary>No ground leads there, bridged or not.</summary>
    public const string NoGround = "no ground";

    /// <summary>The ground that leads there is closed to the team.</summary>
    public const string Closed = "closed to the team";

    /// <summary>The way there asks for more blocks than the spawn kit holds.</summary>
    public const string BeyondTheKit = "more blocks than the kit pays";

    /// <summary>Every cause.</summary>
    public static readonly string[] All = [NoGround, Closed, BeyondTheKit];
}
