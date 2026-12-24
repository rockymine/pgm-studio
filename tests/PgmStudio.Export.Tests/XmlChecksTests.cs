using PgmStudio.Vocabulary;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>
/// The checks of the composed document (<see cref="XmlChecks"/>): a generated map round-trips through the
/// export codec with no field lost, the categorizer recovers the intent's classification, and the station asks
/// a map that ships its own world only what PGM refuses at load.
/// </summary>
public sealed class XmlChecksTests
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
            new SpawnIntent { Team = "red-team", Point = new(100, 12, 50), Protection = [new Rectangle(90, 40, 110, 60)] },
            new SpawnIntent { Team = "blue-team", Point = new(-100, 12, -50), Protection = [new Rectangle(-110, -60, -90, -40)] },
        ],
        Observer = new ObserverIntent { Point = new(0, 60, 0) },
        Build = new BuildIntent { MaxHeight = 30, Areas = [new Rectangle(0, 0, 50, 50), new Rectangle(-50, -50, 0, 0)] },
        Wools =
        [
            new WoolIntent { Owner = "red-team", Protection = [new Rectangle(95, 45, 105, 55)], Spawn = new(100.5, 13, 50.5),
                Monuments = [new MonumentIntent { Team = "blue-team", Location = new(-100, 13, -50) }] },
            new WoolIntent { Owner = "blue-team", Protection = [new Rectangle(-105, -55, -95, -45)], Spawn = new(-100.5, 13, -50.5),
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
    public async Task RoundTrip_raises_nothing_for_a_generated_map()
    {
        var check = XmlChecks.ReadsBack(new ComposedMap(Generated(FullIntent()), null, Authored: true)).ToList();
        await Assert.That(check.Count).IsEqualTo(0);
    }

    [Test]
    public async Task RoundTrip_refuses_with_EX7_when_the_codec_rejects_the_document()
    {
        // A rectangle region missing its required bounds_2d — the export codec throws, so the check fails.
        var doc = BaseDoc();
        ((Dict)doc["regions"]!)["bad"] = new Dict { ["id"] = "bad", ["type"] = "rectangle" };
        var check = new Findings(XmlChecks.ReadsBack(new ComposedMap(doc, null, Authored: true)));
        await Assert.That(check.Single().Rule).IsEqualTo(ExportRules.RoundTrip);
        await Assert.That(check.Refuses).IsTrue();
    }

    [Test]
    public async Task Mirror_recovers_every_declared_classification()
    {
        var intent = FullIntent();
        var check = XmlChecks.RegionsReadBack(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true)).ToList();
        // the four classifications the categorizer must read back, and does
        await Assert.That(check.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Mirror_does_not_demand_classifications_the_intent_omits()
    {
        // No protection, no rooms, no build, no monuments → nothing to recover, so the check still passes.
        var intent = new MapIntent
        {
            Meta = new MetaIntent { Name = "Bare" },
            Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
            Spawns = [new SpawnIntent { Team = "red-team", Point = new(10, 12, 10) }, new SpawnIntent { Team = "blue-team", Point = new(-10, 12, -10) }],
        };
        var check = XmlChecks.RegionsReadBack(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true)).ToList();
        await Assert.That(check.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Mirror_raises_EX8_when_a_declared_classification_is_missing()
    {
        // The intent declares spawn protection, but the document has no regions → the categorizer can't
        // recover spawn/protection, so the inverse property is violated.
        var intent = FullIntent();
        var check = XmlChecks.RegionsReadBack(new ComposedMap(BaseDoc(), Standing.Stated(intent), Authored: true)).ToList();
        await Assert.That(check.Single().Rule).IsEqualTo(ExportRules.RegionsReadBack);
        await Assert.That(check.Single().Message).Contains("spawn protection");
    }

    [Test]
    public async Task A_map_whose_wools_each_have_a_monument_per_capturer_raises_no_OB34()
    {
        var intent = FullIntent();
        await Assert.That(XmlChecks.WoolMonuments(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true))).IsEmpty();
    }

    [Test]
    public async Task A_capturer_without_a_monument_is_named_against_the_intent()
    {
        var intent = FullIntent() with
        {
            Teams = [.. FullIntent().Teams!, new TeamDef { Id = "green-team", Name = "Green", Color = "green" }],
        };
        var found = XmlChecks.WoolMonuments(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true)).ToList();

        await Assert.That(found).IsNotEmpty();
        await Assert.That(found.All(finding => finding is { Rule: ObjectiveRules.WoolCapturers, Severity: Severity.Complaint })).IsTrue();
        await Assert.That(found.Any(finding => finding.Message.Contains("no monument for green"))).IsTrue();
    }

    [Test]
    public async Task Each_include_the_map_names_is_complained_of_once()
    {
        var map = new ComposedMap(BaseDoc(), null, Authored: true, Includes: ["global", "lanes", "global"]);
        var found = XmlChecks.UnresolvedIncludes(map).ToList();

        await Assert.That(found.Select(finding => finding.Subjects!.Single())).IsEquivalentTo(new[] { "global", "lanes" });
        await Assert.That(found.All(finding => finding is { Rule: PgmStudio.Pgm.Editing.EditRules.UnresolvedInclude, Severity: Severity.Complaint })).IsTrue();
    }

    [Test]
    public async Task An_include_the_export_wrote_is_complained_of_only_on_a_map_from_elsewhere()
    {
        var doc = Generated(FullIntent());
        var includes = MapXmlFile.Includes(doc, isIntent: true, null);
        IReadOnlyList<Finding> Asked(bool authored, params string[] more) => [.. PgmStudio.Export.Checks.Each(CheckStation.Xml,
                new ComposedMap(doc, Standing.Stated(FullIntent()), Authored: authored, Includes: [.. includes, .. more]))
            .Single(entry => entry.Gate == "unresolved include").Findings];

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
        var asked = PgmStudio.Export.Checks.Each(CheckStation.Xml, new ComposedMap(doc, null, Authored: true));

        var monuments = asked.Single(entry => entry.Gate == "wool monuments").Findings;
        await Assert.That(monuments.Single().Rule).IsEqualTo(ObjectiveRules.WoolCapturers);
        await Assert.That(monuments.Refuses).IsFalse();
    }

    [Test]
    public async Task A_map_whose_teams_each_have_a_spawn_raises_no_EX9()
    {
        var intent = FullIntent();
        await Assert.That(XmlChecks.SpawnPerTeam(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true))).IsEmpty();
    }

    [Test]
    public async Task A_team_without_a_spawn_is_complained_of_by_name()
    {
        var intent = FullIntent() with { Spawns = [FullIntent().Spawns[0]] };
        var asked = PgmStudio.Export.Checks.Each(CheckStation.Xml,
            new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true));

        var spawns = asked.Single(entry => entry.Gate == "a spawn per team").Findings;
        await Assert.That(spawns.Single().Rule).IsEqualTo(ExportRules.TeamWithoutSpawn);
        await Assert.That(spawns.Single().Message).IsEqualTo("team 'blue-team' has no spawn");
        await Assert.That(spawns.Refuses).IsFalse();
    }

    [Test]
    [Arguments(30, true, false)]
    [Arguments(null, true, true)]
    [Arguments(null, false, false)]
    public async Task A_map_played_for_a_goal_without_a_build_ceiling_is_complained_of(int? height, bool wools, bool named)
    {
        var intent = FullIntent() with { Build = FullIntent().Build! with { MaxHeight = height }, Wools = wools ? FullIntent().Wools : [] };
        var findings = new Findings(XmlChecks.StatesBuildCeiling(new ComposedMap(Generated(intent), Standing.Stated(intent), Authored: true)));

        await Assert.That(findings.Select(finding => finding.Key)).IsEquivalentTo(named ? new[] { EditZoneRules.NoBuildCeiling } : []);
        await Assert.That(findings.Refuses).IsFalse();
    }

    [Test]
    public async Task A_map_with_no_spawn_at_all_is_left_to_EX2()
    {
        var intent = FullIntent() with { Spawns = [] };
        var doc = Generated(intent);

        await Assert.That(XmlChecks.SpawnPerTeam(new ComposedMap(doc, Standing.Stated(intent), Authored: true))).IsEmpty();
        await Assert.That(XmlChecks.IsAMap(new ComposedMap(doc, Standing.Stated(intent), Authored: true)).Select(finding => finding.Rule))
            .Contains(ExportRules.NoSpawn);
    }

    [Test]
    public async Task The_station_asks_its_gates_in_order()
    {
        await Assert.That(PgmStudio.Export.Checks.At(CheckStation.Xml)).IsEquivalentTo(new[]
        {
            "XmlChecks.Gamemodes", "XmlChecks.Flags", "XmlChecks.IsAMap", "XmlChecks.WoolMonuments", "XmlChecks.ReadsBack",
            "XmlChecks.RegionsReadBack", "XmlChecks.SpawnPerTeam", "XmlChecks.UnresolvedIncludes", "XmlChecks.Loads",
            "XmlChecks.StatesBuildCeiling",
        }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_map_that_ships_its_own_world_is_asked_its_gamemode_and_whether_PGM_loads_it()
    {
        var doc = Generated(FullIntent());
        doc["gamemode"] = new List<object?> { "not-a-mode" };
        var asked = PgmStudio.Export.Checks.Each(CheckStation.Xml, new ComposedMap(doc, Standing.Stated(FullIntent()), Authored: false));

        await Assert.That(asked.Where(entry => entry.Findings.Count > 0).Select(entry => entry.Gate)).IsEquivalentTo(new[] { "unknown gamemode" });
        await Assert.That(PgmStudio.Export.Checks.Refused(asked)?.Error).IsEqualTo("unknown gamemode");

        var bare = PgmStudio.Export.Checks.Each(CheckStation.Xml, new ComposedMap(BaseDoc(), null, Authored: false));
        await Assert.That(PgmStudio.Export.Checks.Refused(bare)?.Error).IsEqualTo("PGM does not load the map");
    }
}
