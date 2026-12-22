using PgmStudio.Build.Reading;
using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.World;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

using PgmStudio.Criteria;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;
using PgmStudio.Build.Sketch;

/// <summary>What the <see cref="CheckStation.Walk"/> station reads: the walk over a map's world and the document it plays.</summary>
/// <param name="Doc">The map document.</param>
/// <param name="Ground">The ground the walk runs over.</param>
/// <param name="Zones">The edit pass over the same world, or null.</param>
/// <param name="Declared">Goals the document cannot carry yet, or null.</param>
/// <param name="Eyes">The world's blocks as an eye meets them, or null.</param>
/// <param name="BuiltWorld">The world the studio built, or null.</param>
/// <param name="LaidTo">The symmetry that world was built to, or null.</param>
public sealed record MapWalk(Dict Doc, WalkGround Ground, Editability.Result? Zones = null,
    IReadOnlyList<NavPoint>? Declared = null, GoalEyes? Eyes = null, BuiltWorld? BuiltWorld = null, Fold? LaidTo = null)
{
    /// <summary>The walk over a board the studio has built, with its edit pass, its blocks and the built world.</summary>
    public static MapWalk Built(BuiltWorld built, Dict doc, IReadOnlyList<NavPoint>? declared = null, Fold? laidTo = null)
    {
        var (ground, zones) = BuiltWalk.GroundAndZones(built, doc);
        return new MapWalk(doc, ground, zones, declared, GoalEyes.Of(built), built, laidTo ?? built.Intent.Symmetry);
    }
}

/// <summary>What the goal reads need from a built world: goal boxes, blocks that stop an eye, and the step that laid a block.</summary>
/// <param name="Goals">Every monument and core as its stamped box, with its team.</param>
/// <param name="StopsSight">Whether the block at a position stops an eye.</param>
/// <param name="CauseAt">The build step that made a block, past the paint, or null.</param>
/// <param name="Rooms">Every wool room as its footprint, three blocks up.</param>
/// <param name="Cover">Spans of things clear of the ground, which give no cover.</param>
/// <param name="Stands">Whether the block at a position stands in a player's way.</param>
/// <param name="EnclosureAt">Whether an enclosure laid the block at a position.</param>
public sealed record GoalEyes(IReadOnlyList<GoalTarget> Goals, Func<int, int, int, bool> StopsSight,
    Func<int, int, int, string?> CauseAt, IReadOnlyList<GoalTarget> Rooms,
    IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Cover, Func<int, int, int, bool> Stands,
    Func<int, int, int, bool>? EnclosureAt = null)
{
    /// <summary>Whether an enclosure laid the block at <paramref name="x"/>, <paramref name="y"/>,
    /// <paramref name="z"/> of <paramref name="built"/>: one of its own build steps, its bedrock the structures stage
    /// stamped in its columns, or a run of one of its layers.</summary>
    public static bool EnclosureOf(BuiltWorld built, ILookup<(int X, int Z), ColumnSegment> runs,
        IReadOnlySet<string> enclosureLayers, IReadOnlySet<(int X, int Z)> enclosed, int x, int y, int z)
    {
        if (built.Provenance.BlockAt(x, y, z) is not { } block) return false;
        if (Encloses(built, block.Laid)) return true;
        if (block.Laid.Stage == BuildStages.GamePieces) return enclosed.Contains((x, z));
        var run = runs[(x, z)].FirstOrDefault(segment => segment.YFloor <= y && y < segment.YTop);
        return run.Layer is { } layer && enclosureLayers.Contains(layer);
    }

    private static bool Encloses(BuiltWorld built, BuildStep step) =>
        step.Stage == BuildStages.Ground && (built.Enclosures ?? []).Any(enclosure => enclosure.Id == step.Piece.Unit);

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
        var enclosures = built.Provenance.Steps.Where(step => Encloses(built, step)).SelectMany(step => step.Columns);
        var runs = (built.Columns ?? []).ToLookup(run => run.Cell);
        var enclosureLayers = (built.Enclosures ?? []).SelectMany(enclosure => enclosure.Layers).ToHashSet(StringComparer.Ordinal);
        var enclosed = (built.Enclosures ?? []).SelectMany(enclosure => enclosure.Roofed).Concat(enclosures).ToHashSet();
        return new GoalEyes(goals, (x, y, z) => Blocks.Is(world.GetBlock(x, y, z).Id, BlockTag.StopsSight),
            (x, y, z) => built.Provenance.BlockAt(x, y, z)?.Laid.Name, rooms,
            HeightDifference.Spans(built.Provenance, blocks: 1),
            (x, y, z) => Blocks.InTheWay(world.GetBlock(x, y, z).Id),
            (x, y, z) => EnclosureOf(built, runs, enclosureLayers, enclosed, x, y, z));
    }
}

