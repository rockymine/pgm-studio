namespace PgmStudio.Vocabulary;

/// <summary>The stages of a build, one word a step.</summary>
public static class BuildStages
{
    /// <summary>The ground the drawn shapes, the modifiers and the enclosures make.</summary>
    public const string Ground = "ground";

    /// <summary>The rooms, walls, goals and markers a match is played with.</summary>
    public const string GamePieces = "game pieces";

    /// <summary>The paint that finishes the ground.</summary>
    public const string Paint = "paint";

    /// <summary>The tunnels, chambers and shafts cut into the finished ground.</summary>
    public const string Caves = "caves";

    /// <summary>The water and lava filled into the ground.</summary>
    public const string Fluids = "fluids";

    /// <summary>Everything placed on the finished ground, the snow and the observer stand among it.</summary>
    public const string Populate = "populate";

    /// <summary>Every stage, in build order.</summary>
    public static readonly string[] All = [Ground, GamePieces, Paint, Caves, Fluids, Populate];
}
