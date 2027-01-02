using PgmStudio.Build.Recipes.Trees;
using System.Text.Json.Serialization;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A recipe the document states itself: its parts, laid in their order.</summary>
public sealed record BlocksRecipe : PieceRecipe
{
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
    public static BlocksRecipe TreeOf(IReadOnlyList<int[]>? body, string? builder = null, WorldCut? cut = null)
    {
        var rows = BlockRow.Of(body).Where(row => row.Id != Minecraft.Palette.Blocks.Air).DistinctBy(row => row.At).ToList();
        var foot = rows.Select(row => row.At.Y).DefaultIfEmpty().Min();
        var underLeaves = rows.Where(row => TreeRecipe.IsLeaf(row.Id)).Select(row => row.At.Y).DefaultIfEmpty(int.MaxValue).Min();
        var wood = rows.Where(row => !TreeRecipe.IsLeaf(row.Id)).Select(row => row.At).ToHashSet();
        bool OnTheFoot(BlockPlace at) => Enumerable.Range(foot, at.Y - foot + 1).All(y => wood.Contains(at with { Y = y }));
        string PartOf(BlockRow row) => row.At.Y == foot ? StampParts.Foot
            : wood.Contains(row.At) && (row.At.Y < underLeaves || OnTheFoot(row.At)) ? StampParts.Trunk : StampParts.Crown;
        return new BlocksRecipe
        {
            Builder = builder, Cut = cut,
            Parts = [.. rows.GroupBy(PartOf).Select(part => new StatedPart(part.Key, [.. part.Select(row => row.Numbers)]))],
        };
    }
}

/// <summary>Where in a world a recipe was cut: the world's folder, its foot there, and when.</summary>
/// <param name="World">The folder of the world.</param>
/// <param name="X">The column of the foot, west to east.</param>
/// <param name="Y">The course of the foot.</param>
/// <param name="Z">The column of the foot, north to south.</param>
/// <param name="At">When it was cut.</param>
public sealed record WorldCut(string World, int X, int Y, int Z, DateTime? At = null);
