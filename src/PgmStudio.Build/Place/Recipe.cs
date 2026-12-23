using PgmStudio.Minecraft.Palette;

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

/// <summary>What makes a piece's blocks: a function of what it states and of its material, answering its named parts in its own frame.</summary>
/// <param name="From">The type of settings it builds from.</param>
/// <param name="Of">Builds the stamp; a seed is one of the settings.</param>
public sealed record RecipeBuild(Type From, Func<object, BlockState?, Stamp> Of)
{
    /// <summary>A build from settings that hold everything it needs.</summary>
    public static RecipeBuild By<T>(Func<T, Stamp> build) => new(typeof(T), (settings, _) => build((T)settings));

    /// <summary>A build that lays the material of its piece.</summary>
    public static RecipeBuild By<T>(Func<T, BlockState?, Stamp> build) => new(typeof(T), (settings, material) => build((T)settings, material));
}

/// <summary>The word, the settings and the make of one kind of piece.</summary>
/// <param name="Word">The kind it builds, a <see cref="Vocabulary.PieceKinds"/> word.</param>
/// <param name="Settings">The types its statement may have, one a document.</param>
/// <param name="Size">Whether it takes a size.</param>
/// <param name="Built">What its blocks come from.</param>
/// <param name="Seeded">Whether a seed changes it.</param>
/// <param name="Build">What makes its blocks, or null where an operation still does.</param>
public sealed record Recipe(string Word, IReadOnlyList<Type> Settings, RecipeSize Size, RecipeForm Built, bool Seeded = false,
    RecipeBuild? Build = null);
