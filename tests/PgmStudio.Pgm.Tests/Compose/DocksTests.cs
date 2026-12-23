using PgmStudio.Geom;
using PgmStudio.Build.Composition;
using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Criteria;

namespace PgmStudio.Pgm.Tests.Compose;

/// <summary>Which sides of a wool may lie against its hub.</summary>
public sealed class DocksTests
{
    private static string[] Broken(CompoundForm form, int width, int depth, Side side, bool woolAtEnd = false) =>
        [.. Docks.Check(ShapeEmitter.Emit(form, width, depth, laneWidth: 2, woolAtEnd: woolAtEnd), ColumnRect.FromSize(0, 0, width, depth), side)
            .Select(finding => finding.Message.Split(' ')[0]).Distinct().Order()];

    [Test]
    [Arguments(CompoundForm.I, 6, 12, Side.North, Side.South, false)]
    [Arguments(CompoundForm.U, 6, 6, Side.South, Side.North, false)]
    [Arguments(CompoundForm.Clamp, 6, 6, Side.South, Side.North, false)]
    [Arguments(CompoundForm.Clamp, 6, 6, Side.South, Side.North, true)]
    [Arguments(CompoundForm.Scythe, 8, 6, Side.West, Side.North, false)]
    public async Task A_wool_docks_by_its_entry_and_never_by_its_room(CompoundForm form, int width, int depth, Side entry, Side room, bool woolAtEnd)
    {
        await Assert.That(Broken(form, width, depth, entry, woolAtEnd)).IsEmpty();
        await Assert.That(Broken(form, width, depth, room, woolAtEnd)).Contains(DockCriteria.RoomOffTheHub.Name);
    }

    [Test]
    public async Task A_side_with_neither_entry_nor_room_lacks_the_entry_alone() =>
        await Assert.That(Broken(CompoundForm.Scythe, 8, 6, Side.South)).IsEquivalentTo([DockCriteria.EntryAtTheHub.Name]);
}
