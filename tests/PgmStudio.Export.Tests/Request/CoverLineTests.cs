using PgmStudio.World;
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
         "paint":[{"id":"g","outline":{"type":"rectangle","min_x":-24,"max_x":24,"min_z":-24,"max_z":24},"material":{"kind":"solid","id":2}},
          {"id":"meadow","outline":{"type":"rectangle","min_x":-24,"max_x":24,"min_z":-24,"max_z":24},"material":{"kind":"solid","id":31,"data":1},
           "masks":[{"kind":"blocks","blocks":["air"]},{"kind":"blocks","blocks":["grass block"],"side":"below"}]}],
         "dressing":{"pieces":[],"placement":[]}}
        """;

    private const string Verge = """{"id":"bare verge","for":["flora"],"masks":[{"kind":"blocks","of":"spawn ground","side":"across","within":2,"not":true}]}""";

    private static readonly MapIntent Intent = new() { Spawns = [new SpawnIntent { Team = "red", X = -10, Z = -10, Height = new Height.Absolute(10), Turn = 0, Protection = [new PgmStudio.Geom.Rectangle(-20, -20, 0, 0)] }] };

    [Test]
    public async Task Nothing_grows_on_kept_clear_ground_and_nothing_is_said_where_the_rest_grows()
    {
        var built = Built(Map);

        await Assert.That(Planted(built, (column) => column.X is >= 10 and < 20 && column.Z is >= 10 and < 20)).IsEqualTo(0);
        await Assert.That(built.Dressing.Declines.Where(finding => finding.Rule == DressingRules.PlacementLine)).IsEmpty();
    }

    [Test]
    public async Task A_line_of_the_map_bares_the_ground_round_a_spawn()
    {
        var free = Built(Map);
        var verged = Built(With(Verge));

        await Assert.That(Planted(verged, _ => true)).IsLessThan(Planted(free, _ => true));
    }

    [Test]
    public async Task A_line_that_only_complains_lets_grass_grow_and_says_so()
    {
        var free = Built(Map);
        var warned = Built(With(Verge.TrimEnd('}') + ",\"verdict\":\"complaint\"}"));

        await Assert.That(Planted(warned, _ => true)).IsEqualTo(Planted(free, _ => true));
        var said = warned.Dressing.Declines.Single(finding => finding.Name == "bare verge");
        await Assert.That(said.Severity).IsEqualTo(Severity.Complaint);
    }

    [Test]
    public async Task Each_line_that_only_complains_is_told_every_block_it_fails_on()
    {
        static string Complaining(string line) => line.TrimEnd('}') + ",\"verdict\":\"complaint\"}";
        var warned = Built(With(Complaining(Verge), Complaining(Verge.Replace("bare verge", "clear verge"))));
        string Said(string line) => warned.Dressing.Declines.Single(finding => finding.Name == line).Message.Replace(line, "");

        await Assert.That(Said("clear verge")).IsEqualTo(Said("bare verge"));
    }

    [Test]
    public async Task A_line_without_masks_of_a_studio_name_lets_grass_onto_kept_ground()
    {
        var built = Built(With("""{"id":"piece off kept clear","for":["flora"]}"""));

        await Assert.That(Planted(built, column => column.X is >= 10 and < 20 && column.Z is >= 10 and < 20)).IsGreaterThan(0);
    }

    [Test]
    public async Task An_area_the_lines_leave_without_a_plant_is_named_once()
    {
        const string meadow = """
            "id":"meadow","outline":{"type":"rectangle","min_x":-24,"max_x":24,"min_z":-24,"max_z":24}
            """;
        var built = Built(Map.Replace(meadow, meadow.Replace("-24", "12").Replace("24", "18")));

        await Assert.That(Planted(built, _ => true)).IsEqualTo(0);
        var said = built.Dressing.Declines.Single(finding => finding.Rule == DressingRules.PlacementLine);
        await Assert.That(said.Name).IsEqualTo("piece off kept clear");
    }

    [Test]
    public async Task Grass_grows_in_front_of_a_spawn_door()
    {
        var built = Built(Map);

        await Assert.That(Planted(built, column => column.X is >= -14 and < -6 && column.Z is >= -6 and < -2)).IsGreaterThan(0);
    }

    private static string With(params string[] lines)
    {
        var layout = JsonNode.Parse(Map)!;
        foreach (var line in lines) layout["dressing"]!["placement"]!.AsArray().Add(JsonNode.Parse(line));
        return layout.ToJsonString();
    }

    private static BuiltWorld Built(string map) => BuiltWorlds.Of(ProjectedLayout.Of(map, Intent), Intent, pastRefusals: true);

    private static int Planted(BuiltWorld built, Func<Column, bool> among) =>
        built.Dressing.Placements.Where(placed => placed.Piece.Kind == PieceKinds.Flora).SelectMany(placed => placed.Cells).Count(among);
}
