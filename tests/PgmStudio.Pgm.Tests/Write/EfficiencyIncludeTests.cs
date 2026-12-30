using System.Xml.Linq;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>The include that speeds up the attackers' pickaxe in place of the mode ladder.</summary>
public sealed class EfficiencyIncludeTests
{
    private static MapXml Map(int goalsEach, params string[] teams)
    {
        var map = new MapXml { Teams = [.. teams.Select(team => new Team { Id = team })] };
        foreach (var team in teams)
            for (var goal = 1; goal <= goalsEach; goal++) map.Destroyables.Add(new Destroyable { Owner = team, RegionId = $"{team}-goal-{goal}" });
        return map;
    }

    private static MapIntent Intent(string? longMatch) => new()
    {
        LongMatch = longMatch,
        Spawns = [new SpawnIntent { Team = "red" }, new SpawnIntent { Team = "blue" }],
        Destroyables = [new DestroyableIntent { Owner = "red", Materials = "obsidian" }],
    };

    [Test]
    public async Task Each_team_is_named_with_the_goals_it_attacks()
    {
        var map = Map(2, "red", "blue");
        EfficiencyInclude.Ensure(map, Intent(LongMatchEndings.EfficiencyVariables));

        await Assert.That(map.Includes).Contains(LongMatchEndings.EfficiencyVariables);
        await Assert.That(map.Constants).IsEquivalentTo(new Dictionary<string, string>
        {
            ["eff.modes-preset"] = EfficiencyInclude.Preset, ["eff.efficiency-tool"] = "diamond pickaxe",
            ["eff.team-1"] = "red", ["eff.t1-m1-region"] = "blue-goal-1", ["eff.t1-m2-region"] = "blue-goal-2",
            ["eff.team-2"] = "blue", ["eff.t2-m1-region"] = "red-goal-1", ["eff.t2-m2-region"] = "red-goal-2",
        });
    }

    [Test]
    public async Task A_map_the_include_cannot_cover_or_that_does_not_name_it_goes_without()
    {
        foreach (var (map, longMatch) in new[]
                 {
                     (Map(EfficiencyInclude.MaxGoals + 1, "red", "blue"), LongMatchEndings.EfficiencyVariables),
                     (Map(1, "red", "blue", "green"), LongMatchEndings.EfficiencyVariables),
                     (Map(1, "red", "blue"), null),
                 })
        {
            EfficiencyInclude.Ensure(map, Intent(longMatch));
            await Assert.That(map.Includes.Count + map.Constants.Count).IsEqualTo(0);
        }
    }

    [Test]
    public async Task The_include_replaces_the_modes_and_the_enchantment_it_sets_itself()
    {
        foreach (var (longMatch, modes, enchantment) in new[] { (null, 2, "efficiency:1"), (LongMatchEndings.EfficiencyVariables, 0, (string?)null) })
        {
            var intent = Intent(longMatch);
            await Assert.That(ObjectiveModes.For(intent).Count).IsEqualTo(modes);
            var doc = new Dict();
            IntentGenerator.Apply(doc, intent with { Build = new BuildIntent() });
            var items = (List<object?>)((Dict)((List<object?>)doc["kits"]!)[0]!)["items"]!;
            var pickaxe = items.Cast<Dict>().Single(item => ((string)item["material"]!).EndsWith("pickaxe", StringComparison.Ordinal));
            await Assert.That(pickaxe.GetValueOrDefault("enchantments") as string).IsEqualTo(enchantment);
        }
    }

    [Test]
    public async Task The_constants_of_an_include_are_written_before_it_and_read_back()
    {
        var map = Map(1, "red", "blue");
        EfficiencyInclude.Ensure(map, Intent(LongMatchEndings.EfficiencyVariables));
        var xml = XmlWriter.ToXml(map);
        var order = XDocument.Parse(xml).Root!.Elements().Select(element => element.Name.LocalName).ToList();

        await Assert.That(order.IndexOf("constants")).IsLessThan(order.IndexOf("include")).And.IsGreaterThan(-1);
        await Assert.That(MapParser.ParseXmlString(xml).Constants).IsEquivalentTo(map.Constants);
    }
}
