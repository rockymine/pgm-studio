using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Teams-slice generator (declarative authoring). Asserts the emitted structure and the
/// <b>mirror property</b>: what the generator produces, the categorizer reads back as the same intent
/// (spawn/point + spawn/protection) — the mirror property, docs/pgm/new-map-authoring.md §6.
/// </summary>
public sealed class TeamsGeneratorTests
{
    private static Dict Map() => new()
    {
        ["teams"] = new List<object?>
        {
            new Dict { ["id"] = "red-team", ["color"] = "red", ["name"] = "Red", ["max_players"] = 20 },
            new Dict { ["id"] = "blue-team", ["color"] = "blue", ["name"] = "Blue", ["max_players"] = 20 },
        },
        ["regions"] = new Dict(),
        ["filters"] = new Dict(),
        ["spawns"] = new List<object?>(),
        ["apply_rules"] = new List<object?>(),
    };

    private static MapIntent Intent() => new()
    {
        Spawns =
        [
            new SpawnIntent { Team = "red-team",  X = 10, Z = 10, Height = new Height.Absolute(12),   Protection = [new Rectangle(0, 0, 20, 20)] },
            new SpawnIntent { Team = "blue-team", X = -10, Z = -10, Height = new Height.Absolute(12), Protection = [new Rectangle(-20, -20, 0, 0)] },
        ],
    };

    private static Dict Regions(Dict d) => (Dict)d["regions"]!;
    private static Dict Filters(Dict d) => (Dict)d["filters"]!;
    private static List<object?> Spawns(Dict d) => (List<object?>)d["spawns"]!;
    private static Dict OnlyLink(Dict spawn) => ((List<object?>)spawn["regions"]!).OfType<Dict>().Single();
    private static List<object?> Rules(Dict d) => (List<object?>)d["apply_rules"]!;

