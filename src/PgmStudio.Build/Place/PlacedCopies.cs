using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What placing the copies of one prop laid.</summary>
/// <param name="Count">How many were placed, or how many cells they took.</param>
/// <param name="Cells">The columns each copy took, an empty list where it took none.</param>
/// <param name="Stamps">Every block of each copy, landed or not, or null.</param>
/// <param name="Clipped">The blocks that did not land.</param>
public readonly record struct PlacedCopies(
    int Count, IReadOnlyList<List<Column>> Cells, IReadOnlyList<List<LaidBlock>>? Stamps = null,
    IReadOnlyList<ClippedBlock>? Clipped = null)
{
    /// <summary>Nothing placed.</summary>
    public static PlacedCopies None => new(0, []);
}

/// <summary>One block of a copy that did not land, and what stood there.</summary>
/// <param name="Copy">Which copy wanted it.</param>
/// <param name="X">The block's x.</param>
/// <param name="Y">Its course.</param>
/// <param name="Z">Its z.</param>
/// <param name="Wanted">The block id the copy states.</param>
/// <param name="Stood">The block id that stood there.</param>
public readonly record struct ClippedBlock(int Copy, int X, int Y, int Z, int Wanted, int Stood);
