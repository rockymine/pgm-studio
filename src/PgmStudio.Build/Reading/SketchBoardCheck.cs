using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Evaluate.Terms;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The rules on the gaps, corners, rooms and build areas of the ground a sketch builds.</summary>
public static class SketchBoardCheck
{
    /// <summary>What the board the layout and the intent build breaks; nothing where it builds no ground.</summary>
    public static Findings Check(string layoutJson, MapIntent intent)
    {
        if (SketchGround.Of(layoutJson, intent) is not { } ground) return Findings.None;
        BoardStructure structure;
        try { structure = BoardDeriver.Derive(ground); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException)
        { return Findings.None; }
        var rooms = ground.SpawnOwners.Concat(ground.WoolOwners).ToHashSet(StringComparer.Ordinal);
        var zoneOf = new Dictionary<(int X, int Z), string>();
        foreach (var area in (intent.Build?.Areas ?? []).Authored(intent.Symmetry))
            foreach (var cell in area.Cells())
                zoneOf.TryAdd(cell, area.Id);
        return new Findings([
            .. BoardEdges.Check(structure, rooms), .. ZoneReach.Check(structure, zoneOf),
            .. Corners(structure, intent), .. RoomsAtSpawn(intent), .. BandNearWool(structure, intent), .. Zoneless(ground),
        ]);
    }

    private static IEnumerable<Finding> Zoneless(BoardGround ground) =>
        ground.Build.Count > 0 ? [] : [new Finding(LayoutRules.NoBuildRegion, "the map has no build area", Severity.Complaint)];

    private static IEnumerable<Finding> Corners(BoardStructure board, MapIntent intent) =>
        CriteriaCatalogue.Judge(BoardReading.Space(board, intent), LayoutCriteria.LandMeetsByEdge).Where(judgement => !judgement.Met).Select(judgement => judgement.Raised());

    // WL14 on the placed rooms: a wool's room sharing an edge with the room of a spawn of the team that owns it, at
    // any image. A room the wool's team defends from its doorstep is not attacked through a lane.
    private static IEnumerable<Finding> RoomsAtSpawn(MapIntent intent)
    {
        var spawns = intent.Spawns.Where(spawn => spawn.Protection.Count > 0)
            .Select(spawn => (spawn.Id, spawn.Team, Room: spawn.Protection.Ground())).ToList();
        foreach (var wool in (intent.Wools ?? []).Where(wool => wool.Protection.Count > 0))
        {
            var room = wool.Protection.Ground();
            foreach (var spawn in spawns.Where(spawn => spawn.Team == wool.Owner))
                if (ShapeRelation.Of(room, spawn.Room) is { SharesEdge: true } relation)
                    yield return new Finding(LayoutRules.WoolRoomTouchesSpawn,
                        $"the room of wool '{wool.Id}' shares {Wording.Count(relation.EdgeLength, "block")} of edge with the "
                        + $"room of spawn '{spawn.Id}' of its own team", Severity.Complaint, Subjects: [wool.Id, spawn.Id]);
        }
    }

    /// <summary>How near the build band between two fronts may come to a wool's room, in blocks.</summary>
    public const int BandWoolClearanceBlocks = 10;

    // BZ6 on the board: the build cells joining two fronts reaching nearer than BandWoolClearanceBlocks to a wool's
    // room at any image, which puts the room on the crossing rather than behind a lane.
    private static IEnumerable<Finding> BandNearWool(BoardStructure board, MapIntent intent)
    {
        var band = Columns.Of(board.BuildKindOf.Where(entry => entry.Value == "front-front").Select(entry => entry.Key).Select(column => (Column)column));
        if (band.IsEmpty) yield break;
        foreach (var wool in (intent.Wools ?? []).Where(wool => wool.Protection.Count > 0))
            if (ShapeRelation.Of(band, wool.Protection.Ground()) is var relation && relation.NearerThan(BandWoolClearanceBlocks))
                yield return new Finding(LayoutRules.MidZoneNearWool,
                    $"the build band between the fronts comes {Wording.Count(relation.Gap, "block")} from the room of wool '{wool.Id}', "
                    + $"less than {BandWoolClearanceBlocks} blocks", Severity.Complaint, Subjects: [wool.Id],
                    Measured: new Measurement(relation.Gap, Low: BandWoolClearanceBlocks));
    }
}
