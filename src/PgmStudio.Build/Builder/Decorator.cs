using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Stamping;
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
        var options = new BuildOptions(RoomShells.BuiltIn, (_, _, _) => new CellPaint(TerrainTheme.Default), [], context.Props, [],
            context.StackWater, null, ChestLoadouts.Seeded);
        var map = PieceReader.Read(new MapIntent { Symmetry = context.Symmetry }, options);
        var terrain = new BuiltTerrain(world, record ?? new WorldProvenance(), context.SurfaceTop, new Dictionary<string, IReadOnlyDictionary<(int X, int Z), int>>(),
            new Dictionary<string, IReadOnlyDictionary<(int X, int Z), int>>());
        var site = new BuildSite(map, terrain, new Standing(map.Intent, terrain.Record));
        site.Dress(context);
        BuildLoop.Run(site, BuildStages.Fluids);
        BuildLoop.Run(site, BuildStages.Populate);
        return site.Dressing.Placement;
    }
}
