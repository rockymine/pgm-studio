using PgmStudio.World;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

/// <summary>PGM kills at once only with a sharp weapon or a powered bow, so a rage map's kit carries both.</summary>
public sealed class RageMapXmlTests
{
    private static string Xml(bool? rage)
    {
        var intent = new MapIntent { Rage = rage, Spawns = [new SpawnIntent { Team = "red", X = 0, Z = 0, Height = new Height.Absolute(8) }] };
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, intent);
        return MapXmlFile.Write(doc, isIntent: true, intent, worldBlocks: null, resources: []);
    }

    [Test]
    public async Task A_rage_map_hands_out_weapons_that_kill_at_once()
    {
        var xml = Xml(true);

        await Assert.That(xml).Contains(">sharpness</enchantment>");
        await Assert.That(xml).Contains(">power</enchantment>");
        await Assert.That(xml).DoesNotContain("infinity");
        await Assert.That(xml).DoesNotContain("golden apple");
    }

    [Test]
    public async Task A_rage_kill_pays_an_arrow_and_a_new_life_starts_with_one()
    {
        var doc = new Dictionary<string, object?>();
        var intent = new MapIntent { Rage = true, Spawns = [new SpawnIntent { Team = "red", X = 0, Z = 0, Height = new Height.Absolute(8) }] };
        IntentGenerator.Apply(doc, intent);
        var map = Deserializer.FromDict(doc);
        MapStandards.Apply(map, null);

        await Assert.That(map.ItemKeep).DoesNotContain("arrow");
        await Assert.That(map.ItemRemove).Contains("arrow");
        await Assert.That(map.KillRewards.Single().Items.Single(item => item.Material == "arrow").Amount).IsEqualTo(1);
        await Assert.That(map.Includes).DoesNotContain(MapStandards.KillRewardInclude);
    }

    [Test]
    public async Task A_map_without_rage_keeps_the_endless_bow()
    {
        var xml = Xml(null);

        await Assert.That(xml).Contains(">infinity</enchantment>");
        await Assert.That(xml).Contains("golden apple");
        await Assert.That(xml).DoesNotContain("sharpness");
    }

    [Test]
    public async Task A_map_that_already_states_rage_keeps_its_weapons_when_the_intent_says_nothing()
    {
        var doc = new Dictionary<string, object?>();
        var spawns = new List<SpawnIntent> { new() { Team = "red", X = 0, Z = 0, Height = new Height.Absolute(8) } };
        IntentGenerator.Apply(doc, new MapIntent { Rage = true, Spawns = spawns });
        var silent = new MapIntent { Spawns = spawns };
        IntentGenerator.Apply(doc, silent);
        var xml = MapXmlFile.Write(doc, isIntent: true, silent, worldBlocks: null, resources: []);

        await Assert.That(xml).Contains("<rage");
        await Assert.That(xml).Contains(">sharpness</enchantment>");
        await Assert.That(xml).Contains(">power</enchantment>");
        await Assert.That(xml).DoesNotContain("infinity");
    }
}
