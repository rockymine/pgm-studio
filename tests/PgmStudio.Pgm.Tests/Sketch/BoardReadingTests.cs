using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A board of two teams, half turned: each has a main island round a hole, a lane to a wool room, a second wool room
/// over an isolation cut, and its side of the one crossing, with a stepping stone in the middle.</summary>
public sealed class BoardReadingTests
{
    private static readonly TestBoard Board = new TestBoard()
        .Land(-20, 10, 20, 20, 12).Land(-20, 20, -10, 30, 12).Land(0, 20, 20, 30, 12).Land(-20, 30, 20, 40, 12)
        .Land(-20, 40, -10, 80, 12).Land(30, 20, 50, 30, 12).Land(-2, -2, 2, 2, 12, mirrored: false)
        .Spawn(new Rectangle(10, 32, 18, 38), new Pt(14, 12, 35), 180, Side.North)
        .Wool(new Rectangle(-20, 70, -10, 80), new Pt(-15, 12, 75), "red", Side.North)
        .Wool(new Rectangle(40, 20, 50, 30), new Pt(45, 12, 25), "pink", Side.West)
        .With(intent => intent with
        {
            Wools =
            [
                .. intent.Wools!, .. intent.Wools!.Select(wool => wool with
                {
                    Owner = "blue", Color = "", Stamp = wool.Stamp.At(1), Spawn = new Pt(-wool.Spawn.X, 12, -wool.Spawn.Z), Doors = [],
                    Protection = [.. wool.Protection.Select(room => room.Mapped((x, z) => (-x, -z)))],
                }),
            ],
        })
        .Build(new Rectangle(-5, -10, 5, 10)).Build(new Rectangle(20, 20, 30, 30));

    private static IReadOnlyList<BoardRegion> Regions()
    {
        var intent = PlayIds.Assign(Board.Intent());
        return BoardReading.Of(Board.Layout().ToJson(), intent)!;
    }

    private static Space Space(IReadOnlyList<BoardRegion>? regions) =>
        new(new WorldProvenance(), Standing: Standing.Stated(Board.Intent()), Board: regions);

    [Test]
    public async Task The_reading_answers_every_word_with_its_columns_and_its_team()
    {
        var regions = Regions();
        BoardRegion Of(string word, string? team, int index = 0) => regions.Where(region => region.Word == word && region.Team == team).ElementAt(index);

        await Assert.That(regions.Select(region => region.Word).Distinct()).IsEquivalentTo(BoardRegions.All);
        await Assert.That(regions.Where(region => region.Word == BoardRegions.Island).Select(region => region.Team)).IsEquivalentTo(["red", "red", "blue", "blue", null]);
        await Assert.That(Of(BoardRegions.SteppingStone, null).Columns).IsEqualTo(Columns.Of(new ColumnRect(-2, -2, 2, 2)));
        await Assert.That(Of(BoardRegions.Hole, null).Columns.Count).IsEqualTo(100);
        await Assert.That(Of(BoardRegions.IsolationCut, "red").Columns).IsEqualTo(Columns.Of(new ColumnRect(20, 20, 30, 30)));
        await Assert.That(Of(BoardRegions.MiddleZone, null).Columns).IsEqualTo(Columns.Of(new ColumnRect(-5, -10, 5, 10)).Except(Columns.Of(new ColumnRect(-2, -2, 2, 2))));
        await Assert.That(regions.Where(region => region.Word == BoardRegions.Lane && region.Team == "red").Select(region => region.Columns.Bounds))
            .IsEquivalentTo([new ColumnRect(-20, 40, -10, 70), new ColumnRect(30, 20, 40, 30)]);
    }

    [Test]
    public async Task A_board_stating_one_team_reads_as_the_board_stating_both()
    {
        var both = Board.Intent();
        var one = both with
        {
            Spawns = [.. both.Spawns.Where(spawn => spawn.Team == "red")], Wools = [.. both.Wools!.Where(wool => wool.Owner == "red")],
        };
        await Assert.That(BoardReading.Of(Board.Layout().ToJson(), one)!.Select(region => (region.Word, region.Team)))
            .IsEquivalentTo(Regions().Select(region => (region.Word, region.Team)));
    }

