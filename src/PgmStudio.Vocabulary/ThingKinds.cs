namespace PgmStudio.Vocabulary;

/// <summary>
/// What a thing on a board is: one id and one of these words for every structure, prop and schematic, whether a
/// sketch states it or the build derives it. The sketch names the thing a layer belongs to, the build record names
/// the thing that laid a column, and a render isolates one kind by it.
/// </summary>
public static class ThingKinds
{
    /// <summary>A game piece the build stamps or derives from what the author states: a room, a wall, a monument,
    /// an enclosure.</summary>
    public const string Structure = "structure";

    /// <summary>A decorative thing with variables of its own, which brings its own paint and is never painted
    /// over: a tree grown from a species, a boulder.</summary>
    public const string Prop = "prop";

    /// <summary>A fixed block body placed by its id and only turned: a hand-built tree, a ship, a statue.</summary>
    public const string Schematic = "schematic";

    /// <summary>Every kind.</summary>
    public static readonly string[] All = [Structure, Prop, Schematic];
}
