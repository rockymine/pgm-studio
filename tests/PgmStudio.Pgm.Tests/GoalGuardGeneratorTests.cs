using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>The rule that keeps hills, flag holders and score boxes whole where players may place or break blocks.</summary>
public sealed class GoalGuardGeneratorTests
{
    private static readonly PieceId Hill = new(PieceKinds.ControlPoint, "hill", 0);

    private static MapIntent Intent(string? mode) => new()
    {
        Build = new BuildIntent { Mode = mode, Materials = ["leaves"] },
        ControlPoints = [new ControlPointIntent { Name = "Hill", Stamp = Hill }],
        Flags = [new FlagIntent { Posts = [new FlagPostIntent { X = 20.5, Z = 20.5, Height = new Height.Absolute(10) }] }],
        ScoreBoxes = [new ScoreBoxIntent { Team = "red", Box = new BlockCuboid(40, 10, 40, 43, 13, 42) }],
    };

    private static Standing Built(MapIntent intent)
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 9, 9, Hill, StampParts.Pad);
        return new Standing(intent, record);
    }

    private static Dict Regions(Dict doc) => (Dict)doc["regions"]!;

    private static Dict Generate(MapIntent intent, Dict? doc = null)
    {
        doc ??= [];
        IntentGenerator.Apply(doc, intent, Built(intent));
        return doc;
    }

    private static List<string?> RuledRegions(Dict doc) =>
        [.. ((List<object?>)doc["apply_rules"]!).Cast<Dict>().Select(rule => rule["region"] as string)];

    [Test]
    [Arguments(BuildModes.Only)]
    [Arguments(BuildModes.Void)]
    public async Task One_rule_forbids_every_edit_of_the_three_before_the_map_rule_decides(string mode)
    {
        var doc = Generate(Intent(mode));
        var rule = ((List<object?>)doc["apply_rules"]!).Cast<Dict>().Single(rule => rule["region"] as string == GoalGuardGenerator.RegionId);
        await Assert.That(rule["block"]).IsEqualTo("never");
        if (mode == BuildModes.Only) await Assert.That(RuledRegions(doc).IndexOf(GoalGuardGenerator.RegionId)).IsLessThan(RuledRegions(doc).IndexOf("everywhere"));

        var guarded = Regions(doc).Where(region => region.Key.StartsWith(GoalGuardGenerator.RegionId + "-", StringComparison.Ordinal))
            .Select(region => (Dict)region.Value!).Select(region => (Min: (Dict)region["min"]!, Max: (Dict)region["max"]!)).ToList();
        bool Guards(int x, int y, int z) => guarded.Any(box => new BlockCuboid(
            Convert.ToInt32(box.Min["x"]), Convert.ToInt32(box.Min["y"]), Convert.ToInt32(box.Min["z"]),
            Convert.ToInt32(box.Max["x"]), Convert.ToInt32(box.Max["y"]), Convert.ToInt32(box.Max["z"])).Contains(x, y, z));
        await Assert.That(Guards(2, 9, 2)).IsTrue().Because("the pad of the hill");
        await Assert.That(Guards(20, 9, 20) && Guards(20, 10, 20)).IsTrue().Because("the banner and the block under it");
        await Assert.That(Guards(39, 9, 39) && Guards(43, 13, 42)).IsTrue().Because("the floor, the wall and the cobweb row of the box");
        await Assert.That(Guards(10, 9, 10)).IsFalse();
    }

    [Test]
    public async Task A_map_nobody_edits_gets_no_second_rule_and_a_rebuild_replaces_the_first()
    {
        var doc = Generate(Intent(BuildModes.Only));
        Generate(Intent(BuildModes.Only), doc);
        await Assert.That(RuledRegions(doc).Count(region => region == GoalGuardGenerator.RegionId)).IsEqualTo(1);

        Generate(Intent(null), doc);
        await Assert.That(RuledRegions(doc)).DoesNotContain(GoalGuardGenerator.RegionId);
        await Assert.That(Regions(doc).Keys.Where(id => id.StartsWith(GoalGuardGenerator.RegionId, StringComparison.Ordinal))).IsEmpty();
    }

    [Test]
    public async Task A_scoring_map_that_states_no_build_rules_is_not_built_on()
    {
        var doc = new Dict();
        IntentGenerator.Apply(doc, Intent(null) with { Build = null, Spawns = [new SpawnIntent { Team = "red" }] });
        var rule = ((List<object?>)doc["apply_rules"]!).Cast<Dict>().Single(rule => rule["region"] as string == "everywhere");
        await Assert.That((rule["block_place"], rule["block_break"])).IsEqualTo(("never", "never"));
        var items = ((List<object?>)((Dict)((List<object?>)doc["kits"]!)[0]!)["items"]!).Cast<Dict>().Select(item => item["material"] as string).ToList();
        await Assert.That(items).DoesNotContain("wood");
    }
}
