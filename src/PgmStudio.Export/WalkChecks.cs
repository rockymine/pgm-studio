using PgmStudio.Minecraft.Movement;
using PgmStudio.World;
using PgmStudio.Analysis.Playability;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;
using PgmStudio.Build.Sketch;

/// <summary>What the <see cref="CheckStation.Walk"/> station reads: the walk over a map's world, against the
/// document that states what a match needs and where building is granted.</summary>
/// <param name="Doc">The map document: its spawns, objectives, kits and rules.</param>
/// <param name="Ground">The ground the walk runs over: the built world's on a board the studio builds
/// (<see cref="BuiltWalk"/>), the scan's on a map that ships its own world (<see cref="WorldWalk.Ground"/>).</param>
/// <param name="Zones">The edit pass over the same world, or null where there is none to read.</param>
/// <param name="Declared">Goals the document cannot carry yet (<see cref="NavPoints.Of"/>), or null.</param>
/// <param name="Eyes">The world's blocks as an eye meets them, or null where the walk has no blocks to look
/// through.</param>
public sealed record MapWalk(Dict Doc, WalkGround Ground, Editability.Result? Zones = null,
    IReadOnlyList<NavPoint>? Declared = null, GoalEyes? Eyes = null)
{
    /// <summary>The walk over a board the studio has built, with the edit pass its bridges are read off and the
    /// built world's blocks to look through.</summary>
    public static MapWalk Built(BuiltWorld built, Dict doc, IReadOnlyList<NavPoint>? declared = null)
    {
        var (ground, zones) = BuiltWalk.GroundAndZones(built, doc);
        return new MapWalk(doc, ground, zones, declared, GoalEyes.Of(built));
    }
}

