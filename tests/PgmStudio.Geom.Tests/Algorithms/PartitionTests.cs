using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

public sealed class PartitionTests
{
    [Test]
    public async Task Joined_items_share_a_part_and_parts_are_numbered_by_their_first_item()
    {
        var labels = Partition.Labels(6, [(4, 1), (5, 3), (3, 0)]);
        await Assert.That(labels).IsEquivalentTo(new[] { 0, 1, 2, 0, 1, 0 });
    }

    [Test]
    public async Task Parts_list_their_items_ascending_and_an_unjoined_item_stands_alone()
    {
        var parts = Partition.Of(5, [(3, 1), (1, 0)]);
        await Assert.That(parts.Count).IsEqualTo(3);
        await Assert.That(parts[0]).IsEquivalentTo(new[] { 0, 1, 3 });
        await Assert.That(parts[1]).IsEquivalentTo(new[] { 2 });
        await Assert.That(parts[2]).IsEquivalentTo(new[] { 4 });
    }
}