    [Test]
    public async Task A_front_line_and_a_crossing_are_land_beside_the_zone_and_the_teams_share_the_crossing_number()
    {
        var regions = Regions();
        foreach (var word in new[] { BoardRegions.FrontLine, BoardRegions.Crossing })
        {
            var red = regions.Single(region => region.Word == word && region.Team == "red");
            await Assert.That(red.Columns).IsEqualTo(Columns.Of(new ColumnRect(-5, 10, 5, 11)));
            await Assert.That(red.Edges).IsEquivalentTo(Enumerable.Range(-5, 10).Select(x => new BlockEdge(new Column(x, 10), new Column(x, 9))));
        }
        await Assert.That(regions.Where(region => region.Word == BoardRegions.Crossing).Select(region => region.Number)).IsEquivalentTo([1, 1]);
        await Assert.That(regions.Where(region => region.Word == BoardRegions.FrontLine).Select(region => region.Number)).IsEquivalentTo([1, 2]);
    }

    [Test]
    public async Task A_board_read_in_cells_answers_the_same_blocks()
    {
        var intent = PlayIds.Assign(Board.Intent());
        var coarse = BoardReading.Regions(BoardDeriver.Derive(SketchGround.Of(Board.Layout().ToJson(), intent, 2)!), intent);
        var red = coarse.Single(region => region is { Word: BoardRegions.Lane, Team: "red" } && region.Columns.Bounds.MinX > 0);

        await Assert.That(red.Columns).IsEqualTo(Columns.Of(new ColumnRect(30, 20, 40, 30)));
        await Assert.That(red.Edges).IsEquivalentTo(Enumerable.Range(20, 10).Select(z => new BlockEdge(new Column(39, z), new Column(40, z))));
    }

    [Test]
    public async Task A_cell_a_wool_room_covers_half_of_is_no_room_in_cells()
    {
        var stated = PlayIds.Assign(Board.Intent());
        var intent = stated with
        {
            Wools = [.. stated.Wools!.Select(wool => wool is { Stamp.Image: 0, Color: "pink" } ? wool with { Protection = [new Rectangle(39, 20, 50, 30)] } : wool)],
        };
        var coarse = BoardReading.Regions(BoardDeriver.Derive(SketchGround.Of(Board.Layout().ToJson(), intent, 2)!), intent);

        await Assert.That(coarse.Single(region => region is { Word: BoardRegions.Lane, Team: "red" } && region.Columns.Bounds.MinX > 0).Columns)
            .IsEqualTo(Columns.Of(new ColumnRect(30, 20, 40, 30)));
    }

    [Test]
    public async Task A_wool_room_that_is_most_of_no_cell_has_no_lane_in_cells()
    {
        var stated = PlayIds.Assign(Board.Intent());
        var intent = stated with
        {
            Wools = [.. stated.Wools!.Select(wool => wool is { Stamp.Image: 0, Color: "pink" } ? wool with { Protection = [new Rectangle(43, 23, 45, 25)] } : wool)],
        };
        var coarse = BoardReading.Regions(BoardDeriver.Derive(SketchGround.Of(Board.Layout().ToJson(), intent, 4)!), intent);

        await Assert.That(coarse.Any(region => region.Word == BoardRegions.Lane && region.Team == "red" && region.Columns.Bounds.MinX > 0)).IsFalse();
        await Assert.That(coarse.Any(region => region.Word == BoardRegions.Lane)).IsTrue();
    }

    [Test]
    public async Task A_region_word_names_each_region_as_a_subject_and_the_count_is_read_on_the_map_or_for_each_team()
    {
        var space = Space(Regions());
        IReadOnlyList<Reading>? Read(string found, Other word, Space of) =>
            MeasureCatalogue.Row(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, found))!.Read!(of, Subject.Map, word, 0)?.ToList();