/// <summary>What the goal reads need from a built world: the goals as boxes of blocks, which blocks stop an
/// eye, and which build step laid a block.</summary>
/// <param name="Goals">Every monument and core as the box it was stamped into, owned by the team id the map
/// document names, which is the id a spawn carries.</param>
/// <param name="StopsSight">Whether the block at a position stops an eye (<see cref="BlockRoles.StopsSight"/>).</param>
/// <param name="CauseAt">The build step that made the block at a position, the paint over it left aside, named as
/// the history names it, or
/// null where no step is recorded.</param>
/// <param name="Rooms">Every wool room as the box a player enters: its footprint, from its floor up three
/// blocks.</param>
/// <param name="IsVoid">Whether a column holds no block a player stands on, from two blocks over the bottom of
/// the world up.</param>
/// <param name="Aloft">Each column's span of a thing held aloft (a goal's sky marker, a cloud), which roofs
/// nothing a goal read asks about (<see cref="GoalSight.UnderSky"/>).</param>
/// <param name="Stands">Whether the block at a position stands in a player's way (<see cref="BlockRoles.InTheWay"/>).</param>
/// <param name="ThingAt">The thing that laid the block at a position, named, or null where the ground, an enclosure
/// or a goal laid it (<see cref="ThingOf"/>).</param>
/// <param name="EnclosureAt">Whether an enclosure laid the block at a position (<see cref="EnclosureOf"/>).</param>
public sealed record GoalEyes(IReadOnlyList<GoalTarget> Goals, Func<int, int, int, bool> StopsSight,
    Func<int, int, int, string?> CauseAt, IReadOnlyList<GoalTarget> Rooms, Func<int, int, bool> IsVoid,
    IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Aloft, Func<int, int, int, bool> Stands,
    Func<int, int, int, string?>? ThingAt = null, Func<int, int, int, bool>? EnclosureAt = null)
{
    /// <summary>Whether an enclosure laid the block at <paramref name="x"/>, <paramref name="y"/>,
    /// <paramref name="z"/> of <paramref name="built"/>: one of its own build steps, its bedrock the structures stage
    /// stamped in its columns, or a run of one of its layers.</summary>
    public static bool EnclosureOf(BuiltWorld built, ILookup<(int X, int Z), ColumnSegment> runs,
        IReadOnlySet<string> enclosureLayers, IReadOnlySet<(int X, int Z)> enclosed, int x, int y, int z)
    {
        var step = built.Provenance.LaidAt(x, y, z, pastPaint: true)?.Step;
        if (step is null) return false;
        if (step.Kind == BuildStepKinds.Enclosure) return true;
        if (step.Kind == BuildStepKinds.Structures) return enclosed.Contains((x, z));
        var run = runs[(x, z)].FirstOrDefault(segment => segment.YFloor <= y && y < segment.YTop);
        return run.Layer is { } layer && enclosureLayers.Contains(layer);
    }

    /// <summary>The thing that laid the block at <paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/> of
    /// <paramref name="built"/>, named: a layer drawn for a thing that is not an enclosure, a room's shell the
    /// structures stage stamped outside every enclosure, or a prop the dressing placed. Null where the ground laid
    /// it, carved or not, where an enclosure did, and where a goal or its marker did.</summary>
    public static string? ThingOf(BuiltWorld built, ILookup<(int X, int Z), ColumnSegment> runs,
        IReadOnlySet<string> enclosureLayers, IReadOnlySet<(int X, int Z)> enclosed, int x, int y, int z)
    {
        var step = built.Provenance.LaidAt(x, y, z, pastPaint: true)?.Step;
        if (step is null) return null;
        if (step.Kind == BuildStepKinds.Props) return "the props the dressing placed";
        if (step.Kind == BuildStepKinds.Structures) return enclosed.Contains((x, z)) ? null : "a room's shell";
        if (step.Thing is not null || BuildStepKinds.Stamps.Contains(step.Kind)) return null;
        var layers = built.ThingLayers ?? new HashSet<string>();
        var run = runs[(x, z)].FirstOrDefault(segment => segment.YFloor <= y && y < segment.YTop);
        return run.Layer is { } layer && layers.Contains(layer) && !enclosureLayers.Contains(layer)
            ? $"the thing on layer '{layer}'" : null;
    }

    /// <summary>The goals and blocks of a built board.</summary>
    public static GoalEyes Of(BuiltWorld built)
    {
        var goals = new List<GoalTarget>();
        foreach (var destroyable in built.ResolvedIntent.Destroyables ?? [])
            if (destroyable.Box is { } box)
                goals.Add(new GoalTarget("monument", destroyable.GoalName, IntentNaming.TeamId(destroyable.Owner), box));
        foreach (var core in built.ResolvedIntent.Cores ?? [])
            if (core.Box is { } box)
                goals.Add(new GoalTarget("core", core.GoalName, IntentNaming.TeamId(core.Owner), box));
        var rooms = new List<GoalTarget>();
        foreach (var wool in built.ResolvedIntent.Wools ?? [])
        {
            var frame = WorldBuilder.WoolFrame(wool, built.Shells.Wool);
            var floor = (int)Math.Floor(wool.Spawn.Y);
            rooms.Add(new GoalTarget("wool room", wool.Id, IntentNaming.TeamId(wool.Owner),
                new ColumnRect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ).Box(floor, floor + 2)));
        }
        var world = built.World;
        var enclosures = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
        foreach (var step in built.Provenance.Steps.Where(step => step.Kind == BuildStepKinds.Enclosure))
            foreach (var (column, span) in step.Courses)
                enclosures[column] = enclosures.TryGetValue(column, out var known)
                    ? (Math.Min(known.Floor, span.Floor), Math.Max(known.TopCourse, span.TopCourse))
                    : span;
        var runs = (built.Columns ?? []).ToLookup(run => run.Cell);
        var enclosureLayers = (built.Enclosures ?? []).SelectMany(enclosure => enclosure.Layers).ToHashSet(StringComparer.Ordinal);
        var enclosed = (built.Enclosures ?? []).SelectMany(enclosure => enclosure.Roofed).Concat(enclosures.Keys).ToHashSet();
        return new GoalEyes(goals, (x, y, z) => BlockRoles.StopsSight(world.GetBlock(x, y, z).Id),
            (x, y, z) => built.Provenance.LaidAt(x, y, z, pastPaint: true)?.Step.Named, rooms,
            (x, z) => Enumerable.Range(2, PgmStudio.Minecraft.Anvil.VoxelWorld.MaxHeight - 2).All(y => world.GetBlock(x, y, z).Id == 0),
            built.Provenance.Aloft,
            (x, y, z) => BlockRoles.InTheWay(world.GetBlock(x, y, z).Id),
            (x, y, z) => ThingOf(built, runs, enclosureLayers, enclosed, x, y, z),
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

    /// <summary><b><c>OB40</c>, <c>OB41</c>, <c>OB42</c>, <c>OB50</c>: every goal is found and stood at</b>, a
    /// monument, a core and a wool room alike. A player walks out of its roof to open sky, unless it is a wool
    /// room whose roof an enclosure laid (<see cref="GoalEyes.EnclosureAt"/>), the ground around it sees it, attackers see it before most of their walk is done, and it is not
    /// raised high over the ground round it on a small platform (<see cref="GoalSight"/>). <b><c>WL23</c>: a wool
    /// room no enclosure roofs stands at a corner of the void</b> (<see cref="WoolRooms"/>). Each finding names
    /// the build step whose blocks roof or hide the goal. Asked where the walk has a built world's blocks to look
    /// through. <b><c>OB51</c></b>: a monument or core has no roof laid by a thing; a wool room's shell is its
    /// own roof, so rooms are not asked.</summary>
    [Check(CheckStation.Walk, Gate = "goals are found", Order = 3)]
    public static IEnumerable<Finding> GoalsAreFound(MapWalk walk)
    {
        if (walk.Eyes is not { } eyes || eyes.Goals.Count + eyes.Rooms.Count == 0) return Findings.None;
        var spawns = NavPoints.Of(walk.Doc, Bounds(walk.Ground), walk.Declared)
            .Where(point => point.Kind == "spawn").ToList();
        var ground = GoalSight.UnderSky(walk.Ground, eyes.Aloft);
        var goals = eyes.Goals.SelectMany(goal =>
            GoalSight.Check(GoalSight.Read(goal, ground, eyes.StopsSight, eyes.Stands, spawns), ground, eyes.CauseAt,
                eyes.ThingAt));
        var rooms = eyes.Rooms.SelectMany(room =>
        {
            var read = GoalSight.Read(room, ground, eyes.StopsSight, eyes.Stands, spawns);
            var faces = WoolRooms.Faces(room.Box.MinX, room.Box.MinZ, room.Box.LastX, room.Box.LastZ, eyes.IsVoid);
            var inEnclosure = read.Seat is not null && read.Roof(ground) is { } roof
                              && eyes.EnclosureAt?.Invoke(roof.X, roof.Y, roof.Z) == true;
            return GoalSight.Check(read, ground, eyes.CauseAt, inEnclosure: inEnclosure)
                .Concat(WoolRooms.Check(read, faces, inEnclosure));
        });
        return [.. goals, .. rooms];
    }

    private static (double, double, double, double) Bounds(WalkGround ground) =>
        (ground.Bounds.X, ground.Bounds.Z, ground.Bounds.MaxX, ground.Bounds.MaxZ);
}
