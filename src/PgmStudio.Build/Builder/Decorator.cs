using PgmStudio.Build.Place;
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
    /// <summary>Lays the paint rules, places every prop of <paramref name="context"/> and says what landed.</summary>
    /// <param name="world">The world.</param>
    /// <param name="context">The props and the ground they stand on.</param>
    /// <param name="record">The record of what stands, which paint rules need.</param>
    /// <param name="rules">The paint rules, none where null.</param>
    public static DressingPlacement Decorate(VoxelWorld world, DressingContext context, WorldProvenance? record = null, IReadOnlyList<PaintRule>? rules = null)
    {
        var options = new BuildOptions(RoomShells.BuiltIn, MapPaint.Plain with { Rules = rules ?? [] }, [], context.Props, [],
            context.StackWater, null, ChestLoadouts.Seeded);
        var map = PieceReader.Read(new MapIntent { Symmetry = context.Symmetry }, options, BuildGround.Of([]));
        var terrain = new BuiltTerrain(world, record ?? new WorldProvenance(), context.SurfaceTop, new Dictionary<string, IReadOnlyDictionary<Column, int>>(),
            new Dictionary<string, IReadOnlyDictionary<Column, int>>());
        var site = new BuildSite(map, world, terrain.Record, new Standing(map.Intent, terrain.Record)) { Terrain = terrain };
        site.Dress(context);
        BuildLoop.Run(site, BuildStages.Fluids);
        BuildLoop.Run(site, BuildStages.Populate);
        return site.Dressing.Placement;
    }
}
