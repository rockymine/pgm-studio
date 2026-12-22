using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>The checks of the walk over a built world (<see cref="WalkChecks"/>): asked in order, the first gate that
/// refuses is traversability, and kit reach leaves an unwalkable wool to it.</summary>
public sealed class WalkChecksTests
{
    /// <summary>Two plates with forty blocks of void between them, and nothing bridging.</summary>
    private const string TwoIslands =
        """
        {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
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
    public async Task The_station_asks_its_gates_in_order()
    {
        await Assert.That(Checks.At(CheckStation.Walk)).IsEquivalentTo(new[]
        {
            "WalkChecks.Traversable", "WalkChecks.KitPaysForTheBridge", "WalkChecks.NoDeadGround",
            "WalkChecks.GoalsAreFound", "MapCriteria.Failing", "WalkChecks.GoalsBreak",
        }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_board_cut_in_two_is_refused_by_traversability_alone()
    {
        var asked = Checks.Each(CheckStation.Walk, Walked(TwoIslands));

        await Assert.That(Checks.FirstRefusing(asked)?.Gate).IsEqualTo("not traversable");
        await Assert.That(asked.Where(entry => entry.Gate != "not traversable")
            .SelectMany(entry => entry.Findings).Any(finding => finding.Rule == ExportRules.NotTraversable)).IsFalse();
    }

    /// <summary>One plate eighty blocks across, open to the sky.</summary>
    private const string OnePlate =
        """
        {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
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

        await Assert.That(walk.Eyes!.Goals.Single().Box).IsEqualTo(built.Standing.BoxOf(built.Intent.Destroyables!.Single())!.Value);
        var found = Checks.Each(CheckStation.Walk, walk).Single(entry => entry.Gate == "goals are found").Findings;
        await Assert.That(found.Select(finding => finding.Rule)).DoesNotContain(ObjectiveRules.GoalBuried);
        await Assert.That(found.Select(finding => finding.Rule)).DoesNotContain(ObjectiveRules.GoalHidden);
    }
}
