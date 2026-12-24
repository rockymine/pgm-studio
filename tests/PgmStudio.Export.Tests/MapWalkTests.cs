using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>What the finished map is judged by over its walk.</summary>
public sealed class MapWalkTests
{
    /// <summary>Two plates with forty blocks of void between them, and nothing bridging.</summary>
    private const string TwoIslands =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-20,"max_x":-20,"max_z":20,"height":1},
          {"id":"b","type":"rectangle","operation":"add","min_x":20,"min_z":-20,"max_x":60,"max_z":20,"height":1}],
         "groups":[]} }]}
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", Point = new Pt(-40, 2, 0), Yaw = 0 }],
        Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = new Pt(40, 2, 0) }],
    };

    private static MapWalk Walked(string layout)
    {
        var built = WorldBuilder.Build(layout, Intent());
        var doc = new Dict { ["name"] = "m", ["version"] = "1.0.0" };
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        return MapWalk.Built(built, doc);
    }

    [Test]
    public async Task A_board_cut_in_two_is_refused_once()
    {
        var refusals = MapCriteria.Of(Walked(TwoIslands)).Refusals;

        await Assert.That(refusals.Select(finding => finding.Name)).IsEquivalentTo(new[] { "everything reached" });
    }

    /// <summary>One plate eighty blocks across, open to the sky.</summary>
    private const string OnePlate =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":20,"height":1}],
         "groups":[]} }]}
        """;

    [Test]
    public async Task A_monument_in_the_open_is_found_and_its_box_is_what_the_eye_looks_for()
    {
        var intent = Intent() with
        {
            Wools = [],
            Destroyables = [new DestroyableIntent { Owner = "blue", Name = "Monument", Anchor = new Pt(30, 0, 0) }],
        };
        var built = WorldBuilder.Build(OnePlate, intent);
        var doc = new Dict { ["name"] = "m", ["version"] = "1.0.0" };
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        var walk = MapWalk.Built(built, doc);

        await Assert.That(Lookout.Box(walk.Space!.Record, walk.Space.Goals.Single().Goal)!.Value).IsEqualTo(built.Standing.BoxOf(built.Intent.Destroyables!.Single())!.Value);
        var found = MapCriteria.Of(walk);
        await Assert.That(found.Select(finding => finding.Rule)).DoesNotContain(ObjectiveRules.GoalBuried);
        await Assert.That(found.Select(finding => finding.Rule)).DoesNotContain(ObjectiveRules.GoalHidden);
    }

    /// <summary>A house at x 0 to 10 and a copied tree at x -6 whose crown of eight leaves has seven inside the house.</summary>
    private const string TreeIntoHouse =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-20,"max_x":60,"max_z":20,"height":10}],
         "groups":[]} }],
         "dressing":{"styles":{"cut":{"kind":"recipe","label":"tree","parts":[{"name":"foot","blocks":[[0,0,0,17,0]]},
             {"name":"trunk","blocks":[[0,1,0,17,0],[0,2,0,17,0]]},{"name":"crown","blocks":[[0,3,0,18,0],
              [8,3,0,18,0],[9,3,0,18,0],[10,3,0,18,0],[11,3,0,18,0],[12,3,0,18,0],[13,3,0,18,0],[14,3,0,18,0]]}]}},
           "props":[{"kind":"house","id":"h","wings":[{"corners":[[0,-6],[10,6]]}]},
                    {"kind":"recipe","id":"t","x":-6,"z":0,"seed":3,"style":"cut"}]}}
        """;

    [Test]
    public async Task A_crown_lost_to_a_house_is_reported_once_by_the_build_and_not_again_by_the_walk()
    {
        var intent = Intent() with { Spawns = [new SpawnIntent { Team = "red", Point = new Pt(-40, 11, 0), Yaw = 0 }], Wools = [] };
        var built = WorldBuilder.Build(TreeIntoHouse, intent);
        var doc = new Dict { ["name"] = "m", ["version"] = "1.0.0" };
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        const string crown = "tree keeps its crown";

        await Assert.That(built.Dressing.Declines.Select(finding => $"{finding.Name}: {finding.Message}").Count(said => said.StartsWith(crown, StringComparison.Ordinal))).IsEqualTo(1)
            .Because(string.Join(" | ", built.Dressing.Declines.Select(finding => finding.Message)));
        await Assert.That(MapCriteria.Failing(MapWalk.Built(built, doc)).Any(finding => finding.Name == crown)).IsFalse();
        await Assert.That(PgmStudio.Criteria.Judge.Ask(MapWalk.Built(built, doc).Space!, PgmStudio.Criteria.LossCriteria.TreeKeepsItsCrown).Count(judgement => !judgement.Met)).IsEqualTo(1);
    }
}
