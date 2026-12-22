using PgmStudio.Build.Builder;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;
using PgmStudio.Build.Scan;

/// <summary>The ground a walk runs over on a board the studio built: its blocks, with doors, seals and lava crossed as the map document allows.</summary>
public static class BuiltWalk
{
    /// <summary>The walk's ground on a built board. <paramref name="doc"/> states where building is granted;
    /// without one nothing is bridged. Water is read off the world like everything else that stands in it: a
    /// basin's water is wherever its ground was lower than its line, which nothing but the built world
    /// knows.</summary>
    public static WalkGround Ground(BuiltWorld built, Dict? doc) => GroundAndZones(built, doc).Ground;

    /// <summary>The walk's ground on a built board with the edit pass it bridges by (<see
    /// cref="BridgeableColumns.Zones"/>), null where there is no document to grant building.</summary>
    public static (WalkGround Ground, Editability.Result? Zones) GroundAndZones(BuiltWorld built, Dict? doc)
    {
        var zones = doc is null ? null : BridgeableColumns.Zones(built.World, doc);
        var doors = zones is null
            ? null
            : (built.WoolDoors ?? new HashSet<(int X, int Y, int Z)>())
                .Where(block => zones.BreakableAt((block.X, block.Z))).Concat(Monuments(built)).ToHashSet();
        var (ground, props, swum, lifts) =
            LaidColumns.ForWalk(built.World, built.Provenance, built.Columns ?? [], doors);
        var water = swum.Count == 0 ? null : swum;
        if (zones is null) return (WorldWalk.OfBuilt(ground, props, [], water, lifts), null);

        var granted = zones.BridgeableCells().ToHashSet();
        foreach (var (x, z, _, top) in props)
            if (IsLava(built.World.GetBlock(x, top, z).Id) && zones.PlaceableOverGroundAt((x, z)))
                granted.Add((x, z));
        return (WorldWalk.OfBuilt(ground, props, granted, water, lifts), zones);
    }

    private static IEnumerable<(int X, int Y, int Z)> Monuments(BuiltWorld built)
    {
        foreach (var destroyable in built.Intent.Destroyables ?? [])
            if (destroyable.Seal && built.Standing.BoxOf(destroyable) is { } box)
                for (var x = box.MinX; x < box.MaxX; x++)
                for (var y = box.MinY; y < box.MaxY; y++)
                for (var z = box.MinZ; z < box.MaxZ; z++)
                    if (built.World.GetBlock(x, y, z).Id != 0) yield return (x, y, z);
    }

    private static bool IsLava(int blockId) => blockId is Blocks.Lava or Blocks.StationaryLava;
}
