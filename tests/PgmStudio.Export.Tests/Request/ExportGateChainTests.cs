using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Every gate a sketch map is held to is inside <see cref="MapExport.BuildAndWrite"/>, so which door
/// a caller came through cannot change what its map is judged by.
///
/// <para>The HTTP export reaches the chain through <c>Compose</c> and the headless driver reaches
/// <c>BuildAndWrite</c> directly, so a gate asked in front of the branch is asked of one of them and not the
/// other. That is what these assert, from the driver's side: the two that sit in front — an unloadable
/// <c>&lt;gamemode&gt;</c> and a map that cannot be walked — refuse here.</para>
///
/// <para>The traversability judgement reads the ground
/// this build produced rather than whatever the last <c>sketch/finish</c> rasterized into the store, so a
/// board cut apart after its finish is judged as it will ship rather than as it was last filed.</para>
/// </summary>
public sealed class ExportGateChainTests
{
    /// <summary>Two plates with forty blocks of void between them, and nothing bridging.</summary>
    private const string TwoIslands =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-20,"max_x":-20,"max_z":20,"height":1},
          {"id":"b","type":"rectangle","operation":"add","min_x":20,"min_z":-20,"max_x":60,"max_z":20,"height":1}],
         "groups":[]} }]}
        """;

    /// <summary>One plate covering both halves, so everything on it reaches everything else.</summary>
    private const string OneIsland =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-20,"max_x":60,"max_z":20,"height":1}],
         "groups":[]} }]}
        """;

    /// <summary>A spawn on the left plate and a wool on the right one — on <see cref="TwoIslands"/> the two
    /// are in different components, and on <see cref="OneIsland"/> they are not.</summary>
    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = -40, Z = 0, Height = new Height.Absolute(2), Turn = 0 }],
        Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(40, 2, 0)) }],
    };

    /// <summary><see cref="Intent"/> with the capturing team's spawn, and the wool monument beside it, over the void.</summary>
    private static MapIntent MonumentOffTheBoard() => Intent() with
    {
        Spawns = [new SpawnIntent { Team = "red", X = -40, Z = 60, Height = new Height.Absolute(2), Turn = 0 }],
    };

    /// <summary><see cref="Intent"/> with a monument and a third team, which the check of the stored documents refuses.</summary>
    private static MapIntent MonumentForThree() => Intent() with
    {
        Teams = [.. Intent().Teams!, new TeamDef { Id = "green", Color = "green" }],
        Destroyables = [new DestroyableIntent { Id = "red", Owner = "red", Recipe = "cube-3", Anchor = new Pt(0, 2, 0), Height = new Height.Area(2), Stamp = new PieceId(PieceKinds.Destroyable, "red", 0) }],
    };

    /// <summary>Leaves the document one no check of the map file can read.</summary>
    private static void BreakTheWools(Dict doc) => doc["wools"] = new List<object?> { "no wool" };

    private static Dict Doc(params string[] gamemodes) => new()
    {
        ["name"] = "m", ["version"] = "1.0.0",
        ["gamemode"] = gamemodes.Cast<object?>().ToList(),
    };

    [Test]
    public async Task A_gamemode_PGM_cannot_load_refuses_on_the_driver_road_too()
    {
        var result = MapExport.BuildAndWrite(Doc("not-a-real-mode"), OneIsland, Intent());

        await Assert.That(result.Refusal).IsNotNull();
        await Assert.That(result.Refusal!.Status).IsEqualTo(409);
        await Assert.That(result.Refusal!.Error).IsEqualTo("refused by unknown gamemode");
        await Assert.That(result.Refusal!.Findings.Single().Rule).IsEqualTo(ObjectiveRules.UnknownGamemode);
    }

    /// <summary>A board whose objective cannot be walked to from its spawn. It is a real refusal rather than
    /// a shape check: the same intent on one plate composes.</summary>
    [Test]
    public async Task A_board_cut_in_two_refuses_on_the_driver_road_too()
    {
        var result = MapExport.BuildAndWrite(Doc(), TwoIslands, Intent());

        await Assert.That(result.Refusal).IsNotNull();
        await Assert.That(result.Refusal!.Error).IsEqualTo("refused by everything reached");
        await Assert.That(result.Refusal!.Findings.Single().Rule).IsEqualTo("EX1");
    }

    /// <summary>A board refused by several rules hears all of them at once, each named in the error and each with its
    /// own findings.</summary>
    [Test]
    public async Task A_board_several_rules_refuse_names_every_one()
    {
        var result = MapExport.BuildAndWrite(Doc("not-a-real-mode"), TwoIslands, Intent());

        var rules = result.Refusal!.Findings.Select(finding => finding.Rule).ToList();
        await Assert.That(result.Refusal!.Error).IsEqualTo("refused by unknown gamemode; everything reached");
        await Assert.That(rules).Contains(ObjectiveRules.UnknownGamemode);
        await Assert.That(rules).Contains(ExportRules.NotTraversable);
        await Assert.That(result.Refusal!.Findings.All(finding => finding.Refuses)).IsTrue();
    }

    /// <summary>A check that breaks after an earlier gate refused leaves the refusal incomplete, and the refusal says
    /// whose checks did not answer.</summary>
    [Test]
    public async Task A_refusal_a_later_check_broke_past_names_the_checks_not_asked()
    {
        var result = MapExport.BuildAndWrite(Doc(), OneIsland, MonumentForThree(), decorate: BreakTheWools);

        await Assert.That(result.Refusal!.Findings.Select(finding => finding.Rule)).Contains(ObjectiveRules.TwoTeamOnly);
        var missing = result.Refusal!.Findings.Single(finding => finding.Rule == ExportRules.NotAsked);
        await Assert.That(missing.Severity).IsNull();
        await Assert.That(missing.Message).Contains("the map file, the built map");
    }

    /// <summary>Asked to override its refusals, the board cut in two is exported: its world and its map file are
    /// written, the refusal rides on them as a complaint under its own rule, and <c>EX10</c> names it.</summary>
    [Test]
    public async Task A_board_cut_in_two_exports_when_its_refusals_are_overridden()
    {
        var result = MapExport.BuildAndWrite(Doc(), TwoIslands, Intent(), overrideRefusals: true);

        await Assert.That(result.Refusal).IsNull()
            .Because($"it answered {result.Refusal?.Message}");
        await Assert.That(result.Xml).IsNotNull();
        await Assert.That(result.World).IsNotNull();
        var remarks = result.Remarks!;
        await Assert.That(remarks.Any(finding => finding.Refuses)).IsFalse();
        await Assert.That(remarks[0].Rule).IsEqualTo(ExportRules.RefusalsOverridden);
        await Assert.That(remarks[0].Message).Contains(ExportRules.NotTraversable);
        await Assert.That(remarks.Any(finding => finding.Rule == ExportRules.NotTraversable)).IsTrue();
    }

    /// <summary>A wool monument over the void ends the build once the game pieces are laid, and refuses. Asked to override, the export still answers: a world with the refusal as a complaint, or a refusal,
    /// and never an exception.</summary>
    [Test]
    public async Task A_board_with_a_wool_monument_over_the_void_answers_when_its_refusals_are_overridden()
    {
        var overVoid = MonumentOffTheBoard();
        var refused = MapExport.BuildAndWrite(Doc(), OneIsland, overVoid);
        await Assert.That(refused.Refusal?.Findings.Select(finding => finding.Rule)).Contains(ObjectiveRules.WoolMonumentOverVoid)
            .Because("the monument has to be refused for this to ask anything");
        await Assert.That(refused.Refusal!.Findings.Select(finding => finding.Stage)).Contains(BuildStages.GamePieces);
        await Assert.That(refused.Refusal!.Findings.First(finding => finding.Rule == ObjectiveRules.WoolMonumentOverVoid).SubjectIds.Single()).StartsWith($"{PieceKinds.WoolMonument}:");

        var result = MapExport.BuildAndWrite(Doc(), OneIsland, overVoid, overrideRefusals: true);

        await Assert.That(result.Refusal).IsNull().Because($"it answered {result.Refusal?.Message}");
        await Assert.That(result.World).IsNotNull();
        await Assert.That(result.Xml).IsNotNull();
        await Assert.That(result.Remarks!.Any(finding => finding.Refuses)).IsFalse();
        await Assert.That(result.Remarks!.Any(finding => finding.Rule == ObjectiveRules.WoolMonumentOverVoid)).IsTrue();
    }

    /// <summary>Code past an overridden check may break. Where it cannot go on, the export
    /// answers the refusal it overrode, the one a plain export would have answered, rather than an exception.</summary>
    [Test]
    public async Task An_export_that_cannot_go_past_an_overridden_refusal_answers_that_refusal()
    {
        var result = MapExport.BuildAndWrite(Doc(), OneIsland, MonumentForThree(), decorate: BreakTheWools, overrideRefusals: true);

        await Assert.That(result.Refusal).IsNotNull();
        await Assert.That(result.Refusal!.Error).Contains(RuleNames.NameOf(ObjectiveRules.TwoTeamOnly));
        await Assert.That(result.Refusal!.Findings.Select(finding => finding.Rule)).Contains(ObjectiveRules.TwoTeamOnly);
    }

    [Test]
    public async Task An_export_lists_what_the_build_said_and_every_criterion_the_map_fails()
    {
        var declined = new Finding(DressingRules.RoadStandoff, "tree 't1' stands on the road", Severity.Decline, Subjects: ["t1"]);
        var tower = OneIsland.Replace("\"height\":1}", "\"height\":1},{\"id\":\"tower\",\"type\":\"rectangle\",\"operation\":\"add\",\"min_x\":0,\"min_z\":8,\"max_x\":10,\"max_z\":18,\"height\":12}", StringComparison.Ordinal);
        var built = BuiltWorlds.Of(tower, Intent()) with { Declined = [declined] };

        var answer = MapExport.Ask(Doc(), built, Intent(), tower);

        var failed = CriteriaCatalogue.Judge(answer.Walk!.Space!).Where(judgement => !judgement.Met).Select(judgement => judgement.Raised()).ToList();
        await Assert.That(answer.Walk!.Space!.Board).IsNotNull();
        await Assert.That(failed.Any(finding => finding.Name == PieceCriteria.PieceTopReached.Name && finding.Severity is null)).IsTrue();
        await Assert.That(answer.Raised).Contains(declined);
        await Assert.That(failed.Select(finding => finding.Message).Except(answer.Raised.Select(finding => finding.Message))).IsEmpty();
        await Assert.That(answer.Refusal).IsNull();
    }

    [Test]
    public async Task An_export_after_a_preflight_takes_the_answers_the_preflight_got()
    {
        var built = BuiltWorlds.Of(OneIsland, Intent()) with { };
        var preflight = MapExport.Ask(Doc(), built, Intent(), OneIsland);

        var export = MapExport.Ask(Doc(), built, Intent(), OneIsland, decorate: doc => doc["authors"] = new List<object?> { new Dictionary<string, object?> { ["name"] = "someone" } });

        await Assert.That(preflight.Raised.Count).IsGreaterThan(0);
        await Assert.That(export.Raised).IsEquivalentTo(preflight.Raised);
        await Assert.That(export.Walk!.Doc!.ContainsKey("authors")).IsTrue();
        await Assert.That(ReferenceEquals(export.Walk.Ground.Passable, preflight.Walk!.Ground.Passable)).IsTrue();
        await Assert.That(ReferenceEquals(export.Walk.Ground, preflight.Walk.Ground)).IsFalse();
    }

    [Test]
    public async Task A_changed_document_is_judged_again()
    {
        var built = BuiltWorlds.Of(OneIsland, Intent()) with { };
        var stored = MapExport.Ask(Doc(), built, Intent(), OneIsland);

        var rules = MapExport.Ask(Doc(), built, Intent(), OneIsland, decorate: doc => doc["max_build_height"] = 7);
        var layout = MapExport.Ask(Doc(), built, Intent(), OneIsland + " ");
        var places = MapExport.Ask(Doc(), built, Intent(), OneIsland, placesJson: "{}");
        var intent = MapExport.Ask(Doc(), built, Intent() with { MaxPlayers = 3 }, OneIsland);

        foreach (var changed in new[] { rules, layout, places, intent })
            await Assert.That(ReferenceEquals(changed.Walk!.Ground, stored.Walk!.Ground)).IsFalse();
    }

    [Test]
    public async Task What_the_drawn_board_and_the_built_map_both_fail_is_listed_once_as_built()
    {
        static Finding Fails(string name, string subject, string message, Severity severity = Severity.Complaint) =>
            new(null, message, severity, Subjects: [subject]) { Name = name };
        var answer = new ExportAnswer([],
            List: new([Fails("ground off ways", "map", "drawn"), Fails("land in one piece", "map", "refused", Severity.Refusal), Fails("lane length", "lane 1", "drawn"), Fails("lane length", "lane 2", "drawn alone")]),
            File: Findings.None,
            Map: new([Fails("ground off ways", "map", "built"), Fails("lane length", "lane 1", "built"), Fails("land in one piece", "map", "built")]));

        await Assert.That(answer.Raised.Select(finding => (finding.Name, finding.Message))).IsEquivalentTo([
            ("land in one piece", "refused"), ("lane length", "drawn alone"),
            ("ground off ways", "built"), ("lane length", "built"), ("land in one piece", "built")]);
        await Assert.That(answer.Refusal).IsNotNull();
    }

    [Test]
    public async Task What_the_drawn_board_fails_and_the_built_map_meets_is_listed_only_where_it_refuses()
    {
        static Finding Fails(string name, Severity severity) => new(null, "drawn", severity, Subjects: ["goal"]) { Name = name };
        var answer = new ExportAnswer([], List: new([Fails("opposing goals apart", Severity.Complaint), Fails("lane length", Severity.Complaint), Fails("land in one piece", Severity.Refusal)]),
            File: Findings.None, Map: Findings.None) { Met = new HashSet<(string, string)> { ("opposing goals apart", "goal"), ("land in one piece", "goal"), ("lane length", "other") } };

        await Assert.That(answer.Raised.Select(finding => finding.Name)).IsEquivalentTo(["lane length", "land in one piece"]);
    }

    /// <summary>Takes out of the document what bounds building.</summary>
    private static void LoseTheBuildAreas(Dict doc)
    {
        var rules = (List<object?>)doc["apply_rules"]!;
        rules.RemoveAll(rule => rule is Dict stated && stated.Values.Any(value => value is string word && word.Contains("build")));
        var regions = (Dict)doc["regions"]!;
        foreach (var id in regions.Keys.Where(id => id.Contains("build")).ToList()) regions.Remove(id);
    }

    [Test]
    public async Task A_file_written_without_the_build_area_the_settings_state_stops_the_export_as_a_studio_fault()
    {
        var intent = Intent() with { Build = new BuildIntent { MaxHeight = 40, Areas = [new Rectangle(-10, -10, 10, 10)] } };
        var whole = MapExport.BuildAndWrite(Doc(), OneIsland, intent);
        var lost = MapExport.BuildAndWrite(Doc(), OneIsland, intent, decorate: LoseTheBuildAreas);

        await Assert.That(whole.Refusal).IsNull();
        await Assert.That(lost.Refusal!.Status).IsEqualTo(500).Because(lost.Refusal.Message);
        await Assert.That(lost.Refusal.Findings.Single().Message).Contains("build areas");
    }

    /// <summary>And a fault with no refusal behind it is the studio's own, so it propagates.</summary>
    [Test]
    public async Task A_fault_no_refusal_explains_propagates_from_an_overriding_export()
    {
        await Assert.That(() => MapExport.BuildAndWrite(Doc(), OneIsland, Intent(),
                decorate: _ => throw new InvalidOperationException("a studio fault"), overrideRefusals: true))
            .Throws<InvalidOperationException>();
    }

    /// <summary>A map nothing refuses says nothing of overriding, so <c>EX10</c> means a rule refused.</summary>
    [Test]
    public async Task A_map_nothing_refuses_carries_no_override()
    {
        var result = MapExport.BuildAndWrite(Doc(), OneIsland, Intent(), overrideRefusals: true);

        await Assert.That(result.Refusal).IsNull();
        await Assert.That(result.Remarks!.Any(finding => finding.Rule == ExportRules.RefusalsOverridden)).IsFalse();
    }

    /// <summary>And the same map on ground that joins is composed. Asserted because a traversability gate
    /// that refused every board would satisfy the test above while making the export useless.</summary>
    [Test]
    public async Task The_same_map_on_ground_that_joins_composes()
    {
        var result = MapExport.BuildAndWrite(Doc(), OneIsland, Intent());

        await Assert.That(result.Refusal).IsNull()
            .Because($"it answered {result.Refusal?.Message}");
        await Assert.That(result.Xml).IsNotNull();
    }

    /// <summary>Two plates two blocks apart, nothing drawn or buildable between them: a sprint jump clears the
    /// gap, so the walk of a team joins them.</summary>
    private const string TwoPlatesAJumpApart =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":-1,"max_z":20,"height":1},
          {"id":"b","type":"rectangle","operation":"add","min_x":1,"min_z":-20,"max_x":40,"max_z":20,"height":1}],
         "groups":[]} }]}
        """;

    /// <summary>A team on each plate, each defending a wool on its own plate, every piece in its room.</summary>
    private static MapIntent Sides() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Id = "spawn-red", Team = "red", X = -30.5, Z = 0.5, Height = new Height.Absolute(2), Turn = 270, Protection = [new Rectangle(-36, -5, -25, 6)] },
            new SpawnIntent { Id = "spawn-blue", Team = "blue", X = 30.5, Z = 0.5, Height = new Height.Absolute(2), Turn = 90, Protection = [new Rectangle(25, -5, 36, 6)] },
        ],
        Wools =
        [
            new WoolIntent { Id = "wool-red", Owner = "red", Color = "red", Spawn = WoolSpawnIntent.At(new Pt(-15.5, 2, 0.5)), Protection = [new Rectangle(-20, -4, -11, 5)] },
            new WoolIntent { Id = "wool-blue", Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(15.5, 2, 0.5)), Protection = [new Rectangle(11, -4, 20, 5)] },
        ],
    };

    [Test]
    public async Task Sides_a_jump_apart_compose()
    {
        await Assert.That(MapExport.BuildAndWrite(Doc(), TwoPlatesAJumpApart, Sides()).Refusal).IsNull();
    }

    /// <summary>A King of the Flag board: a spawn on the left plate and a flag post on the right one.</summary>
    private static MapIntent FlagIntent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = -40, Z = 0, Height = new Height.Absolute(2), Turn = 0 }],
        Flags = [new FlagIntent { Name = "Flag", Posts = [new FlagPostIntent { Name = "East", X = 40.5, Z = 0.5 }] }],
    };

    /// <summary>A flag post is a goal the walk has to reach, so a post standing where nobody can walk refuses
    /// the export as an unreachable wool does, and the same board on one plate composes.</summary>
    [Test]
    public async Task A_flag_post_nobody_can_walk_to_refuses_and_one_on_joined_ground_composes()
    {
        var cut = MapExport.BuildAndWrite(Doc(), TwoIslands, FlagIntent());

        await Assert.That(cut.Refusal?.Error).IsEqualTo("refused by everything reached");
        await Assert.That(cut.Refusal!.Findings.Single().Subjects!).Contains("flagPost:0-0#0");

        var joined = MapExport.BuildAndWrite(Doc(), OneIsland, FlagIntent());
        await Assert.That(joined.Refusal).IsNull().Because($"it answered {joined.Refusal?.Message}");
    }
}
