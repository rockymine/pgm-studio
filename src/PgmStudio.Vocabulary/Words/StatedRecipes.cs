namespace PgmStudio.Vocabulary;

/// <summary>The words of a recipe an author states in the dressing of a layout, as named parts of blocks.</summary>
public static class StatedRecipes
{
    /// <summary>The kind of a recipe that holds parts of blocks.</summary>
    public const string Kind = "blocks";

    /// <summary>The kind of an object that is used as a bridge.</summary>
    public const string Bridge = "bridge";

    /// <summary>The kinds of piece built from blocks, a bridge being an object used as one.</summary>
    public static readonly string[] Kinds = [PieceKinds.House, PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Object, Bridge];

    /// <summary>The kind a piece stated as <paramref name="kind"/> is placed as.</summary>
    public static string KindOf(string kind) => kind == Bridge ? PieceKinds.Object : kind;

    /// <summary>What a piece stated as <paramref name="kind"/> is used for, or null.</summary>
    public static string? UseOf(string kind) => kind == Bridge ? Bridge : null;
}
