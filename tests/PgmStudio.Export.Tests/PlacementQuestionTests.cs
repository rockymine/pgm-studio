using System.Text.Json.Nodes;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>The placement question against the build, column by column on a small map.</summary>
public sealed class PlacementQuestionTests
{
    private const string Map = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":0,"max_x":26,"min_z":0,"max_z":26,"height":10}],
          "groups":[{"id":"i1","name":"Ground","mirrors":true,"shapeIds":["a"]}]}}],
         "paint":[{"id":"g","outline":{"type":"rectangle","min_x":0,"max_x":26,"min_z":0,"max_z":18},"material":{"kind":"solid","id":2}},
                  {"id":"way","label":"path","outline":{"type":"polyline","vertices":[[0,13],[26,13]],"radius":1},"material":{"kind":"solid","id":13}}],
         "dressing":{"styles":{
             "oak":{"kind":"recipe","label":"tree","parts":[{"name":"trunk","blocks":[[0,0,0,17,0],[1,0,0,17,0],[0,0,1,17,0],[1,0,1,17,0],[0,1,0,17,0],[0,2,0,17,0],[1,2,0,18,0],[0,3,0,18,0]]}]},
             "cart":{"kind":"recipe","label":"object","parts":[{"name":"body","blocks":[[0,0,0,5,0],[1,0,0,5,0],[2,0,0,5,0],[2,0,1,5,0]]}]},
             "rock":{"kind":"boulder","form":"round","size":3}},
           "props":[
             {"kind":"recipe","id":"first","x":4,"z":4,"style":"oak"},
             {"kind":"recipe","id":"wagon","x":20,"z":5,"turn":90,"style":"cart"},
             {"kind":"boulder","id":"stone","x":10,"z":21,"style":"rock"},
             {"kind":"chest","id":"box","x":20,"z":22}]}}
        """;

    private static MapIntent Intent() => new() { Symmetry = new Fold(FoldModes.Asked(SymmetryModes.Rot180), 13, 13) };

    [Test]
    [Arguments("oak")]
    [Arguments("cart")]
    [Arguments("rock")]
    public async Task A_style_is_answered_at_every_column_as_the_build_places_it(string style)
    {
        var doc = DressingScope.DocOf(Map);
        var thing = PlacementQuestion.Named(doc, style, null, null, null)!;
        var prop = style == "rock" ? "boulder" : "recipe";

        await Agrees(thing, column => Added(column, $$"""{"kind":"{{prop}}","id":"asked","style":"{{style}}"}"""), "asked");
    }

    [Test]
    public async Task A_boulder_beside_a_face_is_answered_at_every_column_as_the_build_places_it()
    {
        var map = Map.Replace("\"height\":10}],", "\"height\":10},\n          {\"id\":\"b\",\"type\":\"rectangle\",\"operation\":\"add\",\"min_x\":0,\"max_x\":26,\"min_z\":0,\"max_z\":6,\"height\":22}],", StringComparison.Ordinal)
            .Replace("\"shapeIds\":[\"a\"]", "\"shapeIds\":[\"a\",\"b\"]", StringComparison.Ordinal);
        var thing = PlacementQuestion.Named(DressingScope.DocOf(map), "rock", null, null, null)!;

        await Agrees(thing, column => Added(column, """{"kind":"boulder","id":"asked","style":"rock"}""", map), "asked", map);
        var said = PlacementQuestion.Ask(Built(map), Projected(map), thing).Lines.Single(line => line.Rule == "boulder off steep ground");
        await Assert.That(said.Declines).IsTrue();
        await Assert.That(said.Lines.Single().Masks!.Single().To).IsEqualTo(60);
    }

    [Test]
    public async Task A_house_beside_a_face_is_answered_by_the_rule_that_refuses_it_in_the_build()
    {
        var map = Map.Replace("\"height\":10}],", "\"height\":10},\n          {\"id\":\"b\",\"type\":\"rectangle\",\"operation\":\"add\",\"min_x\":0,\"max_x\":26,\"min_z\":0,\"max_z\":6,\"height\":22}],", StringComparison.Ordinal)
            .Replace("\"shapeIds\":[\"a\"]", "\"shapeIds\":[\"a\",\"b\"]", StringComparison.Ordinal)
            .Replace("\"rock\":{", "\"hut\":{\"kind\":\"house\",\"shell\":{}},\"rock\":{", StringComparison.Ordinal);
        var thing = PlacementQuestion.Named(DressingScope.DocOf(map), "hut", 4, 4, null)!;

        var answer = PlacementQuestion.Ask(Built(map), Projected(map), thing);

        await Assert.That(answer.Lines.Select(line => line.Rule)).Contains("site not level");
    }

    [Test]
    public async Task A_thing_moved_from_its_own_place_is_answered_without_its_own_blocks()
    {
        var thing = PlacementQuestion.Named(DressingScope.DocOf(Map), "wagon", null, null, null)!;

        await Agrees(thing, column => Moved("wagon", column), "wagon");
    }

    [Test]
    public async Task A_raised_thing_is_answered_at_every_column_as_the_build_places_it_over_the_trees_below()
    {
        var map = Map.Replace("{\"kind\":\"chest\"", "{\"kind\":\"recipe\",\"id\":\"deck\",\"x\":20,\"z\":13,\"style\":\"cart\",\"height\":{\"at\":20}},\n             {\"kind\":\"chest\"", StringComparison.Ordinal);
        var thing = PlacementQuestion.Named(DressingScope.DocOf(map), "deck", null, null, null)!;

        await Agrees(thing, column => Moved("deck", column, map), "deck", map);
        var answer = PlacementQuestion.Ask(Built(map), Projected(map), thing);
        await Assert.That(answer.Rows[4 - answer.Board.MinZ][4 - answer.Board.MinX]).IsEqualTo('.').Because("the tree at (4, 4) ends far under it");
    }

    [Test]
    public async Task A_raised_thing_with_blocks_hanging_under_it_is_answered_from_its_lowest_block()
    {
        var map = Map.Replace("\"rock\":{", "\"rope\":{\"kind\":\"recipe\",\"label\":\"object\",\"parts\":[{\"name\":\"body\",\"blocks\":[[0,0,0,5,0],[1,0,0,5,0],[0,-1,0,5,0],[0,-2,0,5,0],[0,-3,0,5,0],[0,-4,0,5,0],[0,-5,0,5,0]]}]},\n             \"rock\":{", StringComparison.Ordinal)
            .Replace("{\"kind\":\"chest\"", "{\"kind\":\"recipe\",\"id\":\"deck\",\"x\":20,\"z\":5,\"style\":\"rope\",\"height\":{\"at\":16}},\n             {\"kind\":\"chest\"", StringComparison.Ordinal);
        var thing = PlacementQuestion.Named(DressingScope.DocOf(map), "deck", null, null, null)!;

        await Agrees(thing, column => Moved("deck", column, map), "deck", map);
    }

    [Test]
    public async Task A_thing_that_stands_is_offered_its_own_place()
    {
        var built = Built(Map);
        var doc = DressingScope.DocOf(Projected(Map));
        foreach (var (id, column) in new (string, Column)[] { ("first", (4, 4)), ("wagon", (20, 5)), ("stone", (10, 21)) })
        {
            var answer = PlacementQuestion.Ask(built, Projected(Map), PlacementQuestion.Named(doc, id, null, null, null)!);
            await Assert.That(answer.Rows[column.Z - answer.Board.MinZ][column.X - answer.Board.MinX]).IsEqualTo('.')
                .Because($"{id} stands at ({column.X}, {column.Z})");
        }
    }

    [Test]
    public async Task A_house_style_names_the_rule_the_build_names_at_every_fourth_column()
    {
        var map = Map.Replace("\"rock\":{", "\"hut\":{\"kind\":\"house\",\"shell\":{}},\"rock\":{", StringComparison.Ordinal);
        var thing = PlacementQuestion.Named(DressingScope.DocOf(map), "hut", 5, 5, null)!;

        await Agrees(thing, column => Added(column, $$"""{"kind":"house","id":"asked","style":"hut","wings":[{"corners":[[{{column.X}},{{column.Z}}],[{{column.X + 4}},{{column.Z + 4}}]]}]}""", map), "asked", map, every: 4);
    }

    [Test]
    public async Task A_chest_with_a_stated_height_is_asked_for_a_block_under_it_and_a_free_place()
    {
        var map = Map.Replace("\"x\":20,\"z\":22", "\"x\":20,\"z\":22,\"height\":{\"at\":11}", StringComparison.Ordinal);
        var thing = PlacementQuestion.Named(DressingScope.DocOf(map), "box", null, null, null)!;

        await Agrees(thing, column => Moved("box", column, map), "box", map);
        var said = PlacementQuestion.Ask(Built(map), Projected(map), thing).Lines.Select(line => line.Rule).ToList();
        await Assert.That(said).Contains("chest on a block");
    }

    [Test]
    public async Task A_letter_says_whether_the_build_declines_or_only_complains()
    {
        var bare = Map.Replace("\"material\":{\"kind\":\"solid\",\"id\":2}", "\"material\":{\"kind\":\"solid\",\"id\":1}", StringComparison.Ordinal);
        var answer = PlacementQuestion.Ask(Built(bare), Projected(bare), PlacementQuestion.Named(DressingScope.DocOf(bare), "oak", null, null, null)!);

        await Assert.That(answer.Lines.Single(line => line.Rule == "tree on soil").Declines).IsFalse();
        await Assert.That(answer.Lines.First(line => line.Rule != "tree on soil").Declines).IsTrue();
    }

    [Test]
    public async Task A_kind_wins_over_a_style_of_the_same_word_and_a_style_reads_no_size_of_its_own()
    {
        var doc = DressingScope.DocOf(Map.Replace("\"rock\":{", "\"boulder\":{\"kind\":\"boulder\",\"form\":\"round\",\"size\":3},\"hut\":{\"kind\":\"house\",\"shell\":{}},\"rock\":{", StringComparison.Ordinal));
        await Assert.That(PlacementQuestion.Named(doc, "boulder", null, null, null)!.Prop).IsNull();

        await Assert.That(PlacementQuestion.Unread(PlacementQuestion.Named(doc, "oak", 3, null, 4)!, 3, null, 4)).IsEquivalentTo(["width", "rise"]);
        await Assert.That(PlacementQuestion.Unread(PlacementQuestion.Named(doc, "hut", 3, 3, null)!, 3, 3, null)).IsEmpty();
        await Assert.That(PlacementQuestion.Unread(PlacementQuestion.Named(doc, "tree", 3, 3, 4)!, 3, 3, 4)).IsEmpty();
    }

    [Test]
    public async Task A_word_that_names_nothing_is_not_asked()
    {
        var doc = DressingScope.DocOf(Map);

        await Assert.That(PlacementQuestion.Named(doc, "willow", null, null, null)).IsNull();
        await Assert.That(PlacementQuestion.Words(doc)).Contains("tree").And.Contains("oak").And.Contains("wagon");
    }

    private static async Task Agrees(PlacementQuestion.Thing thing, Func<Column, string> with, string asked, string map = Map, int every = 1)
    {
        var projected = Projected(map);
        var answer = PlacementQuestion.Ask(Built(map), projected, thing);
        var named = answer.Lines.ToDictionary(line => line.Letter, line => line.Rule);
        var disagreed = new List<string>();
        var checkedColumns = 0;
        foreach (var column in answer.Board.Cells().Select(cell => (Column)cell))
        {
            var mark = answer.Rows[column.Z - answer.Board.MinZ][column.X - answer.Board.MinX];
            if (mark == ' ' || (column.X + column.Z) % every != 0) continue;
            checkedColumns++;
            var said = mark == '.' ? null : named[mark];
            var built = Refusal(Built(with(column)), asked);
            if (said != built) disagreed.Add($"({column.X},{column.Z}) asked {said ?? "may"}, built {built ?? "may"}");
        }
        await Assert.That(checkedColumns).IsGreaterThan(0);
        await Assert.That($"{disagreed.Count}: {string.Join("; ", disagreed.Take(10))}").IsEqualTo("0: ");
    }

    private static readonly string?[] Unasked = [DressingRules.RouteCrossed, DressingRules.WayThrough, DressingRules.PassAround];

    private static string? Refusal(BuiltWorld built, string id)
    {
        var said = built.Dressing.Declines.Where(finding => !Unasked.Contains(finding.Rule)
            && finding.SubjectIds.Any(subject => subject == id || subject.Contains($":{id}", StringComparison.Ordinal))).ToList();
        return (said.FirstOrDefault(finding => finding.Declines) ?? said.FirstOrDefault(finding => finding.Name == "tree on soil"))?.Name;
    }

    private static string Projected(string map) => ProjectedLayout.Of(map, Intent());

    private static BuiltWorld Built(string map) => BuiltWorlds.Of(Projected(map), Intent(), pastRefusals: true);

    private static string Added(Column column, string prop, string map = Map)
    {
        var layout = JsonNode.Parse(map)!;
        var added = JsonNode.Parse(prop)!;
        if (added["kind"]!.GetValue<string>() != "house") (added["x"], added["z"]) = (column.X, column.Z);
        layout["dressing"]!["props"]!.AsArray().Add(added);
        return layout.ToJsonString();
    }

    private static string Moved(string id, Column column, string map = Map)
    {
        var layout = JsonNode.Parse(map)!;
        var prop = layout["dressing"]!["props"]!.AsArray().First(at => at!["id"]!.GetValue<string>() == id)!;
        (prop["x"], prop["z"]) = (column.X, column.Z);
        return layout.ToJsonString();
    }
}
