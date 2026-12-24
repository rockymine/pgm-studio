using PgmStudio.Build.Dressing;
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
    /// <summary>Places every prop of <paramref name="context"/> and says what landed.</summary>
    public static DressingPlacement Decorate(VoxelWorld world, DressingContext context, WorldProvenance? record = null)
    {
        var options = new BuildOptions(RoomShells.BuiltIn, MapPaint.Plain, [], context.Props, [],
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
