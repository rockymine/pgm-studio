using System.Text.Json.Nodes;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Criteria;
using PgmStudio.Intent;
using PgmStudio.Tests;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>A measure asked of one piece without a rule.</summary>
public sealed class MapQuestionTests
{
    private const string Dressing = """
        {"recipes":{"oak":{"kind":"tree","species":"oak","height":8},"cottage":{"kind":"house","shell":{}},"pebble":{"kind":"boulder","size":2}},
         "pieces":[{"kind":"tree","id":"oaktree","recipe":"oak","x":-20,"z":-25},{"kind":"tree","id":"second","recipe":"oak","x":-10,"z":-12},
                  {"kind":"boulder","id":"stone","x":-24,"z":-12,"recipe":"pebble"},
                  {"kind":"house","id":"hut","recipe":"cottage","wings":[{"corners":[[-4,-38],[4,-30]]}]}]}
        """;

    private const string Way = """
        [{"id":"way","label":"path","outline":{"type":"polyline","vertices":[[-28,-16],[28,-16]],"radius":1},"material":{"kind":"solid","id":13}}]
        """;

    private const string Stair = """
        {"id":"stair","type":"polygon","operation":"add","vertices":[[22,-30],[27,-30],[27,-10],[22,-10]],"floor":0,"height":20,"height_mode":"level","skirt":0,"anchor_heights":[13,13,20,20]}
        """;

    private static Space Built()
    {
        var board = new TestBoard().Land(-30, -40, 30, -5, 12).Spawn(new Rectangle(10, -30, 20, -20), new Pt(15, 12, -25), 0, Side.South)
            .Wool(new Rectangle(-28, -38, -20, -30), new Pt(-24, 12, -34), Side.South)
            .Monument(new DestroyableIntent { Name = "Monument", Anchor = new Pt(0, 14, -10) });
        var stated = JsonNode.Parse(board.Layout().ToJson())!.AsObject();
        stated["layers"]![0]!["layout"]!["shapes"]!.AsArray().Add(JsonNode.Parse(Stair));
        stated["dressing"] = JsonNode.Parse(Dressing);
        stated["paint"] = JsonNode.Parse(Way);
        var intent = board.Intent();
        var layout = ProjectedLayout.Of(stated.ToJsonString(), intent);
        var built = BuiltWorlds.Of(layout, intent, pastRefusals: true);
        return MapWalk.Built(built, null, new MapDocuments(intent, layout, null)).Space!;
    }

    [Test]
    public async Task A_question_gives_the_number_the_rule_reports()
    {
        var space = Built();
        var numbers = 0;
        var wrong = new List<string>();

        foreach (var (words, rules) in Question.Asked)
            foreach (var rule in rules)
            {
                var least = rule.Reads!.Value == MeasureValue.Least;
                var all = rule with
                {
                    Limits = [least ? Limit.Least("", 17, MeasureUnit.Blocks) : Limit.Most("", 0, MeasureUnit.Blocks)],
                    Verdict = null,
                };
                var other = rule.Against is { } against ? Question.Called(space, words, Question.Spelled(against), out _) : null;
                var within = (int)(all.Limits[0].Broken);
                foreach (var reported in Judge.Ask(space, all).Where(one => one.Measured is not null).GroupBy(one => one.Subject))
                {
                    var expected = least && rule.Reads!.Found != MeasuredPlaces.ShapeEnd ? reported.Min(one => one.Measured!.Value) : reported.Max(one => one.Measured!.Value);
                    var answered = Question.Of(space, reported.Key, words, other, within)?.Measured?.Value;
                    numbers++;
                    if (answered != expected) wrong.Add($"{rule.Name} of {reported.Key}: rule {expected}, question {answered}");
                }
            }

        await Assert.That(wrong).IsEmpty();
        await Assert.That(numbers).IsGreaterThan(20);
    }

    [Test]
    public async Task The_end_of_a_shape_answers_with_the_worse_of_its_two_ends()
    {
        var space = Built();
        var stair = space.Pieces.Where(piece => piece.ToString().Contains("stair")).Select(space.Whole).Single();
        const string words = "height difference, neighbours, least, end of the shape";

        var answered = Question.Of(space, stair, words, null, 16)!;

        await Assert.That(answered.Measured!.Value).IsGreaterThan(4);
    }

