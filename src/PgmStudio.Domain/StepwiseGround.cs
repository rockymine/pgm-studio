namespace PgmStudio.Domain;

/// <summary>A ground made in steps, as it stood after each of them: the drawn part's blocks per step, the board
/// they fan over, and the record of what each step did where it was run in the studio
/// (<c>docs/world-export/stepwise-ground.md</c>). Every read takes a world position and folds it onto the drawn
/// part, so a reader sees the whole board.</summary>
/// <param name="Board">The board: its symmetry, the drawn part and the places.</param>
/// <param name="Palette">The block each index a step holds stands for; index 0 is air.</param>
/// <param name="Steps">The steps in the order they ran.</param>
/// <param name="Record">What each step read, placed and cut; null for a ground read off a hand-over, which states
/// none.</param>
public sealed record StepwiseGround(
    StepwiseBoard Board, IReadOnlyList<(int Id, int Data)> Palette, IReadOnlyList<StepBlocks> Steps,
    GroundRecord? Record = null)
{
    /// <summary>The world block of the stored box's lowest corner: the drawn part's corner at the board's
    /// bottom.</summary>
    public (int X, int Y, int Z) Origin => (Board.Drawn.MinX, Board.Bottom, Board.Drawn.MinZ);

    /// <summary>The stored box's extent in blocks along x, y and z.</summary>
    public (int X, int Y, int Z) Size => (Board.Drawn.Width, Board.Height, Board.Drawn.Depth);

    /// <summary>The step the build stands on: the last that lays ground. Throws where no step does.</summary>
    public StepBlocks Laid => Steps.LastOrDefault(step => step.LaysGround)
        ?? throw new InvalidOperationException($"the stepwise ground '{Board.Name}' has no step that lays ground");

    /// <summary>The steps that lay or cut ground, in order, leaving out the ones that only place marks.</summary>
    public IEnumerable<StepBlocks> GroundSteps => Steps.Where(step => step.LaysGround);

    /// <summary>Every column of the board, as world (x, z): the drawn part and its images.</summary>
    public IEnumerable<(int X, int Z)> Cells() => Board.Cells();

    /// <summary>Where the column at world (x, z) starts in a step's blocks, folded onto the drawn part; null off
    /// the board.</summary>
    public long? ColumnAt(int x, int z) =>
        Board.Fold(x, z) is var (fx, fz)
            ? ((long)(fx - Board.Drawn.MinX) * Size.Z + (fz - Board.Drawn.MinZ)) * Size.Y
            : null;

    /// <summary>The block <paramref name="step"/> holds at course <paramref name="y"/> of a column
    /// <see cref="ColumnAt"/> answered; air outside the board's height.</summary>
    public (int Id, int Data) BlockAt(StepBlocks step, long column, int y) =>
        y < Board.Bottom || y >= Board.Bottom + Board.Height ? (0, 0) : Palette[step.Blocks[column + y - Board.Bottom]];

    /// <summary>The block <paramref name="step"/> holds at a world position; air off the board.</summary>
    public (int Id, int Data) BlockAt(StepBlocks step, int x, int y, int z) =>
        ColumnAt(x, z) is { } column ? BlockAt(step, column, y) : (0, 0);
}

/// <summary>The blocks of a stepwise ground's drawn part as one step left them, as indices into the ground's
/// palette, laid <c>(x * sizeZ + z) * sizeY + y</c> from the stored box's corner.</summary>
/// <param name="Name">The step's name as the author reads it.</param>
/// <param name="Kind"><see cref="Ground"/> for a step that lays or cuts ground, <see cref="Marks"/> for one that
/// only places review markers.</param>
/// <param name="Blocks">The box's blocks after the step, as palette indices.</param>
public sealed record StepBlocks(string Name, string Kind, byte[] Blocks)
{
    /// <summary>The kind of a step that lays or cuts ground.</summary>
    public const string Ground = "ground";

    /// <summary>The kind of a step that only places review markers.</summary>
    public const string Marks = "marks";

    /// <summary>Whether the step lays or cuts ground.</summary>
    public bool LaysGround => Kind == Ground;
}
