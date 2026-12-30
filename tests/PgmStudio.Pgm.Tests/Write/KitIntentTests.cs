using System.Text.Json;
using System.Xml.Linq;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>A map states its kits, and the one called <see cref="SpawnKit.Id"/> is the one a player spawns with.</summary>
public sealed class KitIntentTests
{
    private static readonly KitIntent Archer = new()
    {
        Id = SpawnKit.Id,
        Items =
        [
            new KitItemIntent { Slot = 0, Material = "bow", Unbreakable = true, Enchantments = [new Enchantment("power"), new Enchantment("infinity")] },
            new KitItemIntent { Slot = 1, Material = "wood:5", Amount = 32 },
            new KitItemIntent { Slot = 9, Material = "arrow", Amount = 2 },
        ],
        Helmet = new KitItemIntent { Material = "leather helmet", TeamColor = true, Locked = true },
        Effects = [new KitEffectIntent("speed", "10s", 1)],
        GameMode = "adventure",
    };

    private static MapIntent With(params KitIntent[] kits) => new()
    {
        Teams = [new() { Id = "red-team", Name = "Red", Color = "red" }], Kits = [.. kits],
        Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(10) }],
    };

    private static MapXml Written(MapIntent intent)
    {
        var doc = new Dict();
        IntentGenerator.Apply(doc, intent);
        var map = Deserializer.FromDict(doc);
        MapStandards.Apply(map);
        return MapParser.ParseXmlString(XmlWriter.ToXml(map));
    }

    [Test]
    public async Task The_stated_spawn_kit_takes_the_place_of_the_studios()
    {
        var map = Written(With(Archer));
        var kit = map.Kits.Single();

        await Assert.That(map.Spawns.First().Kit).IsEqualTo(SpawnKit.Id);
        await Assert.That(kit.Items.Select(item => $"{item.Slot} {item.Item.Material}:{item.Item.Damage} {item.Item.Amount}"))
            .IsEquivalentTo(["0 bow:0 1", "1 wood:5 32", "9 arrow:0 2"]);
        await Assert.That(kit.Items.First().Item.Enchantments).IsEqualTo("power:1,infinity:1");
        await Assert.That(kit.Armor.Single().Item).Satisfies(item => item is { Material: "leather helmet", TeamColor: true, Locked: true });
        await Assert.That(kit.Effects.Single()).Satisfies(effect => effect is { Type: "speed", Duration: "10s", Amplifier: 1 });
    }

    [Test]
    public async Task Only_what_is_built_with_counts_as_the_blocks_of_a_kit()
    {
        await Assert.That(SpawnKit.Blocks(With(Archer), null)).IsEquivalentTo([new KitStack("wood:5", 32)]);
        await Assert.That(Written(With(Archer)).KillRewards.SelectMany(reward => reward.Items).Select(item => item.Material)).DoesNotContain("arrow");
    }

    [Test]
    public async Task Another_kit_stands_beside_the_studios_spawn_kit()
    {
        var map = Written(With(Archer with { Id = "archer" }));

        await Assert.That(map.Kits.Select(kit => kit.Id)).IsEquivalentTo(["archer", SpawnKit.Id]);
    }

    [Test]
    public async Task The_wool_rooms_let_a_player_place_the_blocks_of_the_stated_kit()
    {
        var stated = Archer with { Items = [.. Archer.Items, new KitItemIntent { Material = "stained clay:14", Amount = 8, TeamColor = true }] };
        var intent = With(stated) with
        {
            Teams = [new() { Id = "red-team", Name = "Red", Color = "red" }, new() { Id = "blue-team", Name = "Blue", Color = "blue" }],
            Wools = [new WoolIntent { Owner = "red-team", Protection = [new Rectangle(95, 45, 105, 55)], Spawn = WoolSpawnIntent.At(new Pt(100.5, 13, 50.5)) }],
        };
        var placed = Materials(intent);
        var studio = Materials(intent with { Kits = null });

        await Assert.That(placed).Contains("wood:5").And.Contains("stained clay").And.DoesNotContain("wood");
        await Assert.That(studio).Contains("wood").And.Contains("stained clay").And.DoesNotContain("wood:5");
    }

    /// <summary>The materials the written XML's filters name.</summary>
    private static List<string> Materials(MapIntent intent) =>
        [.. XDocument.Parse(Xml(intent)).Descendants("filters").Descendants("material").Select(element => element.Value)];

    [Test]
    [Arguments("stone_pickaxe", "stone pickaxe")]
    [Arguments("gold_pickaxe", "gold pickaxe")]
    [Arguments("iron_sword", null)]
    public async Task The_long_match_names_the_pickaxe_of_the_stated_kit(string material, string? tool)
    {
        var intent = With(Archer with { Items = [new KitItemIntent { Material = material }] }) with
        {
            LongMatch = LongMatchEndings.EfficiencyVariables,
            Destroyables = [new DestroyableIntent { Owner = "red-team", Materials = "obsidian" }],
        };
        var map = new MapXml { Teams = [new Team { Id = "red" }, new Team { Id = "blue" }] };
        map.Destroyables.Add(new Destroyable { Owner = "red", RegionId = "goal" });
        EfficiencyInclude.Ensure(map, intent);

        await Assert.That(map.Constants.GetValueOrDefault("eff.efficiency-tool")).IsEqualTo(tool);
        await Assert.That(map.Includes.Contains(LongMatchEndings.EfficiencyVariables)).IsEqualTo(tool is not null);
    }

    [Test]
    public async Task The_studios_kit_stated_writes_the_same_map_xml()
    {
        var studio = With() with { Kits = null };
        var stated = studio with
        {
            Kits = [JsonDocument.Parse(File.ReadAllText(Example())).RootElement.GetProperty("body").Deserialize<KitIntent>(JsonSerializerOptions.Web)!],
        };

        await Assert.That(Xml(stated)).IsEqualTo(Xml(studio));
    }

    private static string Xml(MapIntent intent)
    {
        var doc = new Dict();
        IntentGenerator.Apply(doc, intent);
        var map = Deserializer.FromDict(doc);
        MapStandards.Apply(map);
        return XmlWriter.ToXml(map);
    }

    private static string Example()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "docs", "examples"))) folder = folder.Parent;
        return Path.Combine(folder!.FullName, "docs", "examples", "configure", "studio-spawn-kit.json");
    }

    [Test]
    public async Task A_duration_PGM_cannot_read_is_refused_in_the_written_file()
    {
        var kit = Archer with { Effects = [new KitEffectIntent("speed", "2 seconds")] };

        await Assert.That(LoadCheck.Of(new FinishedMap(Xml(With(kit)))).Where(finding => finding.Message.Contains("2 seconds"))).IsNotEmpty();
        await Assert.That(LoadCheck.Of(new FinishedMap(Xml(With(Archer)))).Where(finding => finding.Message.Contains("10s"))).IsEmpty();
    }

    [Test]
    [Arguments("""{"id":"spawn kit"}""", "kits[0].id")]
    [Arguments("""{"id":"a","items":[{"material":"stone swrod"}]}""", "kits[0].items[0].material")]
    [Arguments("""{"id":"a","items":[{"material":"bow","enchantments":[{"name":"powr"}]}]}""", "kits[0].items[0].enchantments[].name")]
    [Arguments("""{"id":"a","items":[{"material":"bow","slot":36}]}""", "kits[0].items[0].slot")]
    [Arguments("""{"id":"a","items":[{"material":"bow","amount":0}]}""", "kits[0].items[0].amount")]
    [Arguments("""{"id":"a","boots":{"material":"iron boot"}}""", "kits[0].boots.material")]
    [Arguments("""{"id":"a","effects":[{"type":"resistence"}]}""", "kits[0].effects[0].type")]
    [Arguments("""{"id":"a","gameMode":"adventur"}""", "kits[0].gameMode")]
    [Arguments("""{"id":"a","maxHealth":0}""", "kits[0].maxHealth")]
    public async Task What_PGM_cannot_read_is_refused_at_its_field(string kit, string field)
    {
        var stated = JsonSerializer.Deserialize<KitIntent>(kit, JsonSerializerOptions.Web)!;

        await Assert.That(DocumentCheck.Play(new MapDocuments(With(stated), null, null)).Where(finding => finding.Refuses).Select(finding => finding.Line)).Contains(line => line.Contains(field));
        await Assert.That(DocumentCheck.Play(new MapDocuments(With(Archer), null, null)).Where(finding => finding.Refuses && finding.Line.Contains("kits["))).IsEmpty();
    }
}
