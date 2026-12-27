using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.ScoreBoxes;

/// <summary>What a score box is built of: local x along its door, z out of it, y from its floor up.</summary>
public static class ScoreBoxRecipe
{
    /// <summary>The longest passage cut from the box out to the face of its wall, the row of cobweb included.</summary>
    public const int MaxPassage = 4;

    /// <summary>The box, closed in bedrock where nothing stands, with a passage out and cobweb in its door.</summary>
    public static Stamp Build(ScoreBoxSettings score)
    {
        var size = score.Size;
        var passage = Passage(size, score.Standing);
        var recess = new ColumnRect(0, -size.Depth, size.Width, passage);
        var hollow = recess.Box(0, size.Height - 1);
        var floor = recess.Box(-1, -1);
        return new Stamp([
            StampPart.Of(StampParts.Wall, Shell(size, passage).Blocks().Where(at =>
                !hollow.Contains(at.X, at.Y, at.Z) && !floor.Contains(at.X, at.Y, at.Z) && !score.Standing.Contains(at)), Blocks.Bedrock),
            StampPart.Of(StampParts.Floor, floor.Blocks(), TeamColours.Dyed(Blocks.StainedClay, score.Color)),
            StampPart.Of(StampParts.Air, hollow.Blocks().Where(at => !IsDoor(at)), Blocks.Air),
            StampPart.Of(StampParts.Door, hollow.Blocks().Where(at => IsDoor(at)), Blocks.Cobweb),
        ]);
    }

    /// <summary>Everything a box of a size may reach, for whoever reads what stands there.</summary>
    public static IEnumerable<BlockPlace> Reach(BlockSize size) => Shell(size, MaxPassage + 1).Blocks().Select(at => (BlockPlace)at);

    /// <summary>The rows from a box out to the first open one, at least the one its cobweb stands in.</summary>
    public static int Passage(BlockSize size, IReadOnlySet<BlockPlace> standing) =>
        Math.Max(1, Enumerable.Range(0, MaxPassage + 1)
            .FirstOrDefault(row => !new ColumnRect(0, row, size.Width, row + 1).Box(0, size.Height - 1).Blocks().Any(at => standing.Contains(at))));

    private static BlockCuboid Shell(BlockSize size, int passage) =>
        new ColumnRect(-1, -size.Depth - 1, size.Width + 1, passage).Box(-1, size.Height);

    private static bool IsDoor(BlockPlace at) => at is { Y: 0, Z: 0 };
}
