using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Build.Sketch;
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
using PgmStudio.Build.Scan;

/// <summary>The ground a walk runs over on a board the studio built: its blocks, with doors, seals and lava crossed as the map document allows.</summary>
public static class BuiltWalk
{
    /// <summary>The ground of a built board, bridged where <paramref name="doc"/> grants building.</summary>
    public static WalkGround Ground(BuiltWorld built, Dict? doc) => Edited(built, doc).Ground;

    /// <summary>The walk's ground on a built board, and what the block rules of its document keep players from editing.</summary>
    public static (WalkGround Ground, Columns? Uneditable, Findings Unbreakable) Edited(BuiltWorld built, Dict? doc)
    {
        var zones = doc is null ? null : BridgeableColumns.Zones(built.World, doc);
        var doors = zones is null
            ? null
            : WoolDoors(built).Where(block => zones.BreakableAt((block.X, block.Z))).Concat(Monuments(built)).ToHashSet();
        var (ground, props, swum, lifts) =
            LaidColumns.ForWalk(built.World, built.Provenance, built.Columns ?? [], doors);
        var water = swum.Count == 0 ? null : swum;
        if (zones is null) return (WalkGround.OfBuilt(ground, props, [], water, lifts), null, Findings.None);

        var granted = zones.BridgeableCells().ToHashSet();
        foreach (var (x, z, _, top) in props)
            if (IsLava(built.World.GetBlock(x, top, z).Id) && zones.PlaceableOverGroundAt((x, z)))
                granted.Add((x, z));
        return (WalkGround.OfBuilt(ground, props, granted, water, lifts), zones.SealedCells(), GoalEdits.Check(doc!, zones));
    }

    /// <summary>The blocks filling the doorways of wool rooms, which a player breaks or opens.</summary>
    public static IEnumerable<(int X, int Y, int Z)> WoolDoors(BuiltWorld built) =>
        built.Provenance.PiecesLaying(StampParts.HouseDoor).Where(piece => piece.Id.Kind == PieceKinds.WoolRoom)
            .SelectMany(room => built.Provenance.BlocksOf(room.Id, StampParts.HouseDoor))
            .SelectMany(column => column.Value.Courses().Select(y => (column.Key.X, y, column.Key.Z)))
            .Where(block => DoorFills.Contains(built.World.GetBlock(block.X, block.y, block.Z).Id));

    private static readonly IReadOnlySet<int> DoorFills =
        DoorMaterials.All.Where(choice => choice.Material != DoorMaterial.Air).Select(choice => Blocks.IdOf(choice.Block)).ToHashSet();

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

/// <summary>What the goal reads need from a built world: goal boxes, blocks that stop an eye, and the step that laid a block.</summary>
/// <param name="Goals">Every monument and core as its stamped box, with its team.</param>
/// <param name="StopsSight">Whether the block at a position stops an eye.</param>
/// <param name="CauseAt">The build step that made a block, past the paint, or null.</param>
/// <param name="Rooms">Every wool room as its footprint, three blocks up.</param>
/// <param name="Cover">Spans of things clear of the ground, which give no cover.</param>
/// <param name="Stands">Whether the block at a position stands in a player's way.</param>
public sealed record GoalEyes(IReadOnlyList<GoalTarget> Goals, Func<int, int, int, bool> StopsSight,
    Func<int, int, int, string?> CauseAt, IReadOnlyList<GoalTarget> Rooms,
    IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Cover, Func<int, int, int, bool> Stands)
{
    /// <summary>The goals and blocks of a built board.</summary>
    public static GoalEyes Of(BuiltWorld built)
    {
        var goals = new List<GoalTarget>();
        foreach (var destroyable in built.Intent.Destroyables ?? [])
            if (built.Standing.BoxOf(destroyable) is { } box)
                goals.Add(new GoalTarget("monument", destroyable.GoalName, IntentNaming.TeamId(destroyable.Owner), box));
        foreach (var core in built.Intent.Cores ?? [])
            if (built.Standing.BoxOf(core) is { } box)
                goals.Add(new GoalTarget("core", core.GoalName, IntentNaming.TeamId(core.Owner), box));
        var rooms = new List<GoalTarget>();
        foreach (var wool in built.Intent.Wools ?? [])
        {
            var frame = RoomFraming.WoolFrame(wool, built.Shells.Wool, built.Standing.DoorsOf(wool));
            var floor = Column.AxisHolding(built.Standing.PointOf(wool).Y);
            rooms.Add(new GoalTarget("wool room", wool.Id, IntentNaming.TeamId(wool.Owner),
                new ColumnRect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ).Box(floor, floor + 2)));
        }
        var world = built.World;
        return new GoalEyes(goals, (x, y, z) => Blocks.Is(world.GetBlock(x, y, z).Id, BlockTag.StopsSight),
            (x, y, z) => built.Provenance.BlockAt(x, y, z)?.Laid.Name, rooms,
            HeightDifference.Spans(built.Provenance, blocks: 1),
            (x, y, z) => Blocks.InTheWay(world.GetBlock(x, y, z).Id));
    }
}
