using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>
/// The ground a walk runs over on a board the studio built from its own layout — the one every connectivity
/// read of a sketch-origin map takes: <c>/walk</c>, traversability, kit reach, coverage, dead ground, the
/// pre-flight and the export's <c>EX1</c>.
///
/// <para>What stands is read off the <b>world</b>, not off the rasterizer's columns, which are the terrain a
/// build stood on and hold no house, tree, pool or structure. A tree's and a boulder's blocks and a bed of lava
/// are kept apart (<see cref="WorldColumns.ForWalk"/>): solid, so they block and roof, and never a place to
/// stand. Where a block may be laid across is the map document's own answer (<see cref="BridgeableColumns"/>),
/// the pass the editability read and the reach picture take, so a walk bridges exactly what a player may.</para>
///
/// <para><b>A wool room's door is open where the map lets a player break blocks in its column</b>
/// (<see cref="Editability.Result.BreakableAt"/>), the rule a scanned map's door runs are opened by: the build
/// knows which blocks are the door (<see cref="BuiltWorld.WoolDoors"/>), and the room's block rule is what lets
/// a player through them. <b>An entrance monument's blocks are open too</b>
/// (<see cref="PgmStudio.Pgm.Authoring.DestroyableIntent.Entrance"/>): the attackers break part of it to reach the wool behind, so it is
/// a door they open. Every other monument is a wall. Without a document nothing is opened.</para>
///
/// <para><b>Lava over drawn ground is crossed the way void in a build zone is</b>, a block a column: a block
/// placed into lava replaces it, and on ground at y=0 the map's own void rule lets it be placed. Lava where the
/// map forbids placing — or over the void outside every grant — is a wall.</para>
/// </summary>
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
            WorldColumns.ForWalk(built.World, built.Provenance, built.Columns ?? [], doors);
        var water = swum.Count == 0 ? null : swum;
        if (zones is null) return (WorldWalk.OfBuilt(ground, props, [], water, lifts), null);

        var granted = zones.BridgeableCells().ToHashSet();
        foreach (var (x, z, _, top) in props)
            if (IsLava(built.World.GetBlock(x, top, z).Id) && zones.PlaceableOverGroundAt((x, z)))
                granted.Add((x, z));
        return (WorldWalk.OfBuilt(ground, props, granted, water, lifts), zones);
    }

    /// <summary>Every block of each entrance monument (<see cref="PgmStudio.Pgm.Authoring.DestroyableIntent.Entrance"/>), which the
    /// attackers break part of to reach the wool behind it, so the walk passes it.</summary>
    private static IEnumerable<(int X, int Y, int Z)> Monuments(BuiltWorld built)
    {
        foreach (var destroyable in built.ResolvedIntent.Destroyables ?? [])
            if (destroyable.Entrance && destroyable.Box is { } box)
                for (var x = box.MinX; x <= box.MaxX; x++)
                for (var y = box.MinY; y <= box.MaxY; y++)
                for (var z = box.MinZ; z <= box.MaxZ; z++)
                    if (built.World.GetBlock(x, y, z).Id != 0) yield return (x, y, z);
    }

    private static bool IsLava(int blockId) => blockId is Blocks.Lava or Blocks.StationaryLava;
}
