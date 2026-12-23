using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The rules on the gaps, corners, rooms and build areas of the ground a sketch builds.</summary>
public static class SketchBoardCheck
{
    /// <summary>The criteria on how the parts of a board touch.</summary>
    public static readonly IReadOnlyList<Criterion> Asked =
        [LayoutCriteria.LandMeetsByEdge, LayoutCriteria.MiddleZoneOffWoolRooms, WoolRoomCriteria.WoolRoomApartFromSpawn];

    /// <summary>What the board the layout and the intent build breaks; nothing where it builds no ground.</summary>
    public static Findings Check(string layoutJson, MapIntent intent)
    {
        if (SketchGround.Of(layoutJson, intent) is not { } ground || BoardReading.Structure(ground) is not { } structure) return Findings.None;
        var rooms = ground.SpawnOwners.Concat(ground.WoolOwners).ToHashSet(StringComparer.Ordinal);
        var zoneOf = new Dictionary<(int X, int Z), string>();
        foreach (var area in (intent.Build?.Areas ?? []).Authored(intent.Symmetry))
            foreach (var cell in area.Cells())
                zoneOf.TryAdd(cell, area.Id);
        return new Findings([
            .. BoardEdges.Check(structure, rooms), .. ZoneReach.Check(structure, zoneOf),
            .. CriteriaCatalogue.Judge(BoardReading.Space(structure, intent), Asked).Where(judgement => !judgement.Met).Select(judgement => judgement.Raised()), .. Zoneless(ground),
        ]);
    }

    private static IEnumerable<Finding> Zoneless(BoardGround ground) =>
        ground.Build.Count > 0 ? [] : [new Finding(LayoutRules.NoBuildRegion, "the map has no build area", Severity.Complaint)];
}
