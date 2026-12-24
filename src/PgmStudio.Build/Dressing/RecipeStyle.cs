using System.Text.Json.Serialization;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Dressing;

/// <summary>A recipe the document states itself: its label and its parts, laid in their order.</summary>
public sealed record RecipeStyle : PropStyle
{
    /// <summary>What it is, a <see cref="StatedRecipes.Labels"/> word.</summary>
    [WordSet(typeof(StatedRecipes), nameof(StatedRecipes.Labels))]
    public string Label { get; init; } = PieceKinds.Object;

    /// <summary>Who built it, as a Minecraft name; a map it stands on credits them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Builder { get; init; }

    /// <summary>Where in a world it was cut, or null for one built by hand.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WorldCut? Cut { get; init; }

    /// <summary>Its parts, first to last.</summary>
    public IReadOnlyList<StatedPart> Parts { get; init; } = [];

    /// <summary>Every block of every part.</summary>
    [JsonIgnore] public IEnumerable<BlockRow> Blocks => Parts.SelectMany(part => part.Cells);

    /// <summary>How many courses it stands, or nought without a block.</summary>
    [JsonIgnore] public int Courses => BlockRow.Courses(Blocks);

    /// <summary>The first place its parts state a block at a second time, or null.</summary>
    public BlockPlace? Twice()
    {
        var seen = new HashSet<BlockPlace>();
        return Blocks.Select(row => (BlockPlace?)row.At).FirstOrDefault(at => !seen.Add(at!.Value));
    }

    /// <summary>A tree cut out of a world as a recipe: its foot, its trunk and its crown.</summary>
    /// <param name="body">Its blocks as <c>[x, y, z, id, data]</c> rows round its foot.</param>
    /// <param name="builder">Who built it, or null.</param>
    /// <param name="cut">Where it was cut, or null.</param>
    public static RecipeStyle TreeOf(IReadOnlyList<int[]>? body, string? builder = null, WorldCut? cut = null)
    {
        var rows = BlockRow.Of(body).Where(row => row.Id != Minecraft.Palette.Blocks.Air).DistinctBy(row => row.At).ToList();
        var foot = rows.Select(row => row.At.Y).DefaultIfEmpty().Min();
        var underLeaves = rows.Where(row => TreeRecipe.IsLeaf(row.Id)).Select(row => row.At.Y).DefaultIfEmpty(int.MaxValue).Min();
        var wood = rows.Where(row => !TreeRecipe.IsLeaf(row.Id)).Select(row => row.At).ToHashSet();
        bool OnTheFoot(BlockPlace at) => Enumerable.Range(foot, at.Y - foot + 1).All(y => wood.Contains(at with { Y = y }));
        string PartOf(BlockRow row) => row.At.Y == foot ? StampParts.Foot
            : wood.Contains(row.At) && (row.At.Y < underLeaves || OnTheFoot(row.At)) ? StampParts.Trunk : StampParts.Crown;
        return new RecipeStyle
        {
            Label = PieceKinds.Tree, Builder = builder, Cut = cut,
            Parts = [.. rows.GroupBy(PartOf).Select(part => new StatedPart(part.Key, [.. part.Select(row => row.Numbers)]))],
        };
    }
}

/// <summary>One part of a stated recipe.</summary>
/// <param name="Name">Its name, which the build record keeps.</param>
/// <param name="Blocks">Its blocks as <c>[x, y, z, id, data]</c> rows round the recipe's middle, <c>y</c> 0 on the ground.</param>
public sealed record StatedPart(string Name, IReadOnlyList<int[]> Blocks)
{
    /// <summary>The rows as blocks.</summary>
    [JsonIgnore] public IEnumerable<BlockRow> Cells => BlockRow.Of(Blocks);
}

/// <summary>One row of a block list.</summary>
/// <param name="At">Where the block stands in its list's own frame.</param>
/// <param name="Id">The block's id.</param>
/// <param name="Data">The block's data value.</param>
public readonly record struct BlockRow(BlockPlace At, int Id, int Data)
{
    /// <summary>The row as a document states it.</summary>
    public int[] Numbers => [At.X, At.Y, At.Z, Id, Data];

    /// <summary>The rows that carry five numbers; a shorter one is left out.</summary>
    public static IEnumerable<BlockRow> Of(IReadOnlyList<int[]>? rows) =>
        (rows ?? []).Where(row => row.Length >= 5).Select(row => new BlockRow((row[0], row[1], row[2]), row[3], row[4]));

    /// <summary>How many courses the rows span, or nought without one.</summary>
    public static int Courses(IEnumerable<BlockRow> rows)
    {
        var courses = rows.Select(row => row.At.Y).ToList();
        return courses.Count > 0 ? courses.Max() - courses.Min() + 1 : 0;
    }
}

/// <summary>Where in a world a recipe was cut: the world's folder, its foot there, and when.</summary>
public sealed record WorldCut(string World, int X, int Y, int Z, DateTime? At = null);
