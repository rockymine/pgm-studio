using PgmStudio.Build.Builder;
using PgmStudio.Criteria;
using PgmStudio.Analysis.Playability;
using PgmStudio.Vocabulary;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>The goal reads over boards the studio builds, with their enclosures, markers and monuments in the
/// world.</summary>
public sealed class GoalFixtureTests
{
    private static string Lane(int laneEnd) => $$"""
    {
      "setup": { "mirror_mode": "none", "center": { "cx": 0, "cz": 0 } },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "land", "type": "polygon", "operation": "add", "floor": 0, "height": 12,
            "vertices": [[-30, -20], [30, -20], [30, 90], [-30, 90]] },
          { "id": "lane", "type": "polygon", "operation": "enclose", "floor": 0, "height": 8,
            "vertices": [[-4, 20], [5, 20], [5, {{laneEnd}}], [-4, {{laneEnd}}]], "entries": [{ "edge": 0, "width": 5 }] }
        ],
        "groups": []
      } }]
    }
    """;

    private static (MapWalk Walk, BuiltWorld Built) Walked(string board, int monumentZ)
    {
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
            Spawns =
            [
                new SpawnIntent { Team = "red", Point = new Pt(0, 13, -10), Yaw = 0 },
                new SpawnIntent { Team = "blue", Point = new Pt(20, 13, 80), Yaw = 180 },
            ],
            Destroyables = [new DestroyableIntent { Owner = "blue", Name = "Monument", Anchor = new Pt(0, 0, monumentZ) }],
        };
        var built = WorldBuilder.Build(board, intent);
        var doc = new Dict { ["name"] = "m", ["version"] = "1.0.0" };
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        return (MapWalk.Built(built, doc), built);
    }

    /// <summary>The monument floats over the enclosure's roof with its sky marker over it: neither its own
    /// blocks nor the marker roof it, and it is reached from beside it.</summary>
    [Test]
    public async Task A_monument_on_an_enclosure_roof_is_under_open_sky_reached_from_beside_it_and_defended_by_its_owner()
    {
        var (walk, _) = Walked(Lane(50), 35);
        var eyes = walk.Eyes!;
        var spawns = NavPoints.Of(walk.Doc, (walk.Ground.Bounds.MinX, walk.Ground.Bounds.MinZ, walk.Ground.Bounds.MaxX,
            walk.Ground.Bounds.MaxZ)).Where(point => point.Kind == "spawn").ToList();
        var ground = GoalSight.UnderSky(walk.Ground, eyes.Cover);
        var monument = eyes.Goals.Single();
        var read = GoalSight.Read(monument, ground, eyes.StopsSight, eyes.Stands, spawns);

        await Assert.That(read.Seat!.Value.Y).IsLessThanOrEqualTo(monument.Box.MinY);
        await Assert.That(monument.Box.Contains(read.Seat.Value.X, monument.Box.MinY, read.Seat.Value.Z)).IsFalse();
        await Assert.That(read.SkyWalk).IsEqualTo(0);
        await Assert.That(read.Journeys.Select(journey => (journey.Team, journey.Attacks)))
            .IsEquivalentTo([("red-team", true), ("blue-team", false)]);
        await Assert.That(GoalSightCriteria.Faults(read, ground, PgmStudio.Measures.Subject.Region(read.Goal.Name), [.. read.Goal.Box.Blocks()], causeAt: eyes.CauseAt)
                .Select(fault => fault.Criterion.Alias))
            .DoesNotContain(ObjectiveRules.GoalBuried);
    }
    /// <summary>The roof over an enclosure's lane is the enclosure's, and the land beside it is not.</summary>
    [Test]
    public async Task The_roof_over_an_enclosed_lane_is_laid_by_the_enclosure()
    {
        var (walk, built) = Walked(Lane(50), 80);
        var eyes = walk.Eyes!;
        var air = Enumerable.Range(1, 40).First(y => !eyes.StopsSight(0, y, 35));
        var roof = Enumerable.Range(air, 40).First(y => eyes.StopsSight(0, y, 35));
        var land = Enumerable.Range(1, 40).Last(y => eyes.StopsSight(20, y, 35));

        await Assert.That(eyes.EnclosureAt!(0, roof, 35)).IsTrue();
        await Assert.That(eyes.EnclosureAt!(20, land, 35)).IsFalse();
    }
}
