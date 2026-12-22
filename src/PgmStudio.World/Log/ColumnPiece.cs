using PgmStudio.Geom;

namespace PgmStudio.World;

/// <summary>What one step of a piece owns in a column.</summary>
/// <param name="Piece">The piece owning the blocks.</param>
/// <param name="Courses">Every course it owns there, at least one.</param>
/// <param name="Part">The part that laid them, or null.</param>
public readonly record struct ColumnPiece(PieceId Piece, CourseSet Courses, string? Part = null);

/// <summary>What the build record says of one block.</summary>
/// <param name="Piece">The piece owning it.</param>
/// <param name="Part">The part that laid it, or null.</param>
/// <param name="Laid">The step that laid it.</param>
/// <param name="Coloured">The last step that gave it another material, or null.</param>
/// <param name="Colour">The part of that step, or null.</param>
public readonly record struct RecordedBlock(PieceId Piece, string? Part, BuildStep Laid, BuildStep? Coloured = null, string? Colour = null)
{
    /// <summary>The block as a read prints it: its piece and part, then its paint and band.</summary>
    public string Name => Painted is { } painted ? $"{Owned}, {painted}" : Owned;

    /// <summary>What touched the block last as a read prints it: its paint and band, else its piece and part.</summary>
    public string LastTouched => Painted ?? Owned;

    private string Owned => Part is null ? $"{Piece}" : $"{Piece} {Part}";

    private string? Painted => Coloured is null ? null : Colour is null ? $"{Coloured.Piece}" : $"{Coloured.Piece} {Colour}";
}
