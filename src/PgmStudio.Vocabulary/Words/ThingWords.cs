namespace PgmStudio.Vocabulary;

/// <summary>The words that name many things, so no id or recipe is read for them.</summary>
public static class ThingWords
{
    /// <summary>The places a mask reads across the ground.</summary>
    public static readonly string[] Places = [.. PlayRegions.All, BuildStages.GamePieces];

    /// <summary>The kinds whose blocks are laid before a paint rule runs, and the houses it paints after.</summary>
    public static readonly string[] Painted =
        [.. PieceKinds.OfTheGround, PieceKinds.Fluid, PieceKinds.Path, PieceKinds.House, PieceKinds.Enclosure];

    /// <summary>Every word: the kinds, the uses and the places.</summary>
    public static readonly string[] All = [.. PieceKinds.All.Union(Places).Append(StatedRecipes.Bridge)];

    /// <summary>A placement line's word for every piece but the thing itself and the ground.</summary>
    public const string OtherPieces = "other pieces";

    /// <summary>A placement line's word for every block of the thing.</summary>
    public const string Whole = "whole";

    /// <summary>Whether <paramref name="word"/> is one of the lists' words.</summary>
    public static bool Listed(string word) => Array.IndexOf(All, word) >= 0;

    /// <summary>Whether a place a paint rule may read stands before the ground is painted.</summary>
    public static bool PaintedPlace(string word) => word != PlayRegions.DrawnObject && Array.IndexOf(PlayRegions.All, word) >= 0;
}
