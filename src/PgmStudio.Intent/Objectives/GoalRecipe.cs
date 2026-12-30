using PgmStudio.Geom;
using PgmStudio.World;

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

    /// <summary>The blocks <paramref name="materials"/> selects that a player can break.</summary>
    public int Count(string materials) => CountedBlocks.Count(Held, materials);

    /// <summary>The material match of the block the recipe holds most of that a player can break, or null.</summary>
    public string? Majority => CountedBlocks.Majority([.. Held]);

    private IEnumerable<(int Id, int Data)> Held => Cells.Select(row => (row.Id, row.Data));

    /// <summary>The lava blocks in the turned frame's extent, empty without lava.</summary>
    public BlockCuboid? LavaBounds
    {
        get
        {
            var lava = Cells.Where(row => HeldLava.IsLava(row.Id)).Select(row => (Turn.Direction(row.At.X, row.At.Z), row.At.Y)).ToList();
            return lava.Count == 0 ? null
                : BlockCuboid.FromLast(lava.Min(cell => cell.Item1.Dx), lava.Min(cell => cell.Y), lava.Min(cell => cell.Item1.Dz),
                    lava.Max(cell => cell.Item1.Dx), lava.Max(cell => cell.Y), lava.Max(cell => cell.Item1.Dz));
        }
    }

    /// <summary>The number of lava blocks.</summary>
    public int Lava => Cells.Count(row => HeldLava.IsLava(row.Id));

    /// <summary>The lava blocks with a side or the bottom open.</summary>
    public int OpenLava => HeldLava.Open([.. Cells.Select(row => (row.At, row.Id))]);

    /// <summary>The recipe turned further by <paramref name="turn"/>.</summary>
    public GoalRecipe Turned(Turn turn) => this with { Turn = Turn.Then(turn) };
}
