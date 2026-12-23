using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>Blocks of one group that lie on each other in a column without a gap.</summary>
/// <param name="Count">How many blocks it holds.</param>
/// <param name="At">Its lowest block.</param>
public readonly record struct BlockRun(int Count, BlockPlace At);