/// <summary>The checks of the walk over a map's world, asked by the export of an authored map and by the
/// pre-flight. The first gate that refuses names the export's refusal.</summary>
public static class WalkChecks
{
    /// <summary><b><c>EX1</c> — every spawn and objective reaches every other on foot</b>, bridged where the
    /// document grants building (<see cref="Traversability"/>).</summary>
    [Check(CheckStation.Walk, Gate = "not traversable", Order = 0)]
    public static IEnumerable<Finding> Traversable(MapWalk walk) =>
        Traversability.Check(walk.Doc, walk.Ground, walk.Declared).Findings;

    /// <summary><b><c>OB39</c> — each team's kit pays for the bridge to every wool it captures</b>
    /// (<see cref="KitReach"/>). A wool a team cannot walk to at all is <see cref="Traversable"/>'s to say.</summary>
    [Check(CheckStation.Walk, Gate = "kit reach", Order = 1)]
    public static IEnumerable<Finding> KitPaysForTheBridge(MapWalk walk) =>
        KitReach.Check(walk.Doc, walk.Ground, walk.Declared).Findings
            .Where(finding => finding.Rule == ObjectiveRules.WoolBeyondTheKit);

    /// <summary><b><c>EZ1</c> — ground a player stands on that nobody may edit</b> (<see cref="DeadGround"/>),
    /// asked where the edit pass is in hand and the walk has ground.</summary>
    [Check(CheckStation.Walk, Gate = "dead ground", Order = 2)]
    public static IEnumerable<Finding> NoDeadGround(MapWalk walk) =>
        walk is { Zones: { } zones, Ground.Ground.Count: > 0 } ? DeadGround.Check(zones, walk.Ground, walk.Doc) : Findings.None;

    /// <summary>Every wool room is found and stood at, its walk to open sky asked where no enclosure laid its roof.</summary>
    [Check(CheckStation.Walk, Gate = "goals are found", Order = 3)]
    public static IEnumerable<Finding> GoalsAreFound(MapWalk walk)
    {
        if (walk.Eyes is not { } eyes || eyes.Rooms.Count == 0) return Findings.None;
        var spawns = NavPoints.Of(walk.Doc, Bounds(walk.Ground), walk.Declared)
            .Where(point => point.Kind == "spawn").ToList();
        var ground = GoalSight.UnderSky(walk.Ground, eyes.Cover);
        var rooms = eyes.Rooms.SelectMany(room =>
        {
            var read = GoalSight.Read(room, ground, eyes.StopsSight, eyes.Stands, spawns);
            var inEnclosure = read.Seat is not null && read.Roof(ground) is { } roof
                              && eyes.EnclosureAt?.Invoke(roof.X, roof.Y, roof.Z) == true;
            return GoalSightCriteria.Faults(read, ground, Subject.Region(room.Name), [.. room.Box.Blocks()], skyAsked: !inEnclosure, eyes.CauseAt);
        });
        return [.. rooms.Select(room => room.Raised())];
    }

    private static (double, double, double, double) Bounds(WalkGround ground) =>
        (ground.Bounds.MinX, ground.Bounds.MinZ, ground.Bounds.MaxX, ground.Bounds.MaxZ);
}
