using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>The ground a walk runs over on a board the studio built: its blocks, with doors, seals and lava crossed as the map document allows.</summary>
public static class BuiltWalk
{
    private static readonly BlockGroup Lava = BlockGroups.Named(BlockGroups.Lava)!;

    /// <summary>The ground of a built board, bridged where <paramref name="doc"/> grants building.</summary>
    public static WalkGround Ground(BuiltWorld built, Dict? doc) => Edited(built, doc).Ground;

    /// <summary>The walk's ground on a built board, and what the block rules of its document keep players from editing.</summary>
    public static (WalkGround Ground, Columns? Uneditable, Findings Unbreakable) Edited(BuiltWorld built, Dict? doc)
    {
        var zones = doc is null ? null : BridgeableColumns.Zones(built.World, doc, record: built.Provenance);
        var doors = zones is null
            ? null
            : built.Provenance.PiecesLaying(StampParts.HouseDoor).Where(piece => piece.Use == PieceKinds.WoolRoom)
                .SelectMany(room => RoomFloor.DoorFill(built.World, built.Provenance, new Subject(room.Id)))
                .Select(block => block.At).Where(at => zones.BreakableAt(at.Column)).Concat(Seals(built)).ToHashSet();
        var (ground, placements, swum, lifts) =
            LaidColumns.ForWalk(built.World, built.Provenance, built.Columns ?? [], doors);
        var water = swum.Count == 0 ? null : swum;
        var ceiling = doc?.GetValueOrDefault("max_build_height") is { } stated ? Convert.ToInt32(stated) : built.Standing.MaxHeight;
        if (zones is null) return (WalkGround.OfBuilt(ground, placements, [], water, lifts, ceiling), null, Findings.None);

        var granted = zones.BridgeableCells().ToHashSet();
        foreach (var (x, z, _, top) in placements)
            if (BlockRead.Of(built.World, x, top, z).Is(Lava) && zones.PlaceableOverGroundAt((x, z)))
                granted.Add((x, z));
        var walk = WalkGround.OfBuilt(ground, placements, granted, water, lifts, ceiling) with
        {
            Breakable = (x, y, z) => zones.BreakableAt((x, z)) && BlockRead.Of(built.World, x, y, z).Id != Blocks.Bedrock,
        };
        return (walk, zones.SealedVoid(), GoalEdits.Check(doc!, zones));
    }

    /// <summary>The blocks of every seal of a built board that a player can break.</summary>
    public static IEnumerable<BlockPlace> Seals(BuiltWorld built)
    {
        foreach (var destroyable in built.Intent.Destroyables ?? [])
            if (destroyable.Seal && built.Standing.BoxOf(destroyable) is { } box)
                foreach (var block in BlockRead.Among(built.World, box.Blocks(), block => !block.IsAir && block.Id != Blocks.Bedrock)) yield return block.At;
    }
}
