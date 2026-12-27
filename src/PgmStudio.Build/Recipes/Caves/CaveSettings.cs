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

namespace PgmStudio.Build.Recipes.Caves;

/// <summary>What a carve builds from, in its own frame.</summary>
/// <param name="Carve">The carve as stated.</param>
/// <param name="Areas">The outlines it is cut along.</param>
/// <param name="Ground">The ground it is cut out of.</param>
public sealed record CarveSettings(CarveSpec Carve, IReadOnlyList<MaskArea> Areas, CarveGround Ground);

/// <summary>The dressing a carve asks for.</summary>
/// <param name="Seed">What every draw is hashed from.</param>
public sealed record CaveDressing(int Seed);

/// <summary>Courses a carve opened one over another in one column.</summary>
/// <param name="At">The column, in the piece's own frame.</param>
/// <param name="Floor">The lowest open course.</param>
/// <param name="Top">The course over the highest open one.</param>
/// <param name="Stands">Whether the block under it is a floor to dress.</param>
/// <param name="Roofed">Whether a solid block lies over it.</param>
/// <param name="FreeUnder">The free courses under it.</param>
public readonly record struct CaveRun(Column At, int Floor, int Top, bool Stands, bool Roofed, int FreeUnder);

/// <summary>What the dressing of a cave builds from, in its own frame.</summary>
/// <param name="Seed">What every draw is hashed from.</param>
/// <param name="Runs">What the carve opened.</param>
/// <param name="SampleOf">The column whose draws a column shares.</param>
public sealed record CaveDressingSettings(int Seed, IReadOnlyList<CaveRun> Runs, Func<int, int, Column> SampleOf);
