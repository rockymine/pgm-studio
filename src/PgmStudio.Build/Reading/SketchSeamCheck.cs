using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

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
        var findings = new List<Finding>();

        foreach (var (zone, what) in areas.Select(area => (area, "build region")).Concat(lanes.Select(lane => (lane, "water lane"))))
        {
            var spawns = intent.Spawns.Where(spawn => spawn.Protection.Any(ring => ShapeRelation.Of(ring.Columns(), zone.Columns()).Joins))
                .Select(spawn => spawn.Id).ToList();
            if (spawns.Count > 0)
                findings.Add(Complaint(LayoutRules.ZoneTouchesSpawn,
                    $"{what} '{zone.Id}' touches the region of {(spawns.Count == 1 ? "spawn" : "spawns")} {Wording.Ids(spawns)}",
                    [zone.Id, .. spawns]));
        }

        foreach (var lane in lanes)
            foreach (var owner in lane.Cells().Where(ground.Filled.ContainsKey).Select(cell => ground.Filled[cell].Owner).Distinct())
                findings.Add(Complaint(LayoutRules.WaterLaneOverGround,
                    $"water lane '{lane.Id}' overlaps the ground of {Named(owner)}", Subjects(lane.Id, owner)));

        return findings;
    }

    // A piece and the owner of the ground it meets, where a group or a room owns it.
    private static string[] Subjects(string piece, string owner) => owner == SketchGround.GroundOwner ? [piece] : [piece, owner];

    private static string Named(string owner) => owner == SketchGround.GroundOwner ? "ground no group draws" : $"'{owner}'";

    private static Finding Complaint(string rule, string message, params string[] subjects) =>
        new(rule, message, Severity.Complaint, Subjects: subjects);
}
