using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>Face-joined blocks that no face path ties to the floor.</summary>
/// <param name="Blocks">Every block of the group.</param>
/// <param name="Touches">Whether it meets a held block at an edge or corner.</param>
public sealed record Unheld(IReadOnlyList<BlockPlace> Blocks, bool Touches);
