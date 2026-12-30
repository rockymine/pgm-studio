using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>
/// Wool-slice generator (declarative authoring). Asserts the objective structure (wool + monuments +
/// room + spawner + defense/edit wiring) and the mirror property: the room reads back as
/// <c>wool/room</c> and the spawn point as <c>wool/spawner</c>. See new-map-authoring.md,
/// filter-region-wiring.md templates 3 + 4.
/// </summary>
public sealed class WoolGeneratorTests
{
    private static Dict Map() => new()
    {
        ["teams"] = new List<object?>
        {
            new Dict { ["id"] = "red-team", ["color"] = "red", ["name"] = "Red" },
            new Dict { ["id"] = "blue-team", ["color"] = "blue", ["name"] = "Blue" },
        },
        ["regions"] = new Dict(), ["filters"] = new Dict(), ["apply_rules"] = new List<object?>(),
        ["wools"] = new List<object?>(), ["spawners"] = new List<object?>(),
    };

    // red owns the red wool; blue captures it (one monument).
    private static MapIntent Intent() => new()
    {
        Wools =
        [
            new WoolIntent
            {
                Owner = "red-team",
                Protection = [new Rectangle(0, 0, 10, 10)],
                Spawn = WoolSpawnIntent.At(new Pt(5.5, 10.2, 5.5)),
                Monuments = [new MonumentIntent { Team = "blue-team", Location = new Pt(-50, 8, -50) }],
            },
        ],
    };

    private static Dict Regions(Dict d) => (Dict)d["regions"]!;
    private static Dict Filters(Dict d) => (Dict)d["filters"]!;
    private static List<object?> Wools(Dict d) => (List<object?>)d["wools"]!;
    private static List<object?> Spawners(Dict d) => (List<object?>)d["spawners"]!;
    private static List<object?> Rules(Dict d) => (List<object?>)d["apply_rules"]!;

    private static Dict MapWithOwnerIn(string color)
    {
        var doc = Map();
        ((Dict)((List<object?>)doc["teams"]!)[0]!)["color"] = color;
        return doc;
    }

    /// <summary>A wool that states no colour stores for an owner in every colour a team may play in.</summary>
    [Test]
    public async Task A_wool_takes_the_dye_nearest_every_colour_a_team_may_play_in()
    {
        foreach (var color in TeamPalette.Order)
        {
            var doc = MapWithOwnerIn(color);
            WoolGenerator.Apply(doc, Intent());
            await Assert.That(Wools(doc).OfType<Dict>().Single()["color"]).IsEqualTo(WoolColors.Nearest(color)).Because(color);
        }
        await Assert.That(WoolColors.Nearest("dark red")).IsEqualTo("red");
    }

    [Test]
    public async Task A_team_colour_near_no_dye_is_refused_by_team_and_field()
    {
        var fault = Assert.Throws<EditException>(() => WoolGenerator.Apply(MapWithOwnerIn("chartreuse"), Intent()));
        await Assert.That(fault.Finding.Message).Contains("red-team").And.Contains("chartreuse");
        await Assert.That(fault.Finding.Field).IsEqualTo("teams[].color");
    }

