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

/// <summary>Props on bare ground, for a test that has no map round them.</summary>
internal sealed record PropGround(
    IReadOnlyDictionary<Column, int> SurfaceTop,
    IReadOnlyList<PlacedProp> Props,
    Fold? Symmetry = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>>? SurfaceByLayer = null,
    StackedWater? StackWater = null,
    IReadOnlyDictionary<string, Columns>? Regions = null,
    IReadOnlyList<PlacementRuleJson>? Lines = null,
    Func<string, string, IReadOnlyDictionary<Column, int>, Func<Column, string?>>? Cover = null)
{
    public BuildSite Site(VoxelWorld world, WorldProvenance? record = null, IReadOnlyList<PaintRule>? rules = null) =>
        Decorator.Site(world, SurfaceTop, Props, Symmetry, record, rules, StackWater, SurfaceByLayer, Regions, Lines, Cover);

    public static DressingPlacement Decorate(VoxelWorld world, PropGround ground, WorldProvenance? record = null, IReadOnlyList<PaintRule>? rules = null) =>
        Decorator.Decorate(ground.Site(world, record, rules));
}
