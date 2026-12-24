using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

using PgmStudio.Tests;
namespace PgmStudio.Measures.Tests;

public class HeightDifferenceTests
{
    private static WorldProvenance Field(params (PieceId Piece, int X, int Floor, int Top)[] pieces)
    {
        var record = new WorldProvenance();
        for (var x = 0; x < 4; x++) record.Lay(x, 0, 0, 9);
        foreach (var (piece, x, floor, top) in pieces) record.Lay(x, 0, floor, top, piece);
        return record;
    }

    [Test]
    public async Task A_thing_resting_on_the_ground_in_one_column_has_none()
    {
        var tree = new PieceId("tree", "oak", 0);
        var record = Field((tree, 0, 10, 14), (tree, 1, 13, 14));
        await Assert.That(HeightDifference.OfPieces(record)[tree]).IsEqualTo(0);
    }

    [Test]
    public async Task A_cloud_counts_the_air_under_its_lowest_block()
    {
        var cloud = new PieceId("cloud", "puff", 0);
        var record = Field((cloud, 2, 40, 42));
        await Assert.That(HeightDifference.OfPieces(record)[cloud]).IsEqualTo(30);
        await Assert.That(HeightDifference.Floating(record, 1)[(2, 0)]).IsEqualTo(CourseSet.Span(40, 42));
        await Assert.That(HeightDifference.TopOnGround(record, PieceKinds.Snow)(2, 0)?.Piece.OfTheGround).IsTrue();
    }

    /// <summary>Every column has its own height, so reading the column beside the right one changes the answer.</summary>
    [Test]
    [Arguments(1, 0)]
    [Arguments(-1, 0)]
    [Arguments(0, 1)]
    [Arguments(0, -1)]
    public async Task A_line_along_an_axis_is_read_exactly_the_reach_away_on_both_sides(int dx, int dz)
    {
        const int reach = 3;
        static int Top(int x, int z) => 20 + 7 * x + z * z + 2 * z;
        var record = new WorldProvenance();
        for (var x = -4; x <= 4; x++)
            for (var z = -4; z <= 4; z++)
                record.Lay(x, z, 0, 40 + Top(x, z));
        var line = Enumerable.Range(-1, 3).Select(step => new Column(step * dx, step * dz)).ToList();

        var across = HeightDifference.Across(record, line, reach);

        await Assert.That(across[1]).IsEqualTo(Top(-dz * reach, dx * reach) - Top(dz * reach, -dx * reach));
    }

    [Test]
    [Arguments(PieceKinds.Snow, "ground")]
    [Arguments(PieceKinds.Chest, "snow")]
    public async Task The_top_on_the_ground_looks_past_the_kind_its_caller_names(string without, string top)
    {
        var record = Field((new PieceId(PieceKinds.Snow, "alps", 0), 1, 10, 10));
        var found = HeightDifference.TopOnGround(record, without)(1, 0)!.Value.Piece;
        await Assert.That(found.OfTheGround ? "ground" : found.Kind).IsEqualTo(top);
    }

    [Test]
    public async Task A_thing_over_nothing_has_no_height_difference()
    {
        var line = new PieceId("outline", "build", 0);
        var record = new WorldProvenance();
        record.Lay(9, 9, 1, 1, line);
        await Assert.That(HeightDifference.OfPieces(record).ContainsKey(line)).IsFalse();
    }

    [Test]
    public async Task Locally_each_column_counts_its_own_air_and_the_area_takes_the_least()
    {
        var tree = new PieceId("tree", "oak", 0);
        var record = Field((tree, 0, 10, 14), (tree, 1, 13, 14));
        var local = HeightDifference.Local(record, tree);

        await Assert.That((local[(0, 0)], local[(1, 0)])).IsEqualTo((0, 3));
        await Assert.That(HeightDifference.OfPieces(record)[tree]).IsEqualTo(local.Values.Min());
    }
}
