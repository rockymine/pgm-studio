using PgmStudio.Build.Builder;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Reading;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>Pieces on bare ground, for a test that has no map round them.</summary>
internal sealed record PieceGround(
    IReadOnlyDictionary<Column, int> SurfaceTop,
    IReadOnlyList<PlacedPiece> Pieces,
    Fold? Symmetry = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>>? SurfaceByLayer = null,
    StackedWater? StackWater = null,
    IReadOnlyDictionary<string, Columns>? Regions = null,
    IReadOnlyList<PlacementRuleJson>? Lines = null)
{
    public BuildSite Site(VoxelWorld world, WorldProvenance? record = null, IReadOnlyList<PaintRule>? rules = null) =>
        Decorator.Site(world, SurfaceTop, Pieces, Symmetry, record, rules, StackWater, SurfaceByLayer, Regions, Lines);

    public static DressingPlacement Decorate(VoxelWorld world, PieceGround ground, WorldProvenance? record = null, IReadOnlyList<PaintRule>? rules = null) =>
        Decorator.Decorate(ground.Site(world, record, rules));
}
