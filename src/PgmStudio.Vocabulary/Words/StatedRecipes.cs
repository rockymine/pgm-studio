namespace PgmStudio.Vocabulary;

/// <summary>The words of a recipe an author states in the dressing of a layout, as named parts of blocks.</summary>
public static class StatedRecipes
{
    /// <summary>The kind of the style entry that holds one, and of the placement that names it.</summary>
    public const string Kind = "recipe";

    /// <summary>The labels one takes; the piece it is placed as has the label for its kind.</summary>
    public static readonly string[] Labels = [PieceKinds.House, PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Object];
}
