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

namespace PgmStudio.Build.Recipes.ScoreBoxes;

/// <summary>A score box and what stands round it.</summary>
/// <param name="Size">The box, its width along the door.</param>
/// <param name="Color">The colour of its floor.</param>
/// <param name="Standing">The blocks that stand within its reach, in its own frame.</param>
public sealed record ScoreBoxSettings(BlockSize Size, string Color, IReadOnlySet<BlockPlace> Standing);
