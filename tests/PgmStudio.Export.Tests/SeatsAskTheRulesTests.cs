using PgmStudio.Build;
using PgmStudio.Build.Houses;
using PgmStudio.Intent;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>The seats read and the judge the build asks, on one flat board of courses 0 to 9.</summary>
public sealed class SeatsAskTheRulesTests
{
    private const int Size = 40;

    private static Space Board()
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, Size - 1, Size - 1, 0, 9);
        record.Road(new PieceId(PieceKinds.Path, "lane", 0), [.. Enumerable.Range(0, Size).Select(x => (x, 30))], 9);
        record.LayRect(4, 4, 7, 7, 8, 9, new PieceId(PieceKinds.Fluid, "pond", 0));
        record.LayRect(20, 4, 22, 6, 10, 12, new PieceId(PieceKinds.Object, "cart", 0));
        record.LayRect(4, 18, 9, 18, 14, 15, new PieceId(PieceKinds.Object, "beam", 0));
        record.Lay([(37, 37)], 10, 10, new PieceId(PieceKinds.Chest, "adrift", 0));
        var surface = ColumnRect.FromLast(0, 0, Size - 1, Size - 1).Cells().ToDictionary(cell => cell, _ => 10);
        foreach (var cell in ColumnRect.FromLast(37, 35, Size - 1, Size - 1).Cells()) surface.Remove(cell);
        var regions = PlayRegions.All.ToDictionary(word => word, _ => Columns.Empty);
        regions[PlayRegions.SpawnGround] = Columns.Of([new Column(33, 8)]);
        regions[PlayRegions.Goal] = Columns.Of([new Column(33, 22)]);
        regions[PlayRegions.GoalMarker] = regions[PlayRegions.Goal];
        return new Space(record, Surface: surface, Regions: regions);
    }

    private static bool Judged(Space space, string kind, int height, Column at) => kind != PieceKinds.House
        ? Stopped(space, kind, height, [at], null)
        : Stopped(space, kind, height, [at], PropCriteria.OfHouseWalls) || Stopped(space, kind, height, [.. ColumnRect.FromSize(at.X - 1, at.Z - 1, 3, 3).Cells()], PropCriteria.OfHouseEaves);

    private static bool Stopped(Space space, string kind, int height, IReadOnlyList<Column> foot, IReadOnlyList<Criterion>? among)
    {
        var id = new PieceId(kind, "asked", 0);
        var piece = new Piece(id, new Placement(new Frame((foot[0].X, foot[0].Z)), Height.OnGround, Writes.Yield));
        var step = Commit.Step(space.Record, BuildOperations.Place, id,
            [(StampParts.Foot, [.. foot.SelectMany(at => Enumerable.Range(10, height).Select(y => new LaidBlock(at.X, y, at.Z, 1, 0)))])]);
        return Asking.Stops(space, [(piece, step)], [], among) is not null;
    }

    [Test]
    [Arguments(PieceKinds.Tree)]
    [Arguments(PieceKinds.Boulder)]
    [Arguments(PieceKinds.Object)]
    [Arguments(PieceKinds.Chest)]
    [Arguments(PieceKinds.House)]
    public async Task The_seats_read_and_the_build_say_the_same_at_every_column(string kind)
    {
        var space = Board();
        var disagreed = new List<string>();
        foreach (var height in new[] { 1, 6 })
        {
            var seats = Seats(space, kind, height);
            foreach (var cell in space.Surface!.Keys.OrderBy(cell => cell))
                if (Judged(space, kind, height, cell) == (seats[cell.Z][cell.X] == '1')) disagreed.Add($"{height}:({cell.X},{cell.Z}) read {seats[cell.Z][cell.X]}");
        }
        await Assert.That($"{disagreed.Count}: {string.Join("; ", disagreed.Take(12))}").IsEqualTo("0: ");
    }

    [Test]
    public async Task A_house_over_a_step_is_read_as_the_build_asks_it_from_its_lowest_ground_and_its_real_height()
    {
        var style = new HouseStyle();
        var rise = ClaimRaster.RiseOf(style, 5, 5);
        var space = Terrace(rise);
        var grid = ClaimRaster.Read([], space.Surface!, (_, _) => null, (_, _) => false);
        var seats = ClaimRaster.Seat(grid, space, PieceKinds.House, 5, 5, rise, new ClaimRaster.Level(space.Surface!, style)).Rows;
        var disagreed = new List<string>();
        foreach (var corner in new Column[] { (2, 5), (30, 2), (30, 15) })
        {
            var walls = ColumnRect.FromSize(corner.X, corner.Z, 5, 5);
            var refused = Stopped(space, PieceKinds.House, rise, [.. walls.Cells()], PropCriteria.OfHouseWalls)
                || Stopped(space, PieceKinds.House, rise, [.. HouseStamper.StampedCells(walls, style).Cells()], PropCriteria.OfHouseEaves);
            if (refused == (seats[corner.Z][corner.X] == '1')) disagreed.Add($"({corner.X},{corner.Z}) read {seats[corner.Z][corner.X]}");
        }
        await Assert.That(string.Join("; ", disagreed)).IsEqualTo("");
    }

    /// <summary>Ground at course 9 up to z 19 and a terrace four higher from z 20. One chest hangs over the low ground
    /// at the top course a house there reaches, one over the terrace a course above it.</summary>
    private static Space Terrace(int rise)
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, Size - 1, 19, 0, 9);
        record.LayRect(0, 20, Size - 1, Size - 1, 0, 13);
        record.Lay([(32, 7)], 10 + rise - 1, 10 + rise - 1, new PieceId(PieceKinds.Chest, "within", 0));
        record.Lay([(32, 20)], 10 + rise, 10 + rise, new PieceId(PieceKinds.Chest, "above", 0));
        var surface = ColumnRect.FromLast(0, 0, Size - 1, Size - 1).Cells().ToDictionary(cell => cell, cell => cell.Z < 20 ? 10 : 14);
        return new Space(record, Surface: surface, Regions: PlayRegions.All.ToDictionary(word => word, _ => Columns.Empty));
    }

    private static IReadOnlyList<string> Seats(Space space, string kind, int height)
    {
        var grid = ClaimRaster.Read([], space.Surface!, (_, _) => null, (_, _) => false);
        return ClaimRaster.Seat(grid, space, kind, 1, 1, height).Rows;
    }
}
