namespace PgmStudio.Build;

/// <summary>Whether a recipe takes a size.</summary>
public enum RecipeSize
{
    /// <summary>Built to the size its settings state.</summary>
    Scalable,

    /// <summary>Always one size.</summary>
    Fixed,
}

/// <summary>What a recipe builds its blocks from.</summary>
public enum RecipeForm
{
    /// <summary>Geometric shapes.</summary>
    Shapes,

    /// <summary>A function with a seed.</summary>
    SeededFunction,

    /// <summary>A list of blocks.</summary>
    BlockList,
}

/// <summary>The word, the settings and the make of one kind of piece.</summary>
/// <param name="Word">The kind it builds, a <see cref="Vocabulary.PieceKinds"/> word.</param>
/// <param name="Settings">The types its statement may have, one a document.</param>
/// <param name="Size">Whether it takes a size.</param>
/// <param name="Built">What its blocks come from.</param>
/// <param name="Seeded">Whether a seed changes it.</param>
public sealed record Recipe(string Word, IReadOnlyList<Type> Settings, RecipeSize Size, RecipeForm Built, bool Seeded = false);
