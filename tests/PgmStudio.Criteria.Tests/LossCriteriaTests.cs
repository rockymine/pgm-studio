using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class LossCriteriaTests
{
    [Test]
    [Arguments(7, 9, "")]
    [Arguments(6, 9, "prop keeps its blocks")]
    [Arguments(0, 0, "tree keeps its foot")]
    [Arguments(0, 9, "prop keeps its blocks,tree keeps its foot")]
    public async Task A_tree_that_lost_over_a_third_of_its_blocks_or_its_whole_foot_is_complained_about(int floor, int top, string broken)
    {
        var tree = new PieceId(PieceKinds.Tree, "oak", 0);
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 0, tree, StampParts.Foot);
        record.Lay(0, 0, 1, 9, tree);
        record.Lay(0, 0, floor, top, new PieceId(PieceKinds.House, "mill", 0));

        var faults = Failing.Of(new Space(record), LossCriteria.All);

        await Assert.That(string.Join(",", faults.Select(fault => fault.Criterion.Name).Order())).IsEqualTo(broken);
        await Assert.That(faults.All(fault => fault.Subject.Piece == tree)).IsTrue();
    }
}
