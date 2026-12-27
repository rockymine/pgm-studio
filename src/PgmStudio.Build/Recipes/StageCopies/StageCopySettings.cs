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

namespace PgmStudio.Build.Recipes.StageCopies;

/// <summary>What the copy of a map at one of its stages is built from.</summary>
/// <param name="World">The map as it stood then.</param>
/// <param name="Number">The number of the copy in its row, counted from 1.</param>
/// <param name="Stage">The name of the stage.</param>
public sealed record StageCopySettings(VoxelWorld World, int Number, string Stage);
