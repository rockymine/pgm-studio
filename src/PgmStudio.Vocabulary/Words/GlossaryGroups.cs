namespace PgmStudio.Vocabulary;

/// <summary>The subjects the glossary files its words under.</summary>
public static class GlossaryGroups
{
    /// <summary>A match, its modes, teams and how a map is laid out for them.</summary>
    public const string MapAndModes = "map and modes";

    /// <summary>The ground, the void and the layers a map is built of.</summary>
    public const string Ground = "ground";

    /// <summary>Routes, lengths, heights and what a player sees.</summary>
    public const string LinesAndDistances = "lines and distances";

    /// <summary>What is drawn and what reshapes it.</summary>
    public const string ShapesAndModifiers = "shapes and modifiers";

    /// <summary>What gives ground its blocks.</summary>
    public const string Paint = "paint";

    /// <summary>Houses and their parts.</summary>
    public const string Buildings = "buildings";

    /// <summary>What is placed on the ground.</summary>
    public const string Decoration = "decoration";

    /// <summary>Objectives, spawns and the rooms round them.</summary>
    public const string GoalsAndRooms = "goals and rooms";

    /// <summary>What the studio reports about a map.</summary>
    public const string Checks = "checks";

    /// <summary>The studio's tools, documents and people.</summary>
    public const string Studio = "studio";

    /// <summary>PGM's own files and elements.</summary>
    public const string Pgm = "PGM";

    /// <summary>Every group, in the order the page shows them.</summary>
    public static readonly string[] All =
    [
        MapAndModes, Ground, LinesAndDistances, ShapesAndModifiers, Paint, Buildings, Decoration, GoalsAndRooms, Checks,
        Studio, Pgm,
    ];
}
