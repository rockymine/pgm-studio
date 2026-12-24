using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class LossCriteriaTests
{
    [Test]
    [Arguments(0, 0, "tree keeps its foot")]
    [Arguments(3, 3, "tree keeps its trunk")]
    [Arguments(5, 7, "")]
    [Arguments(5, 8, "tree keeps its crown")]
    [Arguments(0, 9, "tree keeps its crown,tree keeps its foot,tree keeps its trunk")]
    public async Task A_tree_is_judged_by_the_part_it_lost_blocks_of(int floor, int top, string broken)
    {
        var tree = new PieceId(PieceKinds.Tree, "oak", 0);
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 0, tree, StampParts.Foot);
        record.Lay(0, 0, 1, 3, tree, StampParts.Trunk);
        record.Lay(0, 0, 4, 9, tree, StampParts.Crown);
        record.Lay(0, 0, floor, top, new PieceId(PieceKinds.House, "mill", 0));

        var faults = Failing.Of(new Space(record), LossCriteria.All);

        await Assert.That(string.Join(",", faults.Select(fault => fault.Criterion.Name).Order())).IsEqualTo(broken);
        await Assert.That(faults.All(fault => fault.Subject.Piece == tree)).IsTrue();
    }

    [Test]
    [Arguments(PieceKinds.Shape, "trunk over the ground", 2.0)]
    [Arguments(PieceKinds.House, "tree keeps its trunk", 0.667)]
    public async Task A_trunk_block_is_counted_by_whether_ground_or_another_piece_took_it(string by, string broken, double measured)
    {
        var record = new WorldProvenance();
        record.Lay(0, 0, 1, 3, new PieceId(PieceKinds.Tree, "oak", 0), StampParts.Trunk);
        record.Lay(0, 0, 1, 2, new PieceId(by, "taker", 0));

        var fault = Failing.Of(new Space(record), LossCriteria.All).Single();

        await Assert.That((fault.Criterion.Name, fault.Measured)).IsEqualTo((broken, (double?)measured));
    }

    [Test]
    [Arguments(7, 9, "")]
    [Arguments(6, 9, "prop keeps its blocks")]
    public async Task A_boulder_that_lost_over_a_third_of_its_blocks_is_complained_about(int floor, int top, string broken)
    {
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 9, new PieceId(PieceKinds.Boulder, "rock", 0));
        record.Lay(0, 0, floor, top, new PieceId(PieceKinds.House, "mill", 0));

        await Assert.That(string.Join(",", Failing.Of(new Space(record), LossCriteria.All).Select(fault => fault.Criterion.Name))).IsEqualTo(broken);
    }

    [Test]
    [Arguments(PieceKinds.House, "prop keeps its blocks")]
    [Arguments(PieceKinds.WoolRoom, "")]
    public async Task A_house_that_lost_half_its_blocks_is_complained_about_and_a_wool_room_is_not(string stated, string broken)
    {
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 9, new PieceId(stated, "mill", 0));
        record.Lay(0, 0, 5, 9, new PieceId(PieceKinds.Boulder, "rock", 0));

        await Assert.That(string.Join(",", Failing.Of(new Space(record), LossCriteria.All).Select(fault => fault.Criterion.Name))).IsEqualTo(broken);
    }

    [Test]
    [Arguments(PieceKinds.Tree, false, 1)]
    [Arguments(PieceKinds.Object, true, 0)]
    [Arguments(PieceKinds.Chest, false, 0)]
    public async Task A_block_in_a_cell_a_house_keeps_clear_is_foreign_unless_its_piece_belongs_to_the_house(string kind, bool belongs, int faults)
    {
        var (house, guest) = (new PieceId(PieceKinds.House, "mill", 0), new PieceId(kind, "guest", 0));
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 0, house, $"{StampParts.House}/{StampParts.Floor}");
        record.Clear([(0, 0)], 1, 3, house, $"{StampParts.House}/{StampParts.Inside}");
        record.List(new Piece(guest, new Placement(default, Height.OnGround), belongs ? house : null));
        record.Lay(0, 0, 2, 2, guest);

        await Assert.That(Failing.Of(new Space(record), [LossCriteria.InsideKeptClear]).Count()).IsEqualTo(faults);
    }
}
