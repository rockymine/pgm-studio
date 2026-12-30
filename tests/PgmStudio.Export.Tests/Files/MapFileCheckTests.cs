using PgmStudio.World;
using PgmStudio.Vocabulary;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>The checks of a map document the export is about to write, and what a map with its own world is asked of them.</summary>
public sealed class MapFileCheckTests
{
    private static Dict BaseDoc() => new()
    {
        ["regions"] = new Dict(), ["filters"] = new Dict(),
        ["spawns"] = new List<object?>(), ["apply_rules"] = new List<object?>(),
        ["wools"] = new List<object?>(), ["spawners"] = new List<object?>(), ["kits"] = new List<object?>(),
        ["teams"] = new List<object?>(),
    };

    private static MapIntent FullIntent() => new()
    {
        Meta = new MetaIntent { Name = "Test Map" },
        Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red-team", X = 100, Z = 50, Height = new Height.Absolute(12), Protection = [new Rectangle(90, 40, 110, 60)] },
            new SpawnIntent { Team = "blue-team", X = -100, Z = -50, Height = new Height.Absolute(12), Protection = [new Rectangle(-110, -60, -90, -40)] },
        ],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(60) },
        Build = new BuildIntent { MaxHeight = 30, Areas = [new Rectangle(0, 0, 50, 50), new Rectangle(-50, -50, 0, 0)] },
        Wools =
        [
            new WoolIntent { Owner = "red-team", Protection = [new Rectangle(95, 45, 105, 55)], Spawn = WoolSpawnIntent.At(new Pt(100.5, 13, 50.5)),
                Monuments = [new MonumentIntent { Team = "blue-team", Location = new(-100, 13, -50) }] },
            new WoolIntent { Owner = "blue-team", Protection = [new Rectangle(-105, -55, -95, -45)], Spawn = WoolSpawnIntent.At(new Pt(-100.5, 13, -50.5)),
                Monuments = [new MonumentIntent { Team = "red-team", Location = new(100, 13, 50) }] },
        ],
    };

    private static Dict Generated(MapIntent intent)
    {
        var doc = BaseDoc();
        IntentGenerator.Apply(doc, intent);
        return doc;
    }

    [Test]
    public async Task A_map_whose_wools_each_have_a_monument_per_capturer_raises_no_OB34()
    {
        var intent = FullIntent();
        await Assert.That(MapFileCheck.WoolMonuments(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true))).IsEmpty();
    }

    [Test]
    public async Task A_capturer_without_a_monument_is_named_against_the_intent()
    {
        var intent = FullIntent() with
        {
            Teams = [.. FullIntent().Teams!, new TeamDef { Id = "green-team", Name = "Green", Color = "green" }],
        };
        var found = MapFileCheck.WoolMonuments(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true)).ToList();

        await Assert.That(found).IsNotEmpty();
        await Assert.That(found.All(finding => finding is { Rule: ObjectiveRules.WoolCapturers, Severity: Severity.Complaint })).IsTrue();
        await Assert.That(found.Any(finding => finding.Message.Contains("no monument for green"))).IsTrue();
    }

    private static List<Finding> OfKit(MapIntent intent, KitIntent kit)
    {
        var stated = intent with { Kits = [kit] };
        return [.. MapFileCheck.Kits(new ComposedMap(Generated(stated), Standing.Stated(stated), Authored: true))];
    }

    [Test]
    public async Task A_colour_on_armour_that_is_not_leather_is_complained_of()
    {
        var kit = new KitIntent
        {
            Id = SpawnKit.Id,
            Helmet = new KitItemIntent { Material = "iron helmet", TeamColor = true },
            Boots = new KitItemIntent { Material = "leather boots", TeamColor = true },
        };

        await Assert.That(OfKit(FullIntent(), kit).Select(finding => finding.Field!)).IsEquivalentTo(new[] { "kits[0].helmet.teamColor" });
    }

    [Test]
    public async Task A_rage_kit_needs_a_weapon_that_kills_at_once()
    {
        var sword = new KitItemIntent { Material = "iron sword", Enchantments = [new Enchantment("sharpness")] };
        var intent = FullIntent() with { Rage = true };

        await Assert.That(OfKit(intent, new KitIntent { Id = SpawnKit.Id, Items = [new KitItemIntent { Material = "bow" }] }).Single().Rule)
            .IsEqualTo(KitRules.RageWithoutWeapon);
        await Assert.That(OfKit(intent, new KitIntent { Id = SpawnKit.Id, Items = [sword] })).IsEmpty();
    }

    [Test]
    public async Task A_long_match_with_a_kit_that_has_no_pickaxe_is_complained_of()
    {
        var intent = FullIntent() with
        {
            LongMatch = LongMatchEndings.EfficiencyVariables,
            Destroyables = [new DestroyableIntent { Id = "gold", Owner = "red-team", Materials = "gold block" }],
        };

        await Assert.That(OfKit(intent, new KitIntent { Id = SpawnKit.Id }).Single().Rule).IsEqualTo(KitRules.LongMatchWithoutPickaxe);
        await Assert.That(OfKit(intent, new KitIntent { Id = SpawnKit.Id, Items = [new KitItemIntent { Material = "stone pickaxe" }] })).IsEmpty();
    }

    [Test]
    public async Task A_kit_of_stone_pickaxe_iron_and_chain_and_leather_is_written_as_stated_without_a_complaint()
    {
        var kit = new KitIntent
        {
            Id = SpawnKit.Id,
            Items = [new KitItemIntent { Slot = 2, Material = "stone pickaxe", Enchantments = [new Enchantment("efficiency")] }],
            Helmet = new KitItemIntent { Material = "iron helmet" },
            Chestplate = new KitItemIntent { Material = "leather chestplate", TeamColor = true },
            Leggings = new KitItemIntent { Material = "chainmail leggings" },
            Boots = new KitItemIntent { Material = "leather boots", TeamColor = true },
        };
        var written = (List<object?>)Generated(FullIntent() with { Kits = [kit] })["kits"]!;
        var armor = ((List<object?>)((Dict)written.Single()!)["armor"]!).Cast<Dict>().ToList();

        await Assert.That(OfKit(FullIntent(), kit)).IsEmpty();
        await Assert.That(((List<object?>)((Dict)written.Single()!)["items"]!).Cast<Dict>().Single()["enchantments"]).IsEqualTo("efficiency:1");
        await Assert.That(armor.Select(piece => $"{piece["slot_name"]} {piece["material"]} {piece.ContainsKey("team_color")}"))
            .IsEquivalentTo(["helmet iron helmet False", "chestplate leather chestplate True", "leggings chainmail leggings False", "boots leather boots True"]);
    }

    [Test]
    public async Task Each_include_the_map_names_is_complained_of_once()
    {
        var map = new ComposedMap(BaseDoc(), null, Authored: true, Includes: ["global", "lanes", "global"]);
        var found = MapFileCheck.UnresolvedIncludes(map).ToList();

        await Assert.That(found.Select(finding => finding.Subjects!.Single())).IsEquivalentTo(new[] { "global", "lanes" });
        await Assert.That(found.All(finding => finding is { Rule: PgmStudio.Pgm.Editing.EditRules.UnresolvedInclude, Severity: Severity.Complaint })).IsTrue();
    }

    [Test]
    public async Task An_include_the_export_wrote_is_complained_of_only_on_a_map_from_elsewhere()
    {
        var doc = Generated(FullIntent());
        var includes = MapXmlFile.Includes(doc, isIntent: true, null);
        IReadOnlyList<Finding> Asked(bool authored, params string[] more) => [.. MapFileCheck.Of(
                new ComposedMap(doc, Standing.Stated(FullIntent()), Authored: authored, Includes: [.. includes, .. more]))
            .Where(finding => finding.Rule == PgmStudio.Pgm.Editing.EditRules.UnresolvedInclude)];

        await Assert.That(includes).IsNotEmpty();
        await Assert.That(Asked(authored: true)).IsEmpty();
        await Assert.That(Asked(authored: true, "global").Select(finding => finding.Subjects!.Single())).IsEquivalentTo(new[] { "global" });
        await Assert.That(Asked(authored: false).Select(finding => finding.Subjects!.Single())).IsEquivalentTo(includes.Distinct());
    }

    [Test]
    public async Task A_wool_the_document_carries_with_no_monument_is_complained_of()
    {
        var doc = BaseDoc();
        doc["wools"] = new List<object?> { new Dict { ["id"] = "red", ["color"] = "red", ["monuments"] = new List<object?>() } };
        var asked = MapFileCheck.Of(new ComposedMap(doc, null, Authored: true));

        await Assert.That(asked.Single(finding => finding.Rule == ObjectiveRules.WoolCapturers).Refuses).IsFalse();
    }

    [Test]
    public async Task A_map_whose_teams_each_have_a_spawn_raises_no_EX9()
    {
        var intent = FullIntent();
        await Assert.That(MapFileCheck.SpawnPerTeam(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true))).IsEmpty();
    }

    [Test]
    public async Task A_team_without_a_spawn_is_complained_of_by_name()
    {
        var intent = FullIntent() with { Spawns = [FullIntent().Spawns[0]] };
        var asked = MapFileCheck.Of(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true));

        var spawn = asked.Single(finding => finding.Rule == ExportRules.TeamWithoutSpawn);
        await Assert.That(spawn.Message).IsEqualTo("team 'blue-team' has no spawn");
        await Assert.That(spawn.Refuses).IsFalse();
    }

    [Test]
    [Arguments(30, true, false)]
    [Arguments(null, true, true)]
    [Arguments(null, false, false)]
    public async Task A_map_played_for_a_goal_without_a_build_ceiling_is_complained_of(int? height, bool wools, bool named)
    {
        var intent = FullIntent() with { Build = FullIntent().Build! with { MaxHeight = height }, Wools = wools ? FullIntent().Wools : [] };
        var findings = new Findings(MapFileCheck.StatesBuildCeiling(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true)));

        await Assert.That(findings.Select(finding => finding.Key)).IsEquivalentTo(named ? new[] { EditZoneRules.NoBuildCeiling } : []);
        await Assert.That(findings.Refuses).IsFalse();
    }

    [Test]
    public async Task A_map_with_no_spawn_at_all_is_left_to_EX2()
    {
        var intent = FullIntent() with { Spawns = [] };
        var doc = Generated(intent);

        await Assert.That(MapFileCheck.SpawnPerTeam(new ComposedMap(doc, Standing.Stated(intent), Authored: true))).IsEmpty();
        await Assert.That(MapFileCheck.IsAMap(new ComposedMap(doc, Standing.Stated(intent), Authored: true)).Select(finding => finding.Rule))
            .Contains(ExportRules.NoSpawn);
    }

    [Test]
    public async Task A_map_that_ships_its_own_world_is_asked_its_gamemode_and_whether_PGM_loads_it()
    {
        var doc = Generated(FullIntent());
        doc["gamemode"] = new List<object?> { "not-a-mode" };
        var asked = MapFileCheck.Of(new ComposedMap(doc, Standing.Stated(FullIntent()), Authored: false));
        await Assert.That(asked.Select(finding => finding.Name)).IsEquivalentTo(new[] { "unknown gamemode" });

        var bare = MapFileCheck.Of(new ComposedMap(BaseDoc(), null, Authored: false));
        await Assert.That(bare.Refuses).IsTrue();
        await Assert.That(bare.Select(finding => finding.Rule)).DoesNotContain(ExportRules.NoSpawn);
    }
}
