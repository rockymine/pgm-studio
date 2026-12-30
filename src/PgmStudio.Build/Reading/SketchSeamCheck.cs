using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>The rules about how the intent's areas and lanes sit on the ground the sketch builds.</summary>
public static class SketchSeamCheck
{
    /// <summary>What the intent's pieces break against the ground the layout builds; nothing where it builds
    /// no ground.</summary>
    public static Findings Check(string layoutJson, MapIntent intent)
    {
        if (SketchGround.Of(layoutJson, intent) is not { } ground) return Findings.None;
        var areas = (intent.Build?.Areas ?? []).Authored(intent.Symmetry);
        var lanes = (intent.WaterLanes?.Rects ?? []).Authored(intent.Symmetry);
        var zones = areas.Select(area => (area.Id, What: "build zone", Columns: area.Columns()))
            .Concat(lanes.Select(lane => (lane.Id, What: "water lane", Columns: lane.Columns()))).ToList();

        var rules = DressingScope.RulesOf(layoutJson);
        return new([.. TouchingSpawns(zones, intent, rules), .. OverGround([.. lanes.Select(lane => (lane.Id, lane.Columns()))], ground, rules)]);
    }

    private static IEnumerable<Finding> TouchingSpawns(IReadOnlyList<(string Id, string What, Columns Columns)> zones, MapIntent intent, IReadOnlyList<StatedRule>? rules)
    {
        var spawns = intent.Spawns.Select(spawn => (spawn.Id, Reach: Columns.Of(spawn.Protection.SelectMany(ring => ring.Columns().Grown(1)))))
            .Where(spawn => !spawn.Reach.IsEmpty).ToList();
        List<StatedRect> rects =
        [
            .. zones.Select(zone => Stated(LayoutRoles.ZoneArea, zone.Columns)),
            .. spawns.Select(spawn => Stated(LayoutRoles.SpawnReach, spawn.Reach)),
        ];
        return StatedCheck.Broken(PlayCriteria.ZoneOffSpawns, rects, rules).GroupBy(broken => broken.At).Select(broken =>
        {
            var zone = zones[broken.Key];
            var met = broken.Select(one => spawns[one.Against!.Value - zones.Count].Id).ToList();
            var raised = broken.First().Judgement.Raised();
            return raised with
            {
                Message = broken.First().Judgement.Noted($"{zone.What} '{zone.Id}' touches the region of {(met.Count == 1 ? "spawn" : "spawns")} {Wording.Ids(met)}"),
                Subjects = [zone.Id, .. met], Against = met is [var only] ? only : null,
                Measured = raised.Measured! with { Value = broken.Sum(one => one.Judgement.Measured!.Value) },
            };
        });
    }

    private static IEnumerable<Finding> OverGround(IReadOnlyList<(string Id, Columns Columns)> lanes, BoardGround ground, IReadOnlyList<StatedRule>? rules)
    {
        var owners = ground.Filled.GroupBy(entry => entry.Value.Owner).Select(owner => (Name: owner.Key, Columns: Columns.Of(owner.Select(entry => entry.Key)))).ToList();
        List<StatedRect> rects =
        [
            .. lanes.Select(lane => Stated(LayoutRoles.LaneArea, lane.Columns)),
            .. owners.Select(owner => Stated(LayoutRoles.DrawnGround, owner.Columns)),
        ];
        return StatedCheck.Broken(PlayCriteria.LaneOverVoid, rects, rules).Select(broken =>
        {
            var (lane, owner) = (lanes[broken.At], owners[broken.Against!.Value - lanes.Count].Name);
            return broken.Judgement.Raised() with
            {
                Message = broken.Judgement.Noted($"water lane '{lane.Id}' overlaps the ground of {Named(owner)}"), Subjects = Subjects(lane.Id, owner),
                Against = owner == SketchGround.GroundOwner ? null : owner,
            };
        });
    }

    private static StatedRect Stated(string role, Columns columns) =>
        new(role, columns.Bounds, Covers: columns);

    // A piece and the owner of the ground it meets, where a group or a room owns it.
    private static string[] Subjects(string piece, string owner) => owner == SketchGround.GroundOwner ? [piece] : [piece, owner];

    private static string Named(string owner) => owner == SketchGround.GroundOwner ? "ground no group draws" : $"'{owner}'";
}
