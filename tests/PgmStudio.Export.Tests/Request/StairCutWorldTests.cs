using PgmStudio.Criteria;
using PgmStudio.Intent;
using PgmStudio.Measures;

namespace PgmStudio.Export.Tests;

public sealed class StairCutWorldTests
{
    private const string Hill = """{"id":"hill","op":"mound","rise":11,"mask":{"areas":[{"type":"ellipse","center_x":0, "center_z":-14,"radius":16}],"mirror":false}}""";

    private const string Road = """{"id":"way","op":"road","grade":0.5,"shoulder":6,"mask":{"areas":[{"type":"polyline","vertices":[[0,-30],[0,0]],"radius":3.5}],"mirror":false}}""";

    private const string Stair = """{"id":"stair","type":"polygon","operation":"add","vertices":[[-2,-30],[3,-30],[3,0],[-2,0]],"floor":0,"height":14,"height_mode":"level","skirt":0,"anchor_heights":[4,4,10,10],"theme":"flags"}""";

    private const string Terraces = """{"id":"terrace","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":10,"height":14},""";

    private const string Cliff = """{"id":"cliff","type":"rectangle","operation":"add","min_x":3,"min_z":-35,"max_x":20,"max_z":5,"height":18},""";

    private const string SplitCliffs =
        """{"id":"west","type":"rectangle","operation":"add","min_x":-20,"min_z":-35,"max_x":-2,"max_z":-15,"height":18},{"id":"east","type":"rectangle","operation":"add","min_x":3,"min_z":-15,"max_x":20,"max_z":5,"height":18},""";

    private const string Walls =
        """{"id":"wall-west","type":"rectangle","operation":"add","min_x":-4,"min_z":-30,"max_x":-2,"max_z":0,"height":15,"theme":"flags"},{"id":"wall-east","type":"rectangle","operation":"add","min_x":3,"min_z":-30,"max_x":5,"max_z":0,"height":15,"theme":"flags"},{"id":"lintel","type":"rectangle","operation":"add","min_x":-4,"min_z":0,"max_x":5,"max_z":1,"floor":14,"height":1,"theme":"flags"},""";

    private const string Template =
        """
        {"mapTheme":"turf","themes":{"turf":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1}},
           {"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]},
         "flags":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1}},
           {"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":4},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":1},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]}},
         "modifiers":[MODIFIERS],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":4},
           UNDER STAIR],"groups":[]}}]}
        """;

    private static string Board(string modifiers, string floor = "flags", string under = "") => Template
        .Replace("MODIFIERS", modifiers)
        .Replace("UNDER", under)
        .Replace("STAIR", Stair.Replace("\"theme\":\"flags\"", $"\"theme\":\"{floor}\""));

    private static IReadOnlyList<Judgement> Judged(string layout)
    {
        var built = BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
        return CriteriaCatalogue.Judge(new Space(built.Provenance, built.World, Surface: built.Surface), GroundCriteria.StairCutIntoLand);
    }

    private static IEnumerable<string> Failed(string layout) => Judged(layout).Where(judgement => !judgement.Met).Select(judgement => judgement.Subject.Piece?.Unit ?? "");

    [Test]
    public async Task A_stair_dug_into_a_grass_hill_is_complained_about()
    {
        var fault = Judged(Board(Hill)).Single(judgement => judgement.Subject.Piece?.Unit == "stair");

        await Assert.That(fault.Met).IsFalse();
        await Assert.That(fault.Measured!.Value).IsGreaterThan(GroundCriteria.CutSides);
        await Assert.That(fault.Says!).Contains("higher on both sides");
    }

    [Test]
    public async Task A_stair_dug_into_stacked_shapes_is_complained_about() =>
        await Assert.That(Failed(Board("", under: Terraces))).Contains("stair");

    [Test]
    public async Task A_stair_along_a_cliff_it_did_not_cut_passes() =>
        await Assert.That(Failed(Board("", under: Cliff))).DoesNotContain("stair");

    [Test]
    public async Task A_stair_with_a_cliff_left_of_one_half_and_right_of_the_other_passes() =>
        await Assert.That(Failed(Board("", under: SplitCliffs))).DoesNotContain("stair");

    [Test]
    public async Task A_cut_stair_held_back_by_walls_in_their_own_material_passes() =>
        await Assert.That(Failed(Board("", under: Terraces + Walls))).DoesNotContain("stair");

    [Test]
    public async Task A_road_along_the_stair_eases_the_hill_and_nothing_fails() =>
        await Assert.That(Failed(Board($"{Hill},{Road}"))).DoesNotContain("stair");

    [Test]
    public async Task A_cut_stair_floored_like_the_ground_beside_it_is_not_judged() =>
        await Assert.That(Judged(Board(Hill, floor: "turf")).Where(judgement => judgement.Subject.Piece?.Unit == "stair")).IsEmpty();
}
