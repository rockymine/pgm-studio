using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Stamping;

namespace PgmStudio.Build.Place;

/// <summary>The score box: a recess with a coloured floor and a cobweb door, closed by a wall where nothing stands.</summary>
public static class ScoreBoxStamper
{
    /// <summary>The longest passage cut from the box out to the face of the wall it is set back in.</summary>
    public const int MaxPassage = 4;

    /// <summary>The recipe of a box: local x along its door, z out of it, y from its floor up.</summary>
    /// <param name="size">The box, its width along the door.</param>
    /// <param name="passage">How many blocks its door is set back.</param>
    /// <param name="color">The clay damage of its floor.</param>
    /// <param name="stands">Whether a block stands at a position already.</param>
    public static Stamp Box(BlockSize size, int passage, int color, Func<(int X, int Y, int Z), bool> stands)
    {
        var recess = new ColumnRect(0, -size.Depth, size.Width, passage);
        var hollow = recess.Box(0, size.Height - 1);
        var shell = new ColumnRect(-1, -size.Depth - 1, size.Width + 1, passage).Box(-1, size.Height);
        var floor = recess.Box(-1, -1);
        return new Stamp([
            StampPart.Of(StampParts.Wall, shell.Blocks().Where(at => !hollow.Contains(at.X, at.Y, at.Z) && !floor.Contains(at.X, at.Y, at.Z) && !stands(at)),
                Blocks.StoneBricks),
            StampPart.Of(StampParts.Floor, floor.Blocks(), Blocks.StainedClay, color),
            StampPart.Of(StampParts.Air, hollow.Blocks().Where(at => !IsDoor(at)), Blocks.Air),
            StampPart.Of(StampParts.Door, hollow.Blocks().Where(IsDoor), Blocks.Cobweb),
        ]);
    }

    /// <summary>The blocks from the door of a box to the first open row, or 0 where none is near.</summary>
    /// <param name="size">The box, its width along the door.</param>
    /// <param name="stands">Whether a block stands at a position of the recipe.</param>
    public static int Passage(BlockSize size, Func<(int X, int Y, int Z), bool> stands) =>
        Enumerable.Range(0, MaxPassage + 1)
            .FirstOrDefault(row => new ColumnRect(0, row, size.Width, row + 1).Box(0, size.Height - 1).Blocks().All(at => !stands(at)));

    private static bool IsDoor((int X, int Y, int Z) at) => at is { Y: 0, Z: -1 };
}
