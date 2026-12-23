using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>A wool monument is judged against the ground of its own column, and not before the world is built.</summary>
public sealed class GoalGroundCriteriaTests
{
    private static readonly PieceId Monument = new(PieceKinds.WoolMonument, "red:0", 0);

    // Ground 0..9 over the columns -10..10, the monument's pedestal at course 14.
    private static List<Judgement> Judge(Column seat, bool built = true)
    {
        var record = new WorldProvenance();
        record.LayRect(-10, -10, 10, 10, 0, 9);
        record.Lay([seat], 14, 14, Monument, StampParts.Pedestal);
        return [.. CriteriaCatalogue.Judge(new Space(record, built ? new VoxelWorld() : null), GoalGroundCriteria.WoolMonumentOverGround)];
    }

    [Test]
    public async Task A_monument_with_no_ground_in_its_column_is_refused_by_its_own_name()
    {
        var judged = Judge((11, 0)).Single();
        await Assert.That((judged.Met, judged.Subject.Piece, judged.Where[0])).IsEqualTo((false, (PieceId?)Monument, new BlockPlace(11, 14, 0)));
        await Assert.That(judged.Raised().Refuses).IsTrue();
    }

    [Test]
    public async Task A_monument_over_ground_stands_however_far_the_ground_lies_under_it() =>
        await Assert.That(Judge((10, 0)).Single().Met).IsTrue();

    [Test]
    public async Task No_monument_is_judged_before_the_world_is_built() => await Assert.That(Judge((11, 0), built: false)).IsEmpty();
}
