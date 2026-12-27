namespace PgmStudio.Vocabulary;

/// <summary>The words of a recipe an author states in the dressing of a layout, as named parts of blocks.</summary>
public static class StatedRecipes
{
    /// <summary>The kind of the style entry that holds one, and of the placement that names it.</summary>
    public const string Kind = "recipe";

    /// <summary>The label of an object a road is led across.</summary>
    public const string Bridge = "bridge";

    /// <summary>The labels one takes, a bridge being an object used as one.</summary>
    public static readonly string[] Labels = [PieceKinds.House, PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Object, Bridge];

    /// <summary>The kind of piece a recipe of <paramref name="label"/> is placed as.</summary>
    public static string KindOf(string label) => label == Bridge ? PieceKinds.Object : label;

    /// <summary>What the piece of a recipe of <paramref name="label"/> is used for, or null.</summary>
    public static string? UseOf(string label) => label == Bridge ? Bridge : null;
}