        await Assert.That(space.Named(Subject.Region(BoardRegions.FrontLine)).Select(subject => subject.ToString())).IsEquivalentTo(["front line 1 of red", "front line 2 of blue"]);
        await Assert.That(Read(MeasuredPlaces.Regions, BoardRegions.Crossing, space)!.Single().Value).IsEqualTo(1);
        await Assert.That(Read(MeasuredPlaces.Regions, new(BoardRegions.SteppingStone, Whose.Shared), space)!.Single().Value).IsEqualTo(1);
        await Assert.That(Read(MeasuredPlaces.Regions, new(BoardRegions.Lane, Whose.Each), space)!.Select(reading => $"{reading.Subject} {reading.Value}"))
            .IsEquivalentTo(["lane of red 2", "lane of blue 2"]);
        await Assert.That(Read(MeasuredPlaces.Teams, BoardRegions.Lane, space)!.Single().Value).IsEqualTo(2);
        await Assert.That(Read(MeasuredPlaces.Regions, BoardRegions.Hole, Space(null))).IsNull();
    }

    // A block of land two ways lead to, the room in it; the entry of the enclosure faces the western way.
    private static string Enclosed(string operation) => $$"""
    { "setup": { "mirror_mode": "none" }, "layers": [{ "id": "ground", "base_y": 0, "layout": { "groups": [], "shapes": [
      { "id": "hub", "type": "polygon", "operation": "add", "floor": 0, "height": 12, "vertices": [[0, 0], [50, 0], [50, 90], [0, 90]] },
      { "id": "west", "type": "polygon", "operation": "add", "floor": 0, "height": 12, "vertices": [[50, 20], [60, 20], [60, 30], [50, 30]] },
      { "id": "block", "type": "polygon", "operation": "add", "floor": 0, "height": 12, "vertices": [[60, 0], [100, 0], [100, 50], [60, 50]] },
      { "id": "south", "type": "polygon", "operation": "add", "floor": 0, "height": 12, "vertices": [[75, 50], [85, 50], [85, 90], [50, 90], [50, 80], [75, 80]] },
      { "id": "hall", "type": "polygon", "operation": "{{operation}}", "floor": 0, "height": 8, "vertices": [[68, 10], [92, 10], [92, 40], [68, 40]],
        "entries": [{ "edge": 3, "width": 5 }] }] } }] }
    """;

    [Test]
    public async Task The_wall_of_an_enclosure_closes_every_way_to_the_room_but_its_entry()
    {
        var south = Columns.Of(new ColumnRect(75, 50, 85, 90));
        var entry = Columns.Of(new ColumnRect(60, 20, 68, 30));
        Columns[] Lanes(string operation, string? layer) =>
            [.. BoardReading.Of(Enclosed(operation), PlayIds.Assign(new MapIntent
            {
                Spawns = [new SpawnIntent { Team = "red", Point = new Pt(5, 12, 85), Protection = [new Rectangle(2, 82, 8, 88)] }],
                Wools = [new WoolIntent { Owner = "red", Color = "blue", Spawn = new Pt(80, 8, 25), Layer = layer, Protection = [new Rectangle(75, 20, 85, 30)] }],
                Build = new BuildIntent { Areas = [new Rectangle(0, -10, 50, 0)] },
            }))!.Where(region => region.Word == BoardRegions.Lane).Select(region => region.Columns)];

        await Assert.That(Lanes("add", null).Any(lane => lane.Overlaps(south))).IsTrue();
        var enclosed = Lanes("enclose", PgmStudio.Build.Lay.Enclosure.PartsLayerOf("hall")).Single();
        await Assert.That(enclosed.Overlaps(south)).IsFalse();
        await Assert.That(enclosed.Overlaps(entry)).IsTrue();
    }
}
