using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The redstone lines a wool room is given: along the edge of its region, where ground lies outside it.</summary>
public sealed class WoolLinesTests
{
    private static readonly ColumnRect Room = new(20, 20, 30, 28);
    private static readonly Columns Region = Columns.Of(Room);

    [Test]
    public async Task Each_side_with_ground_outside_has_one_row_and_a_side_on_the_void_none()
    {
        await Assert.That(WoolLines.Along(Region, Region, Columns.Empty)).IsEmpty();
        await Assert.That(WoolLines.Along(Region, Region, Columns.Of(Room.Strip(Side.North, 4)))).IsEquivalentTo([new ColumnRect(20, 20, 30, 21)]);

        var three = Columns.Of([Room.Strip(Side.North, 4), Room.Strip(Side.East, 4), Room.Strip(Side.South, 4)]);
        await Assert.That(WoolLines.Along(Region, Region, three))
            .IsEquivalentTo([new ColumnRect(20, 20, 30, 21), new ColumnRect(29, 20, 30, 28), new ColumnRect(20, 27, 30, 28)]);
    }

    [Test]
    public async Task A_row_is_as_long_as_the_ground_beside_it_and_a_gap_parts_it()
    {
        var ground = Columns.Of([new ColumnRect(22, 10, 24, 20), new ColumnRect(27, 10, 28, 20)]);
        await Assert.That(WoolLines.Along(Region, Region, ground)).IsEquivalentTo([new ColumnRect(22, 20, 24, 21), new ColumnRect(27, 20, 28, 21)]);
    }

    [Test]
    public async Task A_house_on_the_edge_ends_the_row()
    {
        var house = Columns.Of(new ColumnRect(23, 20, 27, 26));
        await Assert.That(WoolLines.Along(Region, Region.Except(house), Columns.Of(Room.Strip(Side.North, 1)))).IsEquivalentTo([new ColumnRect(20, 20, 23, 21), new ColumnRect(27, 20, 30, 21)]);
    }

    [Test]
    public async Task Rings_that_touch_are_one_region_with_no_row_between_them()
    {
        var region = Columns.Of([Room, new ColumnRect(30, 20, 36, 24)]);
        var rows = WoolLines.Along(region, region, Columns.Of(new ColumnRect(0, 0, 60, 60)));
        await Assert.That(rows).IsEquivalentTo([
            new ColumnRect(20, 20, 36, 21), new ColumnRect(35, 20, 36, 24), new ColumnRect(30, 23, 36, 24),
            new ColumnRect(29, 24, 30, 28), new ColumnRect(20, 27, 30, 28), new ColumnRect(20, 20, 21, 28)]);
    }

    [Test]
    public async Task Each_image_of_a_room_has_the_same_lines_under_the_same_numbers()
    {
        var land = Room.Cells().Concat(new ColumnRect(18, 18, 32, 20).Cells()).Concat(new ColumnRect(30, 20, 32, 28).Cells());
        foreach (var fold in new[] { new Fold(FoldMode.Rot180, 0, 0), new Fold(FoldMode.MirrorX, 0, 0) })
        {
            var ground = Of(land.SelectMany(cell => fold.Images(default).Select(image => image.ToMap(cell))));
            var lines = Lines(Board() with { Symmetry = fold }, ground);
            await Assert.That(lines.Count).IsEqualTo(4);
            foreach (var line in lines.Where(line => line.Id.Image == 0))
                await Assert.That(lines.Single(image => image.Id == line.Id with { Image = 1 }).Row).IsEqualTo(fold.Images(default).ElementAt(1).ToMap(line.Row));
        }
    }

    [Test]
    public async Task A_block_of_a_build_area_is_ground()
    {
        var built = Board() with { Build = new BuildIntent { Areas = [new Rectangle(10, 22, 20, 25)] } };
        await Assert.That(Lines(built, Of(Room.Cells())).Select(line => line.Row)).IsEquivalentTo([new ColumnRect(20, 22, 21, 25)]);
    }

    [Test]
    public async Task A_block_of_the_region_over_the_void_has_no_line()
    {
        var built = Board() with { Build = new BuildIntent { Areas = [new Rectangle(10, 20, 20, 28)] } };
        await Assert.That(Lines(built, Of([]))).IsEmpty();
        await Assert.That(Lines(built, Of(new ColumnRect(20, 20, 30, 23).Cells())).Select(line => line.Row)).IsEquivalentTo([new ColumnRect(20, 20, 21, 23)]);
    }

    [Test]
    public async Task A_room_that_states_a_line_or_switches_its_own_off_is_given_none()
    {
        var land = Of(Room.Grown(Side.North, 2).Cells());
        MapIntent Stating(RedstoneLine line) => Board() with { Structures = new StructureIntent { RedstoneLines = [line] } };

        await Assert.That(Lines(Board(), land).Count).IsEqualTo(1);
        await Assert.That(Lines(Stating(new RedstoneLine(22, 20, 25, 20)), land)).IsEmpty();
        await Assert.That(Lines(Stating(new RedstoneLine(22, 19, 25, 19)), land)).IsEmpty();
        await Assert.That(Lines(Stating(new RedstoneLine(50, 20, 55, 20)), land).Count).IsEqualTo(1);
        await Assert.That(Lines(Board([StampSwitches.Line]), land)).IsEmpty();
    }

    [Test]
    public async Task The_edge_of_a_room_is_every_row_with_ground_outside_whether_it_is_lined_or_not()
    {
        var land = Of(new ColumnRect(18, 18, 32, 28).Cells());
        var rows = Columns.Of([new ColumnRect(20, 20, 30, 21), new ColumnRect(20, 20, 21, 28), new ColumnRect(29, 20, 30, 28)]);

        await Assert.That(WoolLines.Edge(Board([StampSwitches.Line]), land)).IsEqualTo(rows);
        await Assert.That(WoolLines.Edge(Board(), Of(Room.Cells()))).IsEmpty();
    }

    [Test]
    public async Task A_room_in_a_hall_asks_the_floor_of_the_hall_and_not_the_land_over_it()
    {
        var none = new HashSet<Column>();
        var floor = new ColumnRect(20, 12, 30, 28).Cells().ToDictionary(cell => cell, _ => 5);
        var hall = new Enclosure("hall", SketchLayer.GroundId, ["hall"], 1, 12, 2, floor, none, none, none, none, []);
        var under = Of(new ColumnRect(0, 0, 50, 50).Cells()) with { Enclosures = [hall] };
        var board = Board() with { Wools = [.. Board().Wools!.Select(wool => wool with { Layer = hall.PartsLayer })] };

        await Assert.That(Lines(board, under).Select(line => line.Row)).IsEquivalentTo([new ColumnRect(20, 20, 30, 21)]);
    }

    private static MapIntent Board(string[]? off = null) => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Wools = [new WoolIntent { Id = "w", Owner = "red", Spawn = new Pt(25, 5, 24), Protection = [new Rectangle(20, 20, 30, 28)], StampsOff = off }],
    };

    private static BuildGround Of(IEnumerable<Column> land) => BuildGround.Of([.. land.Select(cell => new ColumnSegment(cell.X, cell.Z, 0, 5, SketchLayer.GroundId))]);

    private static List<WoolLine> Lines(MapIntent intent, BuildGround ground) => [.. WoolLines.Of(PieceReader.Read(intent, BuildOptions.OfSketch("{}"), ground))];
}
