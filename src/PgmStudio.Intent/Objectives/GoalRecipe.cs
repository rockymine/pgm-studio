using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Intent;

/// <summary>The blocks of a goal's recipe as they stand about the goal's column.</summary>
/// <param name="Parts">The parts, first to last, in the recipe's own frame.</param>
/// <param name="Turn">How the frame is turned about the column.</param>
public sealed record GoalRecipe(IReadOnlyList<StatedPart> Parts, Turn Turn = Turn.None)
{
    /// <summary>The blocks in the recipe's own frame, air left out.</summary>
    public IEnumerable<BlockRow> Cells => Parts.SelectMany(part => part.Cells).Where(row => row.Id != 0);

    /// <summary>The blocks' extent in the turned frame, about the column the recipe's 0, 0 stands on.</summary>
    public BlockCuboid Bounds
    {
        get
        {
            var turned = Cells.Select(row => (Turn.Direction(row.At.X, row.At.Z), row.At.Y)).ToList();
            return turned.Count == 0 ? BlockCuboid.FromLast(0, 0, 0, 0, 0, 0)
                : BlockCuboid.FromLast(turned.Min(cell => cell.Item1.Dx), turned.Min(cell => cell.Y), turned.Min(cell => cell.Item1.Dz),
                    turned.Max(cell => cell.Item1.Dx), turned.Max(cell => cell.Y), turned.Max(cell => cell.Item1.Dz));
        }
    }

    /// <summary>The columns the recipe takes where its 0, 0 stands on <paramref name="column"/>.</summary>
    public ColumnRect FootprintAt(Column column) => Bounds.Footprint.Shifted(column.X, column.Z);

    /// <summary>The blocks of one block id.</summary>
    public int Count(int id) => Cells.Count(row => row.Id == id);

    /// <summary>The blocks <paramref name="match"/> selects that a player can break.</summary>
    public int Count(IReadOnlyList<(int Id, int? Data)> match) =>
        Cells.Count(row => row.Id != Blocks.Bedrock && match.Selects(row.Id, row.Data));

    /// <summary>The material match of the block the recipe holds most of that a player can break, or null.</summary>
    public string? Majority
    {
        get
        {
            var held = Cells.Where(row => row.Id != Blocks.Bedrock && Blocks.At(row.Id, row.Data) is not null)
                .GroupBy(row => (row.Id, row.Data)).OrderByDescending(group => group.Count()).FirstOrDefault()?.Key;
            if (held is not { } block) return null;
            var word = DestroyableMaterials.All.FirstOrDefault(offered => Blocks.FromMaterial(offered) == (block.Id, block.Data))
                ?? Blocks.MaterialOf(new BlockState(block.Id, block.Data));
            return !word.Contains(':') && Cells.Any(row => row.Id == block.Id && row.Data != block.Data) ? $"{word}:{block.Data}" : word;
        }
    }

    /// <summary>The recipe turned further by <paramref name="turn"/>.</summary>
    public GoalRecipe Turned(Turn turn) => this with { Turn = Turn.Then(turn) };
}
