using PgmStudio.Build.Place;
using System.Text.Json.Nodes;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>A map's own placement lines, asked by the build and the placement question alike.</summary>
public sealed class MapPlacementLineTests
{
    private const string Map = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
          {"id":"plate","type":"rectangle","operation":"add","min_x":-24,"max_x":24,"min_z":-24,"max_z":24,"height":10}],"groups":[]}}],
         "paint":[{"id":"g","outline":{"type":"rectangle","min_x":-24,"max_x":24,"min_z":-24,"max_z":24},"material":{"kind":"solid","id":2}},{"id":"way","label":"path","outline":{"type":"polyline","vertices":[[-24,12],[24,12]],"radius":1},"material":{"kind":"solid","id":13}}],
         "dressing":{"recipes":{"oak":{"kind":"tree","species":"oak","height":8},"elm":{"kind":"tree","species":"oak","height":9},"pebble":{"kind":"boulder","size":2}},
           "pieces":[{"kind":"fluid","id":"mere","shape":"pool","outline":{"type":"rectangle","min_x":-20,"min_z":-20,"max_x":-6,"max_z":-6},"shallows":1,"depth":3,"level":10}],
           "placement":[]}}
        """;

    private const string Wet = """{"id":"piece off fluid","for":["oak"]}""";
    private const string OffPath = """{"id":"wide of the path","for":["elm"],"masks":[{"kind":"blocks","of":"path","side":"across","within":3,"not":true}]}""";
    private const string Low = """{"id":"low ground only","for":["oak"],"masks":[{"kind":"height","to":5}]}""";

    [Test]
    public async Task A_tree_a_line_lets_into_water_stands_on_the_bed()
    {
        var wet = Built(With(Tree("oak", -13, -13), Wet));
        var dry = Built(With(Tree("oak", -13, -13)));

        await Assert.That(Refusal(dry)).IsNotNull();
        await Assert.That(Refusal(wet)).IsNull();
        var trunk = wet.Provenance.BlocksOf(wet.Provenance.Pieces.First(piece => piece.Id.Kind == PieceKinds.Tree).Id);
        await Assert.That(trunk.Values.Min(courses => courses.Lowest)).IsLessThan(10);
    }

    [Test]
    public async Task What_a_line_allows_is_not_complained_of_on_the_built_map()
    {
        var map = With(Tree("oak", 6, 10), """{"id":"piece back from road","for":["oak"]}""");
        var built = Built(map);
        var space = MapWalk.Built(built, null, new MapDocuments(new MapIntent(), ProjectedLayout.Of(map, new MapIntent()))).Space!;

        await Assert.That(Refusal(built)).IsNull();
        await Assert.That(CriteriaCatalogue.Judge(space).Where(one => !one.Met && one.LiftedBy is null).Select(one => one.Criterion.Name)).DoesNotContain("piece back from road");
    }

    /// <summary>A line under a new id reads as a studio rule reads and is judged on the built map.</summary>
    [Test]
    [Arguments(1.0, "complaint", true)]
    [Arguments(0.0, "complaint", false)]
    public async Task A_maps_own_rule_is_judged_on_the_built_map(double least, string verdict, bool fails)
    {
        var line = $$"""{"id":"my trees stand high","for":["oak"],"measure":"cover","way":"neighbours","parts":["foot"],"to":["rooting soil"],"least":{{least.ToString(System.Globalization.CultureInfo.InvariantCulture)}},"verdict":"{{verdict}}"}""";
        var map = With(Tree("oak", 6, -10), line).Replace("{\"kind\":\"solid\",\"id\":2}", "{\"kind\":\"solid\",\"id\":1}");
        var built = Built(map);
        var space = MapWalk.Built(built, null, new MapDocuments(new MapIntent(), ProjectedLayout.Of(map, new MapIntent()))).Space!;

        var failed = CriteriaCatalogue.Judge(space).Where(one => !one.Met && one.Criterion.Name == "my trees stand high").ToList();

        await Assert.That(failed.Count > 0).IsEqualTo(fails);
        await Assert.That(SketchLayoutCheck.Check(map).Where(finding => finding.Refuses)).IsEmpty();
    }

    /// <summary>Two own lines of one id each count for their own pieces.</summary>
    [Test]
    public async Task Two_own_lines_of_one_id_are_both_asked()
    {
        static string Line(string tree, int least) =>
            $$"""{"id":"my trees stand high","for":["{{tree}}"],"measure":"cover","way":"neighbours","parts":["foot"],"to":["rooting soil"],"least":{{least}}}""";
        var map = With(Tree("oak", 6, -10), Tree("elm", 16, -10).Replace("asked", "other"), Line("oak", 1), Line("elm", 0))
            .Replace("{\"kind\":\"solid\",\"id\":2}", "{\"kind\":\"solid\",\"id\":1}");
        var space = MapWalk.Built(Built(map), null, new MapDocuments(new MapIntent(), ProjectedLayout.Of(map, new MapIntent()))).Space!;

        var failed = CriteriaCatalogue.Judge(space).Where(one => !one.Met && one.Criterion.Name == "my trees stand high").ToList();

        await Assert.That(failed).IsNotEmpty();
    }

    [Test]
    public async Task A_house_without_lines_of_the_map_is_asked_the_house_rows()
    {
        var counting = PlacementRules.For(PieceKinds.House, null, "h", "cottage", null);

        await Assert.That(counting.Walls.Select(row => row.Name)).IsEquivalentTo(PlacedCriteria.OfHouseWalls.Select(row => row.Name));
        await Assert.That(counting.Eaves.Select(row => row.Name)).IsEquivalentTo(PlacedCriteria.OfHouseEaves.Select(row => row.Name));
    }

    [Test]
    public async Task One_tree_style_stands_nearer_a_path_than_another_and_the_line_names_its_complaint()
    {
        var oak = Built(With(Tree("oak", 6, 8), OffPath));
        var elm = Built(With(Tree("elm", 6, 8), OffPath));

        await Assert.That(Refusal(oak)).IsNull();
        await Assert.That(Refusal(elm)).IsEqualTo("wide of the path");
    }

    [Test]
    public async Task A_line_naming_a_painted_ground_keeps_a_tree_off_it()
    {
        var open = """{"id":"painted ground stays open","for":["oak"],"masks":[{"kind":"blocks","of":"g","not":true}]}""";

        var kept = Built(With(Tree("oak", 6, 0), open));

        await Assert.That(Refusal(kept)).IsEqualTo("painted ground stays open");
        await Assert.That(Refusal(Built(With(Tree("oak", 6, 0))))).IsNull();
    }

    [Test]
    public async Task A_line_naming_a_path_by_its_rule_keeps_a_rock_off_it()
    {
        var open = """{"id":"painted ground stays open","for":["boulder"],"masks":[{"kind":"blocks","of":"way","not":true}]}""";
        var rock = """{"kind":"boulder","id":"asked","x":6,"z":12,"recipe":"pebble"}""";

        await Assert.That(Refusal(Built(With(rock, open)))).IsEqualTo("painted ground stays open");
        await Assert.That(Refusal(Built(With(rock)))).IsNotEqualTo("painted ground stays open");
    }

    [Test]
    public async Task A_mask_that_is_no_distance_is_asked_at_the_ground_under_the_foot()
    {
        var built = Built(With(Tree("oak", 6, 0), Low));

        await Assert.That(Refusal(built)).IsEqualTo("low ground only");
    }

    [Test]
    [Arguments("low ground only")]
    [Arguments("wide of the path")]
    public async Task A_line_that_only_complains_speaks_and_the_piece_stands(string id)
    {
        var line = (id == "low ground only" ? Low : OffPath.Replace("\"elm\"", "\"oak\"")).TrimEnd('}') + ",\"verdict\":\"complaint\"}";
        var map = With(Tree("oak", 6, 8), line);
        var built = Built(map);
        var projected = ProjectedLayout.Of(Without(map), new MapIntent());
        var target = PlacementQuestion.Named(DressingScope.DocOf(map), "oak", null, null, null)!;
        var answer = PlacementQuestion.Ask(BuiltWorlds.Of(projected, new MapIntent(), pastRefusals: true), projected, target);

        await Assert.That(Refusal(built)).IsNull();
        await Assert.That(built.Provenance.Pieces.Any(piece => piece.Id.Kind == PieceKinds.Tree)).IsTrue();
        await Assert.That(built.Dressing.Declines.Where(finding => finding.Name == id).Select(finding => finding.Severity)).Contains(Severity.Complaint);
        await Assert.That(answer.Lines.Single(said => said.Rule == id).Declines).IsFalse();
        await Assert.That(SketchLayoutCheck.Check(map).Where(finding => finding.Refuses)).IsEmpty();
    }

    [Test]
    public async Task Two_lines_that_only_complain_of_one_piece_both_speak()
    {
        static string Complaining(string line) => line.TrimEnd('}') + ",\"verdict\":\"complaint\"}";
        var wide = OffPath.Replace("\"elm\"", "\"oak\"");
        var map = With(Tree("oak", 6, 8), Complaining(wide), Complaining(wide.Replace("wide of", "clear of")));
        string[] both = ["clear of the path", "wide of the path"];

        await Assert.That(Built(map).Dressing.Declines.Select(finding => finding.Name).Where(both.Contains).Distinct().Order()).IsEquivalentTo(both);
        await Assert.That(Judged(map).Where(one => !one.Met).Select(one => one.Criterion.Name).Where(both.Contains).Distinct().Order()).IsEquivalentTo(both);
    }

    [Test]
    public async Task An_object_that_stands_into_another_is_named_and_a_line_with_the_rules_id_lets_it_be()
    {
        const string cart = """{"kind":"blocks","parts":[{"name":"body","blocks":[[4,0,0,5,0],[0,1,0,5,0],[1,1,0,5,0],[2,1,0,5,0],[3,1,0,5,0],[4,1,0,5,0]]}]}""";
        var carts = Map.Replace("\"elm\":", $"\"cart\":{cart},\"elm\":");
        string Lost(params string[] lines) => string.Join("; ", Judged(With(carts, Cart("asked", 4), [Cart("other", 0), .. lines]))
            .Where(one => !one.Met && one.LiftedBy is null && one.Criterion.Name == "object stands whole").Select(one => one.Subject.Stated));

        await Assert.That(Lost()).IsEqualTo("object:asked");
        await Assert.That(Lost("""{"id":"object stands whole","for":["asked"]}""")).IsEqualTo("");
    }

    [Test]
    public async Task A_distance_of_an_object_is_judged_on_the_finished_map_when_it_stood_first()
    {
        const string crate = """{"kind":"blocks","parts":[{"name":"box","blocks":[[0,0,0,5,0],[1,0,0,5,0],[0,1,0,126,0],[1,1,0,126,0]]}]}""";
        const string clear = """{"id":"clear of the other","for":["asked"],"masks":[{"kind":"blocks","of":"other","side":"across","within":6,"not":true}]}""";
        var map = Map.Replace("\"elm\":", $"\"crate\":{crate},\"elm\":");
        string Crate(string id, int x) => $$"""{"kind":"object","id":"{{id}}","recipe":"crate","x":{{x}},"z":0}""";

        var near = Judged(With(map, Crate("other", 0), [Crate("asked", 5), clear]));
        var far = Judged(With(map, Crate("other", 0), [Crate("asked", 14), clear]));

        await Assert.That(near.Where(one => !one.Met && one.Criterion.Name == "clear of the other").Select(one => one.Subject.Stated))
            .IsEquivalentTo(new[] { "object:asked" });
        await Assert.That(far.Where(one => !one.Met && one.Criterion.Name == "clear of the other")).IsEmpty();
    }

    private static string Cart(string id, int x) => $$"""{"kind":"object","id":"{{id}}","recipe":"cart","x":{{x}},"z":0}""";

    private static IReadOnlyList<Judgement> Judged(string map) => CriteriaCatalogue.Judge(
        MapWalk.Built(Built(map), null, new MapDocuments(new MapIntent(), ProjectedLayout.Of(map, new MapIntent()))).Space!);

    [Test]
    public async Task A_line_of_the_studios_name_takes_the_place_of_the_studio_row()
    {
        var counting = PlacementRules.For(PieceKinds.Tree, null, "t", "oak",
            [new PlacementRuleJson { Id = "piece off goal", For = ["tree"] }]);

        await Assert.That(counting.Rows.Any(row => row.Name == "piece off goal")).IsFalse();
    }

    [Test]
    [Arguments("""{"id":"mine","for":["willow"]}""", "dressing.placement[0].for")]
    [Arguments("""{"id":"mine","for":["tree"],"masks":[{"kind":"blocks","of":"willow","side":"across","within":1,"not":true}]}""", "dressing.placement[0].masks[0].of")]
    [Arguments("""{"id":"mine","for":["tree"],"masks":[{"kind":"blocks","of":"path","side":"across","within":40,"not":true}]}""", "dressing.placement[0].masks[0].within")]
    [Arguments("""{"id":"mine","for":["tree"],"masks":[{"kind":"shape"}]}""", "dressing.placement[0].masks[0].kind")]
    [Arguments("""{"id":"mine","for":["path"],"masks":[{"kind":"slope","to":10}]}""", "dressing.placement[0].for")]
    [Arguments("""{"id":"piece back from roads","for":["tree"]}""", "dressing.placement[0].masks")]
    [Arguments("""{"id":"mine","for":["tree"],"masks":[{"kind":"blocks","of":"g","side":"across","within":2,"not":true}]}""", "dressing.placement[0].masks[0].side")]
    [Arguments("""{"id":"mine","for":["tree"],"parts":["crown"],"masks":[{"kind":"blocks","of":"other pieces","not":true}],"share":1.5}""", "dressing.placement[0].share")]
    [Arguments("""{"id":"mine","for":["tree"],"parts":["root"],"masks":[{"kind":"blocks","of":"other pieces","not":true}]}""", "dressing.placement[0].parts")]
    [Arguments("""{"id":"mine","for":["tree"],"parts":["crown"],"masks":[{"kind":"height","to":9},{"kind":"height","from":2}],"share":0.5}""", "dressing.placement[0].share")]
    [Arguments("""{"id":"mine","for":["tree"],"parts":["crown"],"masks":[{"kind":"height","to":9}],"verdict":"maybe"}""", "dressing.placement[0].verdict")]
    [Arguments("""{"id":"piece back from road","for":["tree"],"verdict":"complaint"}""", "dressing.placement[0].verdict")]
    [Arguments("""{"id":"mine","for":["tree"],"masks":[{"kind":"blocks","of":"other pieces","not":true}]}""", "dressing.placement[0].masks")]
    [Arguments("""{"id":"mine","for":["flora"],"parts":["whole"],"masks":[{"kind":"height","to":9}]}""", "dressing.placement[0].parts")]
    public async Task A_line_that_states_what_no_field_takes_is_refused_by_name(string line, string field)
    {
        var findings = SketchLayoutCheck.Check(With(Tree("oak", 0, 0), line));

        await Assert.That(findings.Where(finding => finding.Refuses).Select(finding => finding.Field)).Contains(field);
    }

    [Test]
    public async Task A_line_on_parts_that_states_what_the_fields_take_is_accepted()
    {
        const string line = """{"id":"mine","for":["tree"],"parts":["whole","trunk"],"masks":[{"kind":"blocks","of":"other pieces","not":true},{"kind":"blocks","of":"ground","not":true}],"verdict":"complaint"}""";

        await Assert.That(SketchLayoutCheck.Check(With(Tree("oak", 0, 0), line)).Where(finding => finding.Refuses)).IsEmpty();
    }

    [Test]
    public async Task The_question_and_the_build_say_the_same_of_a_maps_lines_at_every_third_column()
    {
        var map = With(Tree("elm", 0, 0), OffPath, Low, Wet);
        var projected = ProjectedLayout.Of(Without(map), new MapIntent());
        var target = PlacementQuestion.Named(DressingScope.DocOf(map), "elm", null, null, null)!;
        var answer = PlacementQuestion.Ask(BuiltWorlds.Of(projected, new MapIntent(), pastRefusals: true), projected, target);
        var named = answer.Lines.ToDictionary(line => line.Letter, line => line.Rule);
        var disagreed = new List<string>();
        foreach (var column in answer.Board.Cells().Select(cell => (Column)cell).Where(cell => (cell.X + cell.Z) % 3 == 0))
        {
            var mark = answer.Rows[column.Z - answer.Board.MinZ][column.X - answer.Board.MinX];
            if (mark == ' ') continue;
            var said = mark == '.' ? null : named[mark];
            var built = Refusal(Built(With(Tree("elm", column.X, column.Z), OffPath, Low, Wet)));
            if (said != built) disagreed.Add($"({column.X},{column.Z}) asked {said ?? "may"}, built {built ?? "may"}");
        }
        await Assert.That($"{disagreed.Count}: {string.Join("; ", disagreed.Take(10))}").IsEqualTo("0: ");
        await Assert.That(answer.Lines.Select(line => line.Rule)).Contains("wide of the path");
    }

    [Test]
    public async Task A_distance_mask_that_requires_sees_the_whole_height_of_the_piece()
    {
        const string line = """{"id":"under a crown","for":["oak"],"masks":[{"kind":"blocks","of":"big","side":"across","within":6}]}""";
        const string big = """{"kind":"tree","id":"big","recipe":"elm","x":8,"z":0}""";

        await Assert.That(Refusal(Built(With(Tree("oak", 0, 0), line)))).IsEqualTo("under a crown");
        await Assert.That(Refusal(Built(With(Tree("oak", 0, 0), line, big)))).IsNull();
    }

    [Test]
    public async Task A_line_about_a_piece_placed_later_is_judged_on_the_finished_map_and_named_unasked()
    {
        const string line = """{"id":"apart from oaks","for":["boulder"],"masks":[{"kind":"blocks","of":"tree","side":"across","within":16,"not":true}]}""";
        var map = With(Tree("oak", 12, 0), line, """{"kind":"boulder","id":"rock","x":0,"z":0}""");
        var built = Built(map);
        var space = MapWalk.Built(built, null, new MapDocuments(new MapIntent(), ProjectedLayout.Of(map, new MapIntent()))).Space!;
        var target = PlacementQuestion.Named(DressingScope.DocOf(map), "rock", null, null, null)!;
        var answer = PlacementQuestion.Ask(built, ProjectedLayout.Of(map, new MapIntent()), target);

        await Assert.That(CriteriaCatalogue.Judge(space).Where(one => !one.Met).Select(one => one.Criterion.Name)).Contains("apart from oaks");
        await Assert.That(answer.Unasked.SelectMany(finding => finding.SubjectIds)).Contains("apart from oaks");
    }

    [Test]
    public async Task A_line_on_parts_is_named_unasked_by_the_placement_question()
    {
        const string line = """{"id":"crown high up","for":["oak"],"parts":["crown"],"masks":[{"kind":"height","from":40}]}""";
        var map = With(Tree("oak", 12, 0), line);
        var projected = ProjectedLayout.Of(map, new MapIntent());
        var target = PlacementQuestion.Named(DressingScope.DocOf(map), "oak", null, null, null)!;

        var answer = PlacementQuestion.Ask(Built(map), projected, target);

        await Assert.That(answer.Unasked.SelectMany(finding => finding.SubjectIds)).Contains("crown high up");
    }

    private const string Drawn = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
          {"id":"plate","type":"rectangle","operation":"add","min_x":-24,"max_x":24,"min_z":-24,"max_z":24,"height":10}],"groups":[]}},
          {"id":"statue","base_y":30,"piece":"statue","layout":{"shapes":[
          {"id":"body","type":"rectangle","operation":"add","min_x":0,"max_x":3,"min_z":0,"max_z":3,"height":3}],"groups":[]}}],
         "pieces":[{"id":"statue","kind":"object"}],"dressing":{"placement":[]}}
        """;

    [Test]
    public async Task A_line_with_the_id_of_a_drawn_piece_silences_that_piece()
    {
        List<string> Held(string map) => [.. CriteriaCatalogue.Judge(
                MapWalk.Built(Built(map), null, new MapDocuments(new MapIntent(), ProjectedLayout.Of(map, new MapIntent()))).Space!)
            .Where(one => !one.Met && one.LiftedBy is null && one.Criterion.Name == "piece held").Select(one => one.Criterion.Name)];
        var lifted = Drawn.Replace("\"placement\":[]", "\"placement\":[{\"id\":\"piece held\",\"for\":[\"statue\"]}]");

        await Assert.That(Held(Drawn)).IsNotEmpty();
        await Assert.That(Held(lifted)).IsEmpty();
        await Assert.That(SketchLayoutCheck.Check(lifted).Where(finding => finding.Refuses)).IsEmpty();
        await Assert.That(SketchLayoutCheck.Check(lifted.Replace("[\"statue\"]", "[\"statu\"]")).Where(finding => finding.Refuses)).IsNotEmpty();
    }

    [Test]
    public async Task A_line_with_parts_for_a_drawn_piece_is_refused()
    {
        var asked = Drawn.Replace("\"placement\":[]", """
            "placement":[{"id":"on stone","for":["statue"],"parts":["foot"],"masks":[{"kind":"blocks","blocks":["stone"]}]}]
            """);

        await Assert.That(SketchLayoutCheck.Check(asked).Where(finding => finding.Refuses).SelectMany(finding => finding.SubjectIds)).Contains("on stone");
    }

    [Test]
    [Arguments("""{"kind":"height","from":40}""", "decline", true)]
    [Arguments("""{"kind":"height","from":40}""", "complaint", true)]
    [Arguments("""{"kind":"height","to":40}""", "decline", false)]
    public async Task A_drawn_piece_is_judged_at_the_ground_under_its_foot(string mask, string verdict, bool complains)
    {
        var map = Drawn.Replace("\"placement\":[]", $$"""
            "placement":[{"id":"high ground","for":["statue"],"verdict":"{{verdict}}","masks":[{{mask}}]}]
            """);

        var said = (Built(map).Declined ?? []).Where(finding => finding.Name == "high ground").ToList();

        await Assert.That(SketchLayoutCheck.Check(map).Where(finding => finding.Refuses)).IsEmpty();
        await Assert.That(said.Select(finding => finding.Severity)).IsEquivalentTo(complains ? new Severity?[] { Severity.Complaint } : []);
    }

    [Test]
    public async Task A_drawn_piece_is_judged_once_everything_is_built()
    {
        var second = """{"kind":"fluid","id":"second","shape":"pool","outline":{"type":"rectangle","min_x":6,"min_z":-6,"max_x":14,"max_z":6},"shallows":1,"depth":3,"level":10}""";
        var mere = """{"kind":"fluid","id":"mere","shape":"pool","outline":{"type":"rectangle","min_x":-20,"min_z":-20,"max_x":-6,"max_z":-6},"shallows":1,"depth":3,"level":10}""";
        var map = Drawn.Replace("\"pieces\":[{\"id\":\"statue\",\"kind\":\"object\"}],\"dressing\":{",
            "\"pieces\":[{\"id\":\"statue\",\"kind\":\"object\"}],\"dressing\":{\"pieces\":[" + mere + "," + second + "],")
            .Replace("\"placement\":[]", """
                "placement":[{"id":"by the water","for":["statue"],"masks":[{"kind":"blocks","of":"second","side":"across","within":8}]}]
                """);

        await Assert.That(SketchLayoutCheck.Check(map).Where(finding => finding.Refuses)).IsEmpty();
        await Assert.That((Built(map).Declined ?? []).Where(finding => finding.Name == "by the water")).IsEmpty();
    }

    [Test]
    public async Task Every_failing_line_of_a_drawn_piece_is_said()
    {
        var map = Drawn.Replace("\"placement\":[]", """
            "placement":[{"id":"high","for":["statue"],"masks":[{"kind":"height","from":40}]},{"id":"higher","for":["statue"],"masks":[{"kind":"height","from":60}]}]
            """);

        await Assert.That((Built(map).Declined ?? []).Select(finding => finding.Name).Where(name => name is "high" or "higher")).IsEquivalentTo(new[] { "high", "higher" });
    }

    [Test]
    public async Task What_the_build_said_of_a_standing_piece_without_a_step_takes_the_pieces_first()
    {
        var built = Built(With(Tree("oak", 6, 8)));
        var tree = built.Provenance.Steps.First(step => step.Piece.Kind == PieceKinds.Tree);
        var said = new Finding(null, "said", Severity.Complaint) { Stage = BuildStages.Populate, Subjects = [tree.Piece.ToString()] };

        var answered = (built with { Declined = [said] }).Declines.Single();

        await Assert.That(answered.Step).IsEqualTo(tree.Index + 1);
    }

    private const string Cut = """
        "cart":{"kind":"blocks","parts":[{"name":"body","blocks":[[0,0,0,5,0],[0,1,0,5,0]]}]}
        """;

    [Test]
    [Arguments("""{"kind":"height","from":40}""", "low foot")]
    [Arguments("""{"kind":"height","to":40}""", null)]
    public async Task The_foot_of_a_piece_whose_recipe_names_none_is_its_lowest_course(string mask, string? refused)
    {
        var line = $$"""{"id":"low foot","for":["cart"],"parts":["foot"],"masks":[{{mask}}]}""";
        var map = Map.Replace("\"recipes\":{", "\"recipes\":{" + Cut + ",", StringComparison.Ordinal);

        await Assert.That(Refusal(Built(With(map, Cart("asked", 0), [line])))).IsEqualTo(refused);
    }

    [Test]
    [Arguments("""["cart"]""", """["crown"]""", "{\"kind\":\"height\",\"to\":40}", true)]
    [Arguments("""["cart"]""", """["foot"]""", "{\"kind\":\"height\",\"to\":40}", false)]
    [Arguments("""["cart"]""", """["foot"]""", "{\"kind\":\"blocks\",\"of\":\"other pieces\",\"not\":true}", true)]
    [Arguments("""["cart"]""", """["body"]""", "{\"kind\":\"height\",\"to\":40}", false)]
    [Arguments("""["tree","cart"]""", """["crown"]""", "{\"kind\":\"height\",\"to\":40}", false)]
    [Arguments("""["house"]""", """["foot"]""", "{\"kind\":\"blocks\",\"of\":\"other pieces\",\"not\":true}", true)]
    public async Task A_line_naming_a_part_no_piece_of_it_has_complains(string kinds, string parts, string mask, bool complains)
    {
        var line = $$"""{"id":"mine","for":{{kinds}},"parts":{{parts}},"masks":[{{mask}}]}""";
        var map = With(Map.Replace("\"recipes\":{", "\"recipes\":{" + Cut + ",", StringComparison.Ordinal), Cart("asked", 0), [line]);

        var found = SketchLayoutCheck.Check(map).Where(finding => finding.Field == "dressing.placement[0].parts").ToList();

        await Assert.That(found.Count).IsEqualTo(complains ? 1 : 0);
        await Assert.That(found.All(finding => finding.Severity == Severity.Complaint)).IsTrue();
    }

    private static string Tree(string style, int x, int z) => $$"""{"kind":"tree","id":"asked","recipe":"{{style}}","x":{{x}},"z":{{z}}}""";

    private static string With(string placed, params string[] lines) => With(Map, placed, lines);

    private static string With(string map, string placed, IReadOnlyList<string> lines)
    {
        var layout = JsonNode.Parse(map)!;
        layout["dressing"]!["pieces"]!.AsArray().Add(JsonNode.Parse(placed));
        foreach (var line in lines)
        {
            var stated = JsonNode.Parse(line)!;
            var list = layout["dressing"]![stated["kind"] is null ? "placement" : "pieces"]!.AsArray();
            list.Insert(stated["kind"] is null ? list.Count : 0, stated);
        }
        return layout.ToJsonString();
    }

    private static string Without(string map)
    {
        var layout = JsonNode.Parse(map)!;
        var placements = layout["dressing"]!["pieces"]!.AsArray();
        placements.RemoveAt(placements.Count - 1);
        return layout.ToJsonString();
    }

    private static BuiltWorld Built(string map) => BuiltWorlds.Of(ProjectedLayout.Of(map, new MapIntent()), new MapIntent(), pastRefusals: true);

    private static string? Refusal(BuiltWorld built) =>
        built.Dressing.Declines.Where(finding => finding.SubjectIds.Any(subject => subject == "asked" || subject.Contains(":asked", StringComparison.Ordinal)))
            .FirstOrDefault(finding => finding.Declines)?.Name;
}