    [Test]
    public async Task Builds_wool_room_spawn_monument_spawner_and_wiring()
    {
        var doc = Map();
        WoolGenerator.Apply(doc, Intent());

        await Assert.That(Regions(doc).ContainsKey("red-wool")).IsTrue();         // room
        await Assert.That(Regions(doc).ContainsKey("red-wool-spawn")).IsTrue();   // spawn point

        var wool = Wools(doc).OfType<Dict>().Single();
        await Assert.That(wool["color"]).IsEqualTo("red");
        await Assert.That(wool["wool_room_region"]).IsEqualTo("red-wool");
        // location = int-floored spawn point (5.5,10.2,5.5 -> 5,10,5)
        var loc = (Dict)wool["location"]!;
        await Assert.That(loc["x"]).IsEqualTo(5);
        await Assert.That(loc["y"]).IsEqualTo(10);
        await Assert.That(((List<object?>)wool["monuments"]!).Count).IsEqualTo(1);

        var sp = Spawners(doc).OfType<Dict>().Single();
        await Assert.That(sp["spawn_region"]).IsEqualTo("red-wool-spawn");
        await Assert.That(sp["player_region"]).IsEqualTo("red-wool");
        var item = (Dict)((List<object?>)sp["items"]!).Single()!;
        await Assert.That(item["material"]).IsEqualTo("wool");
        await Assert.That(item["damage"]).IsEqualTo(14);   // red dye id

        // the team id is the filter matching its members, so the owner's exclusion negates it directly
        await Assert.That(((Dict)Filters(doc)["not-red"]!)["child"]).IsEqualTo("red-team");
        // one room is no union: the wiring lives on the room itself
        await Assert.That(Regions(doc).ContainsKey("reds-woolrooms")).IsFalse();
        await Assert.That(Regions(doc).ContainsKey("woolrooms")).IsFalse();
        var onUnion = Rules(doc).OfType<Dict>().Where(r => r.GetValueOrDefault("region") as string == "red-wool").ToList();
        await Assert.That(onUnion.Any(r => r.GetValueOrDefault("enter") as string == "not-red")).IsTrue();
        await Assert.That(onUnion.Any(r => r.GetValueOrDefault("block") as string == "reds-woolrooms-filter")).IsTrue();
        // the room filter = all(not-<owner>, woolrooms-filter)
        var roomFilter = (Dict)Filters(doc)["reds-woolrooms-filter"]!;
        await Assert.That(roomFilter["type"]).IsEqualTo("all");
        await Assert.That(((List<object?>)roomFilter["children"]!).Cast<string>()).IsEquivalentTo(new[] { "not-red", "woolrooms-filter" });
    }

    [Test]
    public async Task A_wool_supplied_by_a_chest_writes_no_spawner_and_keeps_its_location_and_room()
    {
        var doc = Map();
        var intent = Intent();
        WoolGenerator.Apply(doc, intent with { Wools = [intent.Wools![0] with { Supply = WoolSupplies.Chest }] });

        await Assert.That(Spawners(doc).Count).IsEqualTo(0);
        await Assert.That(Regions(doc).ContainsKey("red-wool-spawn")).IsFalse();
        await Assert.That(Regions(doc).ContainsKey("red-wool")).IsTrue();
        var wool = Wools(doc).OfType<Dict>().Single();
        var loc = (Dict)wool["location"]!;
        await Assert.That((loc["x"], loc["y"], loc["z"])).IsEqualTo(((object?)5, (object?)10, (object?)5));
        await Assert.That(Rules(doc).OfType<Dict>().Any(r => r.GetValueOrDefault("use") as string == "deny(all(red-team,chest-filter))")).IsTrue();
    }

    [Test]
    public async Task A_wool_switched_from_a_chest_back_to_a_spawner_gets_its_spawner_again()
    {
        var doc = Map();
        var intent = Intent();
        WoolGenerator.Apply(doc, intent with { Wools = [intent.Wools![0] with { Supply = WoolSupplies.Chest }] });
        WoolGenerator.Apply(doc, intent);
        await Assert.That(Spawners(doc).Count).IsEqualTo(1);

        WoolGenerator.Apply(doc, intent with { Wools = [intent.Wools![0] with { Supply = WoolSupplies.Chest }] });
        await Assert.That(Spawners(doc).Count).IsEqualTo(0);
        await Assert.That(Regions(doc).ContainsKey("red-wool-spawn")).IsFalse();
    }

    [Test]
    public async Task The_owner_cannot_open_a_chest_inside_their_own_wool_rooms()
    {
        var doc = Map();
        WoolGenerator.Apply(doc, Intent());

        // A named material filter, because the deny expression references it by id.
        var chest = (Dict)Filters(doc)["chest-filter"]!;
        await Assert.That(chest["type"]).IsEqualTo("material");
        await Assert.That(chest["material"]).IsEqualTo("chest");

        var deny = Rules(doc).OfType<Dict>()
            .Single(r => r.GetValueOrDefault("region") as string == "red-wool"
                         && r.ContainsKey("use"));
        await Assert.That(deny["use"]).IsEqualTo("deny(all(red-team,chest-filter))");

        // It reaches the XML intact — the expression is an attribute value, not an id to resolve.
        var xml = Pgm.XmlWriter.ToXml(Pgm.Deserializer.FromDict(doc));
        await Assert.That(xml).Contains("<material id=\"chest-filter\">chest</material>");
        await Assert.That(xml).Contains("<apply use=\"deny(all(red-team,chest-filter))\" region=\"red-wool\"/>");
    }

