using PgmStudio.Analysis.Playability;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>What the <see cref="CheckStation.Walk"/> station reads: the walk over a map's world, against the
/// document that states what a match needs and where building is granted.</summary>
/// <param name="Doc">The map document: its spawns, objectives, kits and rules.</param>
/// <param name="Ground">The ground the walk runs over: the built world's on a board the studio builds
/// (<see cref="BuiltWalk"/>), the scan's on a map that ships its own world (<see cref="WorldWalk.Ground"/>).</param>
/// <param name="Zones">The edit pass over the same world, or null where there is none to read.</param>
/// <param name="Declared">Goals the document cannot carry yet (<see cref="NavPoints.Of"/>), or null.</param>
public sealed record MapWalk(Dict Doc, WalkGround Ground, Editability.Result? Zones = null,
    IReadOnlyList<NavPoint>? Declared = null)
{
    /// <summary>The walk over a board the studio has built, with the edit pass its bridges are read off.</summary>
    public static MapWalk Built(BuiltWorld built, Dict doc, IReadOnlyList<NavPoint>? declared = null)
    {
        var (ground, zones) = BuiltWalk.GroundAndZones(built, doc);
        return new MapWalk(doc, ground, zones, declared);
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
}
