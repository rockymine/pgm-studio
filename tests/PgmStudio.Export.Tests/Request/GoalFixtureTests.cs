using PgmStudio.World;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Builder;
using PgmStudio.Criteria;
using PgmStudio.Analysis.Playability;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>The goal reads over boards the studio builds, with their enclosures, markers and monuments in the
/// world.</summary>
public sealed class GoalFixtureTests
{
    private static string Lane(int laneEnd) => $$"""
    {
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
                new SpawnIntent { Team = "red", X = 0, Z = -10, Height = new Height.Absolute(13), Turn = 0 },
                new SpawnIntent { Team = "blue", X = 20, Z = 80, Height = new Height.Absolute(13), Turn = 180 },
            ],
            Destroyables = [new DestroyableIntent { Recipe = "pillar-3", Owner = "blue", Name = "Monument", Anchor = new Pt(0, 0, monumentZ) }],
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
        var (walk, built) = Walked(Lane(50), 35);
        var space = walk.Space!;
        var (goal, team) = space.Goals.Single();
        var sought = Lookout.Of(space, goal)!;

        await Assert.That(sought.Seat.Y).IsLessThanOrEqualTo(sought.Box.MinY);
        await Assert.That(sought.Box.Footprint.Contains(sought.Seat.Cell)).IsFalse();
        await Assert.That(sought.Outlook.SkyWalk).IsEqualTo(0);
        await Assert.That(team).IsEqualTo("blue");
        await Assert.That(Lookout.Walked(space, sought, space.Placed.Where(place => place.Word == PieceKinds.Spawn), WalkAim.Reach).Select(walked => walked.From.Team)).IsEquivalentTo(["red", "blue"]);
        await Assert.That(Lookout.Approaches(space, goal, PieceKinds.Spawn).Single().From.Team).IsEqualTo("red");
        var judged = CriteriaCatalogue.Judge(space, GoalSightCriteria.GoalNearOpenSky);
        await Assert.That(judged.Single().Met).IsTrue();
    }
}
