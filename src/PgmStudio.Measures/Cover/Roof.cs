using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The lowest recorded block over a cell.</summary>
/// <param name="Course">Its course.</param>
/// <param name="Held">The piece and part that own it.</param>
public readonly record struct Roof(int Course, ColumnPiece Held);
