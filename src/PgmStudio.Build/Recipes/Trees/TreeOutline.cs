using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Trees;

/// <summary>One standing tree as the world holds it: what to call it and every block it landed.</summary>
/// <param name="Owner">The tree's piece and orbit image.</param>
/// <param name="Blocks">Every block the stamp wrote for it.</param>
public sealed record TreeOutline(PieceId Owner, IReadOnlyList<BlockPlace> Blocks);
