using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Enclosures;

/// <summary>What an enclosure states.</summary>
/// <param name="Copies">The drawn enclosure, then its images.</param>
/// <param name="Moves">The moves of the ground its layers lay, in order.</param>
public sealed record EnclosureSettings(IReadOnlyList<Enclosure> Copies, IReadOnlyList<PieceMove> Moves) : ILaysGround;

/// <summary>The bedrock that closes an enclosure in.</summary>
/// <param name="Blocks">Its blocks in its own frame, the lowest on course 0.</param>
public sealed record RimSettings(IReadOnlyList<BlockPlace> Blocks);