    [Test]
    public async Task Generates_point_protection_filter_rule_and_link_per_team()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, Intent());

        await Assert.That(Regions(doc).ContainsKey("red-spawn-point")).IsTrue();
        await Assert.That(Regions(doc).ContainsKey("red-spawn")).IsTrue();
        await Assert.That(Filters(doc).Count).IsEqualTo(0);   // the team id is the filter

        var redSpawn = Spawns(doc).OfType<Dict>().FirstOrDefault(s => OnlyLink(s)["region"] as string == "red-spawn-point");
        await Assert.That(redSpawn).IsNotNull();
        await Assert.That(redSpawn!["team"]).IsEqualTo("red-team");

        var redRule = Rules(doc).OfType<Dict>().FirstOrDefault(r => r.GetValueOrDefault("region") as string == "red-spawn");
        await Assert.That(redRule).IsNotNull();
        await Assert.That(redRule!["enter"]).IsEqualTo("red-team");

        await Assert.That(Spawns(doc).Count).IsEqualTo(2);
    }

    [Test]
    public async Task Enter_is_per_team_and_block_protection_is_on_the_shared_spawns_union()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, Intent());

        // enter stays on the team's own rect; the block rule moves to the shared spawns union (template structure)
        var onRed = Rules(doc).OfType<Dict>().Where(r => r.GetValueOrDefault("region") as string == "red-spawn").ToList();
        await Assert.That(onRed.Count).IsEqualTo(1);
        await Assert.That(onRed.Single().GetValueOrDefault("enter")).IsEqualTo("red-team");

        var onSpawns = Rules(doc).OfType<Dict>().Where(r => r.GetValueOrDefault("region") as string == "spawns").ToList();
        await Assert.That(onSpawns.Single().GetValueOrDefault("block")).IsEqualTo("never");
        await Assert.That(((Dict)Regions(doc)["spawns"]!).GetValueOrDefault("type")).IsEqualTo("union");
    }

    /// <summary>One protected spawn is not a union of one: both its rules are stated on its own region.</summary>
    [Test]
    public async Task A_single_protected_spawn_carries_both_rules_itself()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8), Protection = [new Rectangle(0, 0, 10, 10)] }] });

        var onRed = Rules(doc).OfType<Dict>().Where(r => r.GetValueOrDefault("region") as string == "red-spawn").ToList();
        await Assert.That(onRed.Select(r => r.GetValueOrDefault("enter") ?? r.GetValueOrDefault("block")))
            .IsEquivalentTo(new object?[] { "red-team", "never" });
        await Assert.That(Regions(doc).ContainsKey("spawns")).IsFalse();
    }

    [Test]
    public async Task Generated_structure_reads_back_as_spawn_point_and_protection()   // the mirror property
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, Intent());
        var facets = RegionCategorizer.DeriveFacets(doc);

        await Assert.That(facets["red-spawn-point"].Category).IsEqualTo("spawn");
        await Assert.That(facets["red-spawn-point"].Subtype).IsEqualTo("point");
        await Assert.That(facets["red-spawn"].Category).IsEqualTo("spawn");
        await Assert.That(facets["red-spawn"].Subtype).IsEqualTo("protection");
        await Assert.That(facets["blue-spawn"].Subtype).IsEqualTo("protection");
    }

    /// <summary>A team with two spawns, each protected.</summary>
    private static MapIntent TwoRedSpawns() => new()
    {
        Spawns =
        [
            new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(98), Protection = [new Rectangle(-4, -4, 4, 4)] },
            new SpawnIntent { Team = "red-team", X = 0, Z = 40, Height = new Height.Absolute(21), Protection = [new Rectangle(-4, 36, 4, 44)] },
        ],
    };

    /// <summary>Both of a team's spawns are written under their own ids, and each reads back as a spawn.</summary>
    [Test]
    public async Task A_team_with_two_spawns_has_both_written()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, TwoRedSpawns());

        await Assert.That(Regions(doc).ContainsKey("red-spawn-point")).IsTrue();
        await Assert.That(Regions(doc).ContainsKey("red-spawn")).IsTrue();
        await Assert.That(Regions(doc).ContainsKey("red-spawn2-point")).IsTrue();
        await Assert.That(Regions(doc).ContainsKey("red-spawn2")).IsTrue();
        var linked = Spawns(doc).OfType<Dict>().Select(s => OnlyLink(s)["region"] as string ?? "").ToList();
        await Assert.That(linked).IsEquivalentTo(new[] { "red-spawn-point", "red-spawn2-point" });
        var facets = RegionCategorizer.DeriveFacets(doc);
        await Assert.That(facets["red-spawn2-point"].Subtype).IsEqualTo("point");
        await Assert.That(facets["red-spawn2"].Subtype).IsEqualTo("protection");
    }

    /// <summary>A second generation from one of the two spawns leaves none of the other behind.</summary>
    [Test]
    public async Task Dropping_a_teams_second_spawn_leaves_nothing_of_it()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, TwoRedSpawns());
        TeamsGenerator.Apply(doc, TwoRedSpawns() with { Spawns = [TwoRedSpawns().Spawns[0]] });

        await Assert.That(Regions(doc).Keys.Any(id => id.StartsWith("red-spawn2"))).IsFalse();
        await Assert.That(Spawns(doc).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Reapplying_is_idempotent()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, Intent());
        TeamsGenerator.Apply(doc, Intent());

        await Assert.That(Spawns(doc).Count).IsEqualTo(2);
        await Assert.That(Regions(doc).Keys.Count(k => k.EndsWith("-spawn-point"))).IsEqualTo(2);
        await Assert.That(Rules(doc).Count).IsEqualTo(3);   // an enter per team + block-on-spawns
        await Assert.That(Regions(doc).ContainsKey("spawns")).IsTrue();
        await Assert.That(((List<object?>)doc["kits"]!).Count).IsEqualTo(1);   // the spawn kit, not duplicated
    }

    [Test]
    public async Task Multi_rect_protection_unions_the_rects_into_the_spawn_region()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8), Protection = [new Rectangle(0, 0, 10, 10), new Rectangle(10, 0, 20, 5)] }],
        });

        // the two rects are numbered children unioned into the team's spawn region
        await Assert.That(Regions(doc).ContainsKey("red-spawn-1")).IsTrue();
        await Assert.That(Regions(doc).ContainsKey("red-spawn-2")).IsTrue();
        var union = (Dict)Regions(doc)["red-spawn"]!;
        await Assert.That(union["type"]).IsEqualTo("union");
        await Assert.That(((List<object?>)union["children"]!).Cast<string>()).IsEquivalentTo(new[] { "red-spawn-1", "red-spawn-2" });

        // the enter rule and, the spawn being the only one, the block rule both reference the per-team union
        var enter = Rules(doc).OfType<Dict>().Single(r => r.GetValueOrDefault("enter") is not null);
        await Assert.That(enter["region"]).IsEqualTo("red-spawn");
        await Assert.That(enter["enter"]).IsEqualTo("red-team");
        await Assert.That(Rules(doc).OfType<Dict>().Single(r => r.GetValueOrDefault("block") is not null)["region"])
            .IsEqualTo("red-spawn");

        // the union + its rect children all read back as spawn/protection (the mirror property)
        var facets = RegionCategorizer.DeriveFacets(doc);
        foreach (var id in new[] { "red-spawn", "red-spawn-1", "red-spawn-2" })
        {
            await Assert.That(facets[id].Category).IsEqualTo("spawn");
            await Assert.That(facets[id].Subtype).IsEqualTo("protection");
        }
    }

    [Test]
    public async Task Multi_rect_protection_is_idempotent_and_drops_stale_children_on_reshape()
    {
        var doc = Map();
        var intent = new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8), Protection = [new Rectangle(0, 0, 10, 10), new Rectangle(10, 0, 20, 5)] }] };
        TeamsGenerator.Apply(doc, intent);
        TeamsGenerator.Apply(doc, intent);

        await Assert.That(Regions(doc).Keys.Count(k => k is "red-spawn-1" or "red-spawn-2")).IsEqualTo(2);

        // re-applying with a single-rect protection drops the now-stale numbered children
        TeamsGenerator.Apply(doc, new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8), Protection = [new Rectangle(0, 0, 10, 10)] }] });
        await Assert.That(Regions(doc).Keys.Any(k => k is "red-spawn-1" or "red-spawn-2")).IsFalse();
        await Assert.That(((Dict)Regions(doc)["red-spawn"]!)["type"]).IsEqualTo("rectangle");
    }

    [Test]
    public async Task Spawn_without_protection_emits_point_only()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 1, Z = 3, Height = new Height.Absolute(2) }] });

        await Assert.That(Regions(doc).ContainsKey("red-spawn-point")).IsTrue();
        await Assert.That(Regions(doc).ContainsKey("red-spawn")).IsFalse();
        await Assert.That(Filters(doc).Count).IsEqualTo(0);
        await Assert.That(Rules(doc).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Emits_the_standard_spawn_kit()   // blocking gap #1
    {
        var doc = new Dict { ["regions"] = new Dict(), ["spawns"] = new List<object?>(), ["kits"] = new List<object?>() };
        TeamsGenerator.Apply(doc, new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8) }] });

        var kits = (List<object?>)doc["kits"]!;
        var kit = kits.OfType<Dict>().FirstOrDefault(k => k.GetValueOrDefault("id") as string == "spawn-kit");
        await Assert.That(kit).IsNotNull();
        await Assert.That(kits.Count).IsEqualTo(1);

        var items = ((List<object?>)kit!["items"]!).OfType<Dict>().ToList();
        var armor = ((List<object?>)kit["armor"]!).OfType<Dict>().ToList();
        string Mat(IEnumerable<Dict> xs, string m) => xs.First(x => x["material"] as string == m)["material"] as string ?? "";

        // Standard preset: infinity bow + a single arrow, the two staple items, chainmail leggings, 4 armour pieces
        var bow = items.First(i => i["material"] as string == "bow");
        await Assert.That(bow["enchantments"]).IsEqualTo("infinity:1");
        var arrow = items.First(i => i["material"] as string == "arrow");
        await Assert.That(arrow.ContainsKey("amount")).IsFalse();   // amount 1 (omitted) — infinity makes it endless
        await Assert.That(Mat(items, "golden apple")).IsEqualTo("golden apple");
        await Assert.That(Mat(items, "water bucket")).IsEqualTo("water bucket");
        await Assert.That(armor.Count).IsEqualTo(4);
        await Assert.That(Mat(armor, "chainmail leggings")).IsEqualTo("chainmail leggings");

        // damage immunity for the first seconds of a life, which runs out by itself
        var effects = ((List<object?>)kit["effects"]!).OfType<Dict>().ToList();
        var resist = effects.First(e => e["type"] as string == "damage resistance");
        await Assert.That(resist["duration"]).IsEqualTo("5s");

        // the spawn kit empties what the last life left
        await Assert.That(kit["clear"] as bool?).IsTrue();
    }

    [Test]
    public async Task The_kit_pickaxe_is_paired_to_an_obsidian_destroyable()   // MG18
    {
        var doc = new Dict { ["regions"] = new Dict(), ["spawns"] = new List<object?>(), ["kits"] = new List<object?>() };
        TeamsGenerator.Apply(doc, new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8) }],
            Destroyables = [new DestroyableIntent { Owner = "red-team", Name = "Red Monument", Materials = "obsidian", Anchor = new(0, 8, 0), Height = new Height.Area(4) }],
        });

        var kit = ((List<object?>)doc["kits"]!).OfType<Dict>().First(k => k.GetValueOrDefault("id") as string == "spawn-kit");
        var pickaxe = ((List<object?>)kit["items"]!).OfType<Dict>().First(i => (i["material"] as string)?.EndsWith("pickaxe") == true);
        await Assert.That(pickaxe["material"]).IsEqualTo("diamond pickaxe");
    }

    [Test]
    public async Task The_kit_keeps_the_default_iron_pickaxe_with_no_destroy_goal()
    {
        var doc = new Dict { ["regions"] = new Dict(), ["spawns"] = new List<object?>(), ["kits"] = new List<object?>() };
        TeamsGenerator.Apply(doc, new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8) }] });

        var kit = ((List<object?>)doc["kits"]!).OfType<Dict>().First(k => k.GetValueOrDefault("id") as string == "spawn-kit");
        var pickaxe = ((List<object?>)kit["items"]!).OfType<Dict>().First(i => (i["material"] as string)?.EndsWith("pickaxe") == true);
        await Assert.That(pickaxe["material"]).IsEqualTo("iron pickaxe");
    }

    private static List<string> KitMaterials(BuildIntent? build)
    {
        var doc = new Dict { ["regions"] = new Dict(), ["spawns"] = new List<object?>(), ["kits"] = new List<object?>() };
        TeamsGenerator.Apply(doc, new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8) }], Build = build });
        var kit = ((List<object?>)doc["kits"]!).OfType<Dict>().Single();
        return [.. ((List<object?>)kit["items"]!).OfType<Dict>().Select(item => (string)item["material"]!)];
    }

    [Test]
    public async Task A_board_nobody_builds_on_hands_out_no_block_and_no_tool_to_dig_with()
    {
        var materials = KitMaterials(new BuildIntent { Mode = BuildModes.Never });

        await Assert.That(materials).IsEquivalentTo(new[] { "iron sword", "bow", "golden apple", "arrow" });
    }

    [Test]
    public async Task A_board_built_on_hands_out_wood_clay_and_the_tools()
    {
        var materials = KitMaterials(new BuildIntent { Mode = BuildModes.Void });

        foreach (var expected in new[] { "wood", "stained clay", "iron pickaxe", "iron axe", "iron spade", "shears", "water bucket" })
            await Assert.That(materials).Contains(expected);
    }

    [Test]
    public async Task An_only_board_hands_out_a_stack_of_each_material_and_kills_pay_it_back()
    {
        var doc = new Dict();
        IntentGenerator.Apply(doc, new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8) }],
            Build = new BuildIntent { Mode = BuildModes.Only, Materials = ["leaves", "wool:14"] },
        });
        var map = Deserializer.FromDict(doc);

        var stacks = map.Kits.Single().Items.Where(item => item.Item.Amount > 1).Select(item => item.Item).ToList();
        await Assert.That(stacks.Select(item => (item.Material, item.Damage, item.Amount)))
            .IsEquivalentTo(new[] { ("leaves", 0, SpawnKit.Stack), ("wool", 14, SpawnKit.Stack) });
        await Assert.That(map.Kits.Single().Items.Select(item => item.Item.Material)).DoesNotContain("wood");

        MapStandards.Apply(map);
        await Assert.That(map.KillRewards.Single().Items.Select(item => (item.Material, item.Damage)))
            .IsEquivalentTo(new[] { ("leaves", 0), ("wool", 14) });
    }

    [Test]
    public async Task Spawns_link_to_the_fixed_kit_id()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8) }] });
        var spawn = Spawns(doc).OfType<Dict>().First();
        await Assert.That(spawn["kit"]).IsEqualTo("spawn-kit");
    }

    [Test]
    public async Task Generates_the_observer_default_spawn()   // blocking gap #2
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8) }],
            Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(8), Turn = 180 },
        });

        await Assert.That(Regions(doc).ContainsKey("observer-spawn")).IsTrue();
        var obs = doc["observer_spawn"] as Dict;
        await Assert.That(obs).IsNotNull();
        await Assert.That(OnlyLink(obs!)["region"]).IsEqualTo("observer-spawn");
        await Assert.That(RegionCategorizer.DeriveFacets(doc)["observer-spawn"].Category).IsEqualTo("observer_spawn");
    }

    [Test]
    public async Task Propagates_yaw_and_observer_point_into_the_doc()
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 10, Height = new Height.Absolute(12), Turn = -45 }],
            Observer = new ObserverIntent { X = 3, Z = -7, Height = new Height.Absolute(9), Turn = 135 },
        });

        // team-spawn yaw lands on the spawn link
        var redSpawn = Spawns(doc).OfType<Dict>().Select(OnlyLink).First(link => link["region"] as string == "red-spawn-point");
        await Assert.That(redSpawn["yaw"]).IsEqualTo(-45.0);

        // observer point lands on the region (point regions store coords under "position"), yaw on the link
        var pos = (Dict)((Dict)Regions(doc)["observer-spawn"]!)["position"]!;
        await Assert.That(pos["x"]).IsEqualTo(3.0);
        await Assert.That(pos["y"]).IsEqualTo(9.0);
        await Assert.That(pos["z"]).IsEqualTo(-7.0);
        await Assert.That(OnlyLink((Dict)doc["observer_spawn"]!)["yaw"]).IsEqualTo(135.0);
    }

    [Test]
    public async Task Always_emits_a_default_spawn_even_without_observer_intent()   // PGM requires one
    {
        var doc = Map();
        TeamsGenerator.Apply(doc, new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 40, Z = -20, Height = new Height.Absolute(10) }] });

        var obs = doc["observer_spawn"] as Dict;
        await Assert.That(obs).IsNotNull();
        await Assert.That(OnlyLink(obs!)["region"]).IsEqualTo("observer-spawn");
        await Assert.That(Regions(doc).ContainsKey("observer-spawn")).IsTrue();
        await Assert.That(RegionCategorizer.DeriveFacets(doc)["observer-spawn"].Category).IsEqualTo("observer_spawn");
    }

    [Test]
    public async Task Generates_teams_from_intent()   // blocking gap #3
    {
        var doc = new Dict { ["regions"] = new Dict(), ["spawns"] = new List<object?>(), ["kits"] = new List<object?>() };
        TeamsGenerator.Apply(doc, new MapIntent
        {
            Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
            MaxPlayers = 12,
            Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8) }],
        });

        var teams = (List<object?>)doc["teams"]!;
        await Assert.That(teams.Count).IsEqualTo(2);
        var red = teams.OfType<Dict>().First(t => t.GetValueOrDefault("id") as string == "red-team");
        await Assert.That(red["max_players"]).IsEqualTo(12);
        await Assert.That(red["color"]).IsEqualTo("red");
    }

    [Test]
    public async Task Names_by_team_id_slug_not_raw_colour()   // slug fix
    {
        // a team whose colour is multi-word ("dark red") must still name regions/filters "red-*", not "dark red-*"
        var doc = new Dict
        {
            ["teams"] = new List<object?> { new Dict { ["id"] = "red-team", ["color"] = "dark red", ["name"] = "Red" } },
            ["regions"] = new Dict(), ["filters"] = new Dict(), ["spawns"] = new List<object?>(), ["apply_rules"] = new List<object?>(),
        };
        TeamsGenerator.Apply(doc, new MapIntent { Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8), Protection = [new Rectangle(0, 0, 10, 10)] }] });

        await Assert.That(Regions(doc).ContainsKey("red-spawn-point")).IsTrue();
        await Assert.That(Regions(doc).Keys.Any(k => k.Contains("dark"))).IsFalse();
        // the enter rule still names the real team id
        await Assert.That(Rules(doc).OfType<Dict>().Single(r => r.GetValueOrDefault("enter") is not null)["enter"])
            .IsEqualTo("red-team");
    }
}
