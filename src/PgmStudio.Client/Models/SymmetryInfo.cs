using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Models;

/// <summary>The words a screen shows for a symmetry mode.</summary>
public static class SymmetryInfo
{
    /// <summary>The name of a symmetry mode, short enough for an option (e.g. "Mirror X"); unknown/none → "No symmetry".</summary>
    public static string Label(string? mode) => mode switch
    {
        SymmetryModes.Rot90 => "Rotate 90°",
        SymmetryModes.Rot180 => "Rotate 180°",
        SymmetryModes.MirrorX => "Mirror X",
        SymmetryModes.MirrorZ => "Mirror Z",
        SymmetryModes.MirrorD1 => "Mirror ╲",
        SymmetryModes.MirrorD2 => "Mirror ╱",
        _ => "No symmetry",
    };

    /// <summary>What a symmetry mode does, as an option's note; none where the name says it.</summary>
    public static string? Note(string? mode) => mode switch
    {
        SymmetryModes.Rot90 => "Four quarters turn into each other.",
        SymmetryModes.Rot180 => "Two halves turn into each other.",
        SymmetryModes.MirrorX => "The left and right halves mirror each other.",
        SymmetryModes.MirrorZ => "The front and back halves mirror each other.",
        SymmetryModes.MirrorD1 or SymmetryModes.MirrorD2 => "The halves mirror each other across the diagonal.",
        _ => null,
    };

    /// <summary>A short inline label for prose (e.g. "90° rotational", "mirror"); unknown/none → "no".</summary>
    public static string ShortLabel(string? mode) => mode switch
    {
        SymmetryModes.Rot90 => "90° rotational",
        SymmetryModes.Rot180 => "180° rotational",
        SymmetryModes.MirrorX or SymmetryModes.MirrorZ or SymmetryModes.MirrorD1 or SymmetryModes.MirrorD2 => "mirror",
        _ => "no",
    };
}
