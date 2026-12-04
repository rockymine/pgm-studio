using PgmStudio.Domain;

namespace PgmStudio.Pgm.Stepwise;

/// <summary>The blocks of a stepwise ground while its steps run, each with the one step that owns it, stored over
/// the board's drawn part. Every read takes a world position and folds it onto the drawn part
/// (<see cref="StepwiseBoard.Fold"/>), so a step reads and writes the whole board and every image agrees. A step
/// writes through its <see cref="StepWriter"/>.</summary>
public sealed class GroundVolume
{
    /// <summary>The block every course of ground is laid in.</summary>
    public static readonly (int Id, int Data) Stone = (1, 0);

    /// <summary>The block the board's lowest course is laid in under ground.</summary>
    public static readonly (int Id, int Data) Bedrock = (7, 0);

    /// <summary>The owner of a block no step owns.</summary>
    public const int Nobody = -1;

    private readonly byte[] blocks;
    private readonly short[] owners;
    private readonly List<(int Id, int Data)> palette = [(0, 0)];
    private readonly Dictionary<(int Id, int Data), byte> indexOf = new() { [(0, 0)] = 0 };

    /// <summary>An empty volume over <paramref name="board"/>.</summary>
    public GroundVolume(StepwiseBoard board)
    {
        Board = board;
        var count = (long)board.Drawn.Width * board.Drawn.Depth * board.Height;
        blocks = new byte[count];
        owners = new short[count];
        Array.Fill(owners, (short)Nobody);
    }

    /// <summary>The board the volume is laid over.</summary>
    public StepwiseBoard Board { get; }

    /// <summary>The block each palette index stands for, in the order first written; index 0 is air.</summary>
    public IReadOnlyList<(int Id, int Data)> Palette => palette;

    /// <summary>The block at a world position; air off the board.</summary>
    public (int Id, int Data) BlockAt(int x, int y, int z) => IndexOf(x, y, z) is { } index ? palette[blocks[index]] : (0, 0);

    /// <summary>The index in the record of the step that owns the block at a world position, or
    /// <see cref="Nobody"/>.</summary>
    public int OwnerAt(int x, int y, int z) => IndexOf(x, y, z) is { } index ? owners[index] : Nobody;

    /// <summary>Whether a block stands at a world position.</summary>
    public bool Solid(int x, int y, int z) => BlockAt(x, y, z).Id != 0;

    /// <summary>The highest course at or below <paramref name="y"/> in the column at (x, z) that holds a block, or
    /// one under the board's bottom where none does.</summary>
    public int GroundBelow(int x, int y, int z)
    {
        for (var course = Math.Min(y, Board.Bottom + Board.Height - 1); course >= Board.Bottom; course--)
            if (Solid(x, course, z)) return course;
        return Board.Bottom - 1;
    }

    /// <summary>The highest course in the column at (x, z) that holds a block, or one under the board's bottom.</summary>
    public int Top(int x, int z) => GroundBelow(x, Board.Bottom + Board.Height - 1, z);

    /// <summary>Where a world position is stored, or null off the board.</summary>
    internal long? IndexOf(int x, int y, int z)
    {
        if (y < Board.Bottom || y >= Board.Bottom + Board.Height || Board.Fold(x, z) is not var (fx, fz)) return null;
        return ((long)(fx - Board.Drawn.MinX) * Board.Drawn.Depth + (fz - Board.Drawn.MinZ)) * Board.Height + y - Board.Bottom;
    }

    /// <summary>The drawn position stored at <paramref name="index"/>.</summary>
    internal (int X, int Y, int Z) PositionOf(long index)
    {
        var y = (int)(index % Board.Height);
        var column = index / Board.Height;
        return (Board.Drawn.MinX + (int)(column / Board.Drawn.Depth), Board.Bottom + y,
                Board.Drawn.MinZ + (int)(column % Board.Drawn.Depth));
    }

    internal short Owner(long index) => owners[index];

    internal void Set(long index, (int Id, int Data) block, short owner)
    {
        if (!indexOf.TryGetValue(block, out var at))
        {
            if (palette.Count == 256) throw new InvalidOperationException("a stepwise ground holds at most 256 kinds of block");
            at = (byte)palette.Count;
            palette.Add(block);
            indexOf[block] = at;
        }
        blocks[index] = at;
        owners[index] = block.Id == 0 ? (short)Nobody : owner;
    }

    /// <summary>The stored blocks as they stand, as palette indices laid <c>(x * depth + z) * height + y</c>.</summary>
    internal byte[] Snapshot() => (byte[])blocks.Clone();
}
