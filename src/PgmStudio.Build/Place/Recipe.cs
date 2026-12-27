using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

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
/// <param name="NeedsMaterial">Whether a piece without a material cannot be built.</param>
public sealed record RecipeBuild(Type From, Func<object, BlockState?, Stamp> Of, bool NeedsMaterial = false)
{
    /// <summary>A build from settings that hold everything it needs.</summary>
    public static RecipeBuild By<T>(Func<T, Stamp> build) => new(typeof(T), (settings, _) => build((T)settings));

    /// <summary>A build that lays the material its piece may have.</summary>
    public static RecipeBuild By<T>(Func<T, BlockState?, Stamp> build) => new(typeof(T), (settings, material) => build((T)settings, material));

    /// <summary>A build that lays the material every piece of it has.</summary>
    public static RecipeBuild InMaterial<T>(Func<T, BlockState, Stamp> build) => new(typeof(T), (settings, material) => build((T)settings, material!.Value), true);
}

/// <summary>What a recipe is told once the site is read.</summary>
/// <param name="Settings">What it builds from.</param>
/// <param name="At">Where it stands, or null as read.</param>
/// <param name="Ground">The log whose ground counts, or null for the current one.</param>
/// <param name="Built">What the recipe built, where the reading asked it already, or null.</param>
public sealed record SiteReading(object Settings, Placement? At = null, WorldProvenance? Ground = null, Stamp? Built = null);

/// <summary>The word, the settings and the make of one kind of piece.</summary>
/// <param name="Word">The kind it builds, a <see cref="Vocabulary.PieceKinds"/> word.</param>
/// <param name="Settings">The types its statement may have, one a document.</param>
/// <param name="Size">Whether it takes a size.</param>
/// <param name="Built">What its blocks come from.</param>
/// <param name="Seeded">Whether a seed changes it.</param>
/// <param name="Build">What makes its blocks, or null where an operation still does.</param>
/// <param name="Reads">What it takes from the site, or null for nothing.</param>
/// <param name="Asks">What its copies are asked in order, or null.</param>
/// <param name="Notes">What is noted once the copies are laid, or null.</param>
/// <param name="SaysOfTheRefused">Whether complaints are told of a refused thing too.</param>
public sealed record Recipe(string Word, IReadOnlyList<Type> Settings, RecipeSize Size, RecipeForm Built, bool Seeded = false,
    RecipeBuild? Build = null, Func<BuildSite, Piece, SiteReading?>? Reads = null,
    IReadOnlyList<Question>? Asks = null, Action<BuildSite, IReadOnlyList<Piece>, IReadOnlyList<ReadyPiece>>? Notes = null,
    bool SaysOfTheRefused = false);

/// <summary>Settings that name the layer their piece stands on.</summary>
public interface IOnLayer
{
    /// <summary>The layer, or null for the ground.</summary>
    string? Layer { get; }
}

/// <summary>A number of courses in one column.</summary>
/// <param name="At">The column, in the piece's own frame.</param>
/// <param name="Course">The course, or how many.</param>
public readonly record struct ColumnCourse(Column At, int Course);
