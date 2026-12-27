using System.Text.Json.Nodes;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>Where grass and water may go, asked line by line.</summary>
public sealed class CoverLineTests
{
    private const string Map = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
          {"id":"plate","type":"rectangle","operation":"add","min_x":-24,"max_x":24,"min_z":-24,"max_z":24,"height":10},
          {"id":"yard","type":"rectangle","operation":"add","min_x":10,"max_x":20,"min_z":10,"max_z":20,"height":10,"keepClear":true}],"groups":[]}}],
         "paint":[{"id":"g","outline":{"type":"rectangle","min_x":-24,"max_x":24,"min_z":-24,"max_z":24},"material":{"kind":"solid","id":2}}],
         "dressing":{"props":[{"kind":"flora","id":"meadow","outline":{"type":"rectangle","min_x":-24,"max_x":24,"min_z":-24,"max_z":24},
           "spec":{"coverage":1}}],"placement":[]}}
        """;

    private const string Verge = """{"id":"bare verge","for":["flora"],"masks":[{"kind":"blocks","of":"spawn ground","side":"across","within":2,"not":true}]}""";

    private static readonly MapIntent Intent = new() { Spawns = [new SpawnIntent { Team = "red", Point = new Pt(-10, 10, -10), Yaw = 0, Protection = [new PgmStudio.Geom.Rectangle(-20, -20, 0, 0)] }] };

    [Test]
    public async Task Nothing_grows_on_kept_clear_ground_and_the_line_is_named()
    {
        var built = Built(Map);

        await Assert.That(Planted(built, (column) => column.X is >= 10 and < 20 && column.Z is >= 10 and < 20)).IsEqualTo(0);
        await Assert.That(built.Dressing.Declines.Select(finding => finding.Name)).Contains("prop off kept clear");
    }

    [Test]
    public async Task A_line_of_the_map_bares_the_ground_round_a_spawn()
    {
        var free = Built(Map);
        var verged = Built(With(Verge));

        await Assert.That(Planted(verged, _ => true)).IsLessThan(Planted(free, _ => true));
        await Assert.That(verged.Dressing.Declines.Select(finding => finding.Name)).Contains("bare verge");
    }

    [Test]
    public async Task A_line_without_masks_lets_grass_onto_kept_ground_only_where_the_studio_line_may_be_replaced()
    {
        var built = Built(With("""{"id":"prop off kept clear","for":["flora"]}"""));

        await Assert.That(Planted(built, column => column.X is >= 10 and < 20 && column.Z is >= 10 and < 20)).IsEqualTo(0);
    }

    private static string With(string line)
    {
        var layout = JsonNode.Parse(Map)!;
        layout["dressing"]!["placement"]!.AsArray().Add(JsonNode.Parse(line));
        return layout.ToJsonString();
    }

    private static BuiltWorld Built(string map) => BuiltWorlds.Of(ProjectedLayout.Of(map, Intent), Intent, pastRefusals: true);

    private static int Planted(BuiltWorld built, Func<Column, bool> among) =>
        built.Dressing.Placements.Where(placed => placed.Piece.Kind == PieceKinds.Flora).SelectMany(placed => placed.Cells).Count(among);
}