    [Test]
    public async Task Every_measure_offered_answers_for_every_piece()
    {
        var space = Built();
        var failed = new List<string>();

        foreach (var words in Question.Asked.Keys)
            foreach (var stated in Question.Others(words).Concat(["house", "goal", "stone", "grass", "object door"]).Append(null))
            {
                var other = stated is null ? null : Question.Called(space, words, stated, out _);
                if (other is null && Question.NeedsOther(words)) continue;
                foreach (var piece in space.Pieces.Select(space.Whole))
                    try { Question.Of(space, piece, words, other, 16); }
                    catch (Exception thrown) { failed.Add($"{words} against {stated} of {piece}: {thrown.Message}"); }
            }

        await Assert.That(failed).IsEmpty();
    }

    [Test]
    public async Task A_word_that_names_nothing_is_not_measured_to()
    {
        var space = Built();
        var words = "distance, flat line, least";

        await Assert.That(Question.Called(space, words, "shed", out var unnamed)).IsNull();
        await Assert.That(unnamed).IsEqualTo("shed");
        await Assert.That(Question.Called(space, words, "stone", out _)).IsNotNull();
        await Assert.That(Question.Called(space, words, "house,tree", out _)!.Subjects.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_side_is_stated_only_where_a_rule_of_the_measure_reads_one()
    {
        var space = Built();
        const string walk = "distance, fewest blocks walk, least";

        await Assert.That(Question.Called(space, "distance, flat line, least", "enemy goal", out _)).IsNull();
        await Assert.That(Question.Called(space, walk, "goal", out _)).IsNull();
        await Assert.That(Question.Called(space, walk, "own goal", out _)!.Whose).IsEqualTo(Whose.Own);
    }

    [Test]
    public async Task A_part_is_taken_only_where_a_rule_of_the_measure_names_it()
    {
        var space = Built();
        var words = Question.Asked.Keys.First(key => Question.Others(key).Any(other => other.Split(',').Contains("object door")));

        await Assert.That(Question.Called(space, words, "object door", out _)).IsNotNull();
        await Assert.That(Question.Called(space, "distance, flat line, least", "tree crown", out _)).IsNull();
        await Assert.That(Question.Called(space, "distance, flat line, least", "house dor", out _)).IsNull();
    }

    [Test]
    public async Task A_piece_is_named_as_an_answer_prints_it()
    {
        var space = Built();

        var copy = Question.Called(space, "distance, flat line, least", "tree:oaktree#1", out _)!;

        await Assert.That(space.Pieces.Where(piece => copy.Names(space.Record, piece)).Select(piece => piece.ToString())).IsEquivalentTo(["tree:oaktree#1"]);
    }

    [Test]
    public async Task Every_word_a_refusal_names_is_accepted()
    {
        var space = Built();

        var refused = Question.Asked.Keys.SelectMany(words => Question.Others(words)
            .Where(stated => Question.Called(space, words, stated, out _) is null).Select(stated => $"{words}: {stated}"));

        await Assert.That(refused).IsEmpty();
    }

    [Test]
    public async Task A_measure_of_a_block_group_is_not_offered()
    {
        await Assert.That(Question.Asked.Keys).DoesNotContain("cover, neighbours, ratio");
        await Assert.That(Question.Asked.Keys).DoesNotContain("extent, count, ratio");
    }

    [Test]
    public async Task A_distance_that_finds_nothing_says_how_far_it_looked_and_a_count_says_none()
    {
        var space = Built();
        var tree = space.Pieces.Where(piece => piece.Kind == PieceKinds.Tree).Select(space.Whole).First();
        var distance = Question.Asked.Keys.First(key => key == "distance, flat line, least");

        var near = Question.Of(space, tree, distance, Question.Called(space, distance, "boulder", out _), 2)!;
        await Assert.That(near.Measured).IsNull();
        await Assert.That(near.Message).Contains("nothing within 2 blocks");

        var lost = Question.Of(space, tree, "extent, count, count, lost", Question.Called(space, "extent, count, count, lost", "modifier", out _), 16)!;
        await Assert.That(lost.Message).Contains("none");
        await Assert.That(lost.Blocks).IsNull();
    }
}
