namespace PgmStudio.Vocabulary;

/// <summary>The words that name many things, so no id or style is read for them.</summary>
public static class ThingWords
{
    /// <summary>The places a mask reads across the ground.</summary>
    public static readonly string[] Places = [.. PlayRegions.All, BuildStages.GamePieces];

    /// <summary>The kinds whose blocks are laid before a paint rule runs, and the houses it paints after.</summary>
    public static readonly string[] Painted =
        [.. PieceKinds.OfTheGround, PieceKinds.Fluid, PieceKinds.Path, PieceKinds.House, PieceKinds.Enclosure];

    /// <summary>The words for whole things: the kinds, the uses and the places.</summary>
    public static readonly string[] Whole = [.. PieceKinds.All.Union(Places).Append(StatedRecipes.Bridge)];

    /// <summary>Every word, the parts among them.</summary>
    public static readonly string[] All = [.. Whole.Union(StampParts.All)];

    /// <summary>Whether <paramref name="word"/> is one of the lists' words.</summary>
    public static bool Listed(string word) => Array.IndexOf(All, word) >= 0;

    /// <summary>Whether a mask on <paramref name="side"/> reads <paramref name="word"/> from the lists and not as an id.</summary>
    public static bool ReadAsWord(string word, string? side) => Array.IndexOf(side == MaskSides.Across ? All : Whole, word) >= 0;

    /// <summary>Whether a place a paint rule may read stands before the ground is painted.</summary>
    public static bool PaintedPlace(string word) => word != PlayRegions.DrawnObject && Array.IndexOf(PlayRegions.All, word) >= 0;
}
