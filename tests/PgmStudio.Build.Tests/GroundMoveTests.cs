using PgmStudio.Build.Lay;
using PgmStudio.Build.Sketch;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The names a build is cut after a move of its ground by.</summary>
public sealed class GroundMoveTests
{
    [Test]
    public async Task A_name_stated_again_takes_its_count_and_every_name_is_its_own()
    {
        var names = GroundMove.Counted(["fix:single blocks", "fix:contours", "fix:single blocks", "fix:single blocks"]);
        await Assert.That(names).IsEquivalentTo(["fix:single blocks", "fix:contours", "fix:single blocks #2", "fix:single blocks #3"]);
    }

    [Test]
    public async Task A_move_is_named_by_its_piece_and_part_or_by_its_pass()
    {
        await Assert.That(new GroundMove(GroundKinds.Place, new PieceId(PieceKinds.Shape, "wall", 0)).Name).IsEqualTo("shape:wall");
        await Assert.That(new GroundMove(GroundKinds.Enclosure, new PieceId(PieceKinds.Shape, "hall", 0), "roof").Name).IsEqualTo("shape:hall roof");
        await Assert.That(new GroundMove(GroundKinds.Shapes).Name).IsEqualTo("shapes");
    }
}
