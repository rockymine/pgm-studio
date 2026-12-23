namespace PgmStudio.Build.Composition.Shapes;

/// <summary>The words for how far a body encloses the empty ground beside it, by the directions that wall it.</summary>
public static class NegativeSpaceKinds
{
    /// <summary>Walled from at most one direction: outside space along a flat side, and no feature.</summary>
    public const string Open = "open";

    /// <summary>Walled from two directions — the corner an L wraps.</summary>
    public const string Notch = "notch";

    /// <summary>Walled from three, open toward one: a recess with a single mouth.</summary>
    public const string Bay = "bay";

    /// <summary>Enclosed outright — the ring's void, reached only by crossing something.</summary>
    public const string Hole = "hole";

    /// <summary>The four, in escalation order.</summary>
    public static readonly string[] All = [Open, Notch, Bay, Hole];

    /// <summary>The kind of a space walled from that many directions, a hole wherever it is enclosed.</summary>
    public static string Of(int wallDirections, bool enclosed) =>
        enclosed ? Hole : wallDirections >= 3 ? Bay : wallDirections == 2 ? Notch : Open;
}
