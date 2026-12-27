using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>Places props in a world that already stands, without a map round them.</summary>
public static class Decorator
{
    /// <summary>A site of <paramref name="props"/> on ground that already stands, with what they read stated.</summary>
    /// <param name="world">The world.</param>
    /// <param name="surfaceTop">The first air above each column.</param>
    /// <param name="props">What is placed, in order.</param>
    /// <param name="symmetry">How the map is mirrored, or null.</param>
    /// <param name="record">The record of what stands, which paint rules need.</param>
    /// <param name="rules">The paint rules, none where null.</param>
    /// <param name="stackWater">The water laid ahead of every prop.</param>
    /// <param name="surfaceByLayer">Each layer's surface tops.</param>
    /// <param name="regions">The columns of each region word.</param>
    /// <param name="lines">The placement lines.</param>
    /// <param name="cover">The lines for plants and water.</param>
    public static BuildSite Site(VoxelWorld world, IReadOnlyDictionary<Column, int> surfaceTop, IReadOnlyList<PlacedProp> props,
        Fold? symmetry = null, WorldProvenance? record = null, IReadOnlyList<PaintRule>? rules = null, StackedWater? stackWater = null,
        IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>>? surfaceByLayer = null,
        IReadOnlyDictionary<string, Columns>? regions = null, IReadOnlyList<PlacementRuleJson>? lines = null,
        Func<string, string, IReadOnlyDictionary<Column, int>, Func<Column, string?>>? cover = null)
    {
        var options = new BuildOptions(RoomShells.BuiltIn, MapPaint.Plain with { Rules = rules ?? [] }, [], props, [],
            stackWater, null, ChestLoadouts.Seeded);
        var map = PieceReader.Read(new MapIntent { Symmetry = symmetry ?? Fold.None }, options, BuildGround.Of([]));
        var terrain = new BuiltTerrain(world, record ?? new WorldProvenance(), surfaceTop, new Dictionary<string, IReadOnlyDictionary<Column, int>>(),
            new Dictionary<string, IReadOnlyDictionary<Column, int>>());
        return new BuildSite(map, world, terrain.Record, new Standing(map.Intent, terrain.Record))
        {
            Terrain = terrain, GroundStated = true, SurfaceByLayer = surfaceByLayer, Regions = regions, Lines = lines, Cover = cover,
        };
    }

    /// <summary>Lays the paint rules, places every prop of <paramref name="site"/> and says what landed.</summary>
    public static DressingPlacement Decorate(BuildSite site)
    {
        BuildLoop.Run(site, BuildStages.Fluids);
        BuildLoop.Run(site, BuildStages.Populate);
        return site.Placed.Placement;
    }
}