    [Test]
    public async Task Woolrooms_filter_whitelists_the_kit_blocks_water_and_breakable_decor()
    {
        var doc = Map();
        WoolGenerator.Apply(doc, Intent());
        var f = Filters(doc);
        await Assert.That(((Dict)f["woolrooms-filter"]!)["type"]).IsEqualTo("any");
        // the leaves: cobweb / stained glass + panes (break) and wood / clay (place)
        var mats = f.Values.OfType<Dict>().Where(x => x.GetValueOrDefault("type") as string == "material")
            .Select(x => x["material"] as string).ToList();
        foreach (var m in new[] { "web", "stained glass", "stained glass pane", "wood", "stained clay", "water", "stationary water" })
            await Assert.That(mats).Contains(m);
        // water is player-caused (an <all> of cause=player + the water materials)
        await Assert.That(f.Values.OfType<Dict>().Any(x => x.GetValueOrDefault("type") as string == "cause" && x.GetValueOrDefault("cause") as string == "player")).IsTrue();
    }

    [Test]
    public async Task Every_door_a_room_can_be_stamped_with_is_one_the_filter_lets_an_attacker_break()
    {
        // The filter and the stamper read one table (DoorMaterials), and this is what that buys: a
        // door choice the whitelist did not name would stamp a cage nobody can open, which nothing else in
        // the pipeline would catch. Asserted against the vocabulary rather than a copy of the list, so adding
        // a door without whitelisting it fails here.
        var doc = Map();
        WoolGenerator.Apply(doc, Intent());
        var f = Filters(doc);

        var whitelisted = f.Values.OfType<Dict>()
            .Where(x => x.GetValueOrDefault("type") as string == "material")
            .Select(x => x["material"] as string).ToList();

        foreach (var choice in DoorMaterials.Breakable)
        {
            await Assert.That(whitelisted).Contains(choice.Block);
            await Assert.That(f.ContainsKey(choice.FilterId!)).IsTrue();
        }
    }

    [Test]
    public async Task Room_and_spawn_read_back_as_wool_room_and_spawner()   // mirror property
    {
        var doc = Map();
        WoolGenerator.Apply(doc, Intent());
        var facets = RegionCategorizer.DeriveFacets(doc);

        await Assert.That(facets["red-wool"].Category).IsEqualTo("wool");
        await Assert.That(facets["red-wool"].Subtype).IsEqualTo("room");
        await Assert.That(facets["red-wool-spawn"].Category).IsEqualTo("wool");
        await Assert.That(facets["red-wool-spawn"].Subtype).IsEqualTo("spawner");
    }

    [Test]
    public async Task Reapplying_is_idempotent()
    {
        var doc = Map();
        WoolGenerator.Apply(doc, Intent());
        WoolGenerator.Apply(doc, Intent());

        await Assert.That(Wools(doc).Count).IsEqualTo(1);
        await Assert.That(Spawners(doc).Count).IsEqualTo(1);
        await Assert.That(Rules(doc).Count).IsEqualTo(3);
        await Assert.That(Regions(doc).Keys.Count(k => k.StartsWith("red-wool"))).IsEqualTo(2);
    }

    [Test]
    public async Task Multiple_wools_per_team_share_room_filters()   // intra-team symmetry (≥2 wools/team)
    {
        // red defends two differently-coloured wools. The not- room filter is per-TEAM, so it
        // must be shared — a second same-owner wool would collide on the 'not-red' filter id.
        var doc = Map();
        WoolGenerator.Apply(doc, new MapIntent
        {
            Wools =
            [
                new WoolIntent { Owner = "red-team", Color = "red", Protection = [new Rectangle(0, 0, 10, 10)], Spawn = WoolSpawnIntent.At(new Pt(5, 10, 5)),
                    Monuments = [new MonumentIntent { Team = "blue-team", Location = new Pt(-50, 8, -50) }] },
                new WoolIntent { Owner = "red-team", Color = "orange", Protection = [new Rectangle(20, 0, 30, 10)], Spawn = WoolSpawnIntent.At(new Pt(25, 10, 5)),
                    Monuments = [new MonumentIntent { Team = "blue-team", Location = new Pt(-70, 8, -50) }] },
            ],
        });

        await Assert.That(Wools(doc).Count).IsEqualTo(2);
        await Assert.That(Regions(doc).ContainsKey("red-wool")).IsTrue();
        await Assert.That(Regions(doc).ContainsKey("orange-wool")).IsTrue();
        await Assert.That(Filters(doc).Keys.Count(k => k == "not-red")).IsEqualTo(1);
        // both rooms grouped into one per-team union, with one enter + one block rule on it
        var union = (Dict)Regions(doc)["reds-woolrooms"]!;
        await Assert.That(((List<object?>)union["children"]!).Cast<string>()).IsEquivalentTo(new[] { "red-wool", "orange-wool" });
        var on = Rules(doc).OfType<Dict>().Where(r => r.GetValueOrDefault("region") as string == "reds-woolrooms").ToList();
        await Assert.That(on.Count(r => r.GetValueOrDefault("enter") as string == "not-red")).IsEqualTo(1);
        await Assert.That(on.Count(r => r.GetValueOrDefault("block") as string == "reds-woolrooms-filter")).IsEqualTo(1);
    }

