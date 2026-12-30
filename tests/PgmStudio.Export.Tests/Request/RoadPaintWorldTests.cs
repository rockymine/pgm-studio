using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Export.Tests;

public sealed class RoadPaintWorldTests
{
    private const string Layout =
        """
        {"mapTheme":"turf","themes":{"turf":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1}},
           {"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]}},
         "modifiers":[{"id":"way","op":"road","grade":0,"shoulder":0,"mask":{"areas":[{"type":"polyline","vertices":[[-25,-5],[0,15],[25,-5]],"radius":2.5}],"mirror":false}}],
         "paint":[{"id":"lay","material":{"kind":"solid","id":4},"outline":{"of":"way"}}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":30,"height":6}],"groups":[]}}]}
        """;

    private const string Pits =
        """{"id":"pits","op":"crater","floor":3,"mask":{"areas":[{"type":"ellipse","center_x":-25, "center_z":-5,"radius":6},{"type":"ellipse","center_x":25, "center_z":-5,"radius":6}],"mirror":false}},""";

    private static readonly Column[] Ends = [new(-25, -5), new(25, -5)];

    [Test]
    public async Task A_rule_on_a_bent_road_paints_the_columns_the_road_levelled_and_no_others()
    {
        var sunk = Layout.Replace("\"modifiers\":[", "\"modifiers\":[" + Pits);
        var (before, built) = (Built(sunk.Replace("\"id\":\"way\",", "\"id\":\"way\",\"off\":true,")), Built(sunk));
        var columns = built.Surface!.Keys.Where(cell => Ends.All(end => Math.Max(Math.Abs(cell.X - end.X), Math.Abs(cell.Z - end.Z)) > 8)).ToList();

        var levelled = columns.Where(cell => built.Surface![cell] != before.Surface![cell]).ToHashSet();
        var painted = columns.Where(cell => built.World.GetBlock(cell.X, built.Surface![cell] - 1, cell.Z).Id == 4).ToHashSet();

        await Assert.That(levelled).IsNotEmpty();
        await Assert.That(painted).IsEquivalentTo(levelled);
    }

    private static BuiltWorld Built(string layout) => BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
}
