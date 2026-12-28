namespace PgmStudio.Vocabulary;

/// <summary>The words that name many things, so no id or recipe is read for them.</summary>
public static class ThingWords
{
    /// <summary>The columns without any block, which a paint rule looks for beside the ground.</summary>
    public const string Void = "void";

    /// <summary>The places a mask reads across the ground.</summary>
    public static readonly string[] Places = [.. PlayRegions.All, BuildStages.GamePieces];

    /// <summary>The kinds a paint rule paints block for block, one by its id or every one by the kind.</summary>
    public static readonly string[] Placed = [.. PieceKinds.StandingOnGround, PieceKinds.Cloud];

    /// <summary>The kinds a paint rule may look for: ground, what lies with it, placed things.</summary>
    public static readonly string[] Painted = [.. PieceKinds.OfTheGround, PieceKinds.Fluid, PieceKinds.Path, PieceKinds.Enclosure, Void, .. Placed];

    /// <summary>Every word: the kinds, the uses and the places.</summary>
    public static readonly string[] All = [.. PieceKinds.All.Union(Places).Append(StatedRecipes.Bridge).Append(Void)];

    /// <summary>A placement line's word for every piece but the thing itself and the ground.</summary>
    public const string OtherPieces = "other pieces";

    /// <summary>A placement line's word for every block of the thing.</summary>
    public const string Whole = "whole";

    /// <summary>Whether <paramref name="word"/> is one of the lists' words.</summary>
    public static bool Listed(string word) => Array.IndexOf(All, word) >= 0;

    /// <summary>Whether a place a paint rule may read stands before the ground is painted.</summary>
    public static bool PaintedPlace(string word) => word != PlayRegions.DrawnObject && Array.IndexOf(PlayRegions.All, word) >= 0;
}