    [Test]
    public async Task Multi_rect_room_unions_the_rects_and_the_spawner_references_the_union()
    {
        var doc = Map();
        WoolGenerator.Apply(doc, new MapIntent
        {
            Wools =
            [
                new WoolIntent { Owner = "red-team", Color = "red", Protection = [new Rectangle(0, 0, 10, 10), new Rectangle(10, 0, 16, 6)], Spawn = WoolSpawnIntent.At(new Pt(5, 10, 5)),
                    Monuments = [new MonumentIntent { Team = "blue-team", Location = new Pt(-50, 8, -50) }] },
            ],
        });

        // the two rects union into the room region the wool / spawner / room rules all reference
        await Assert.That(Regions(doc).ContainsKey("red-wool-1")).IsTrue();
        await Assert.That(Regions(doc).ContainsKey("red-wool-2")).IsTrue();
        var union = (Dict)Regions(doc)["red-wool"]!;
        await Assert.That(union["type"]).IsEqualTo("union");
        await Assert.That(((List<object?>)union["children"]!).Cast<string>()).IsEquivalentTo(new[] { "red-wool-1", "red-wool-2" });

        var wool = Wools(doc).OfType<Dict>().Single();
        await Assert.That(wool["wool_room_region"]).IsEqualTo("red-wool");
        await Assert.That(Spawners(doc).OfType<Dict>().Single()["player_region"]).IsEqualTo("red-wool");
        await Assert.That(Rules(doc).OfType<Dict>().Where(r => r.GetValueOrDefault("enter") is not null)
            .Select(r => r["region"])).IsEquivalentTo(new object?[] { "red-wool" });

        // union + rect children all read back as wool/room (the mirror property)
        var facets = RegionCategorizer.DeriveFacets(doc);
        foreach (var id in new[] { "red-wool", "red-wool-1", "red-wool-2" })
        {
            await Assert.That(facets[id].Category).IsEqualTo("wool");
            await Assert.That(facets[id].Subtype).IsEqualTo("room");
        }
    }

    [Test]
    public async Task Roomless_wool_emits_objective_without_room_or_spawner()   // partial intent (no room yet)
    {
        var doc = Map();
        WoolGenerator.Apply(doc, new MapIntent
        {
            Wools =
            [
                new WoolIntent { Owner = "red-team", Color = "red", Protection = [], Spawn = WoolSpawnIntent.At(new Pt(5, 10, 5)),
                    Monuments = [new MonumentIntent { Team = "blue-team", Location = new Pt(-50, 8, -50) }] },
            ],
        });

        var wool = Wools(doc).OfType<Dict>().Single();          // the objective + monuments still generate
        await Assert.That(wool["color"]).IsEqualTo("red");
        await Assert.That(((List<object?>)wool["monuments"]!).Count).IsEqualTo(1);
        await Assert.That(wool.GetValueOrDefault("wool_room_region")).IsNull();
        // the source side waits for the room: no room region / spawn point / spawner / wiring
        await Assert.That(Regions(doc).ContainsKey("red-wool")).IsFalse();
        await Assert.That(Regions(doc).ContainsKey("red-wool-spawn")).IsFalse();
        await Assert.That(Spawners(doc).Count).IsEqualTo(0);
        await Assert.That(Rules(doc).Count).IsEqualTo(0);
    }
}
