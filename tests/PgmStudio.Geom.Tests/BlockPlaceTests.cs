namespace PgmStudio.Geom.Tests;

public sealed class BlockPlaceTests
{
    [Test]
    public async Task A_place_names_its_column_and_reads_as_its_three_coordinates()
    {
        BlockPlace place = (4, 60, -7);

        await Assert.That(place.Column).IsEqualTo(new Column(4, -7));
        await Assert.That($"{place}").IsEqualTo("(4, 60, -7)");
    }

    [Test]
    public async Task A_volume_counts_its_blocks_in_the_order_it_lists_them()
    {
        var box = new BlockCuboid(-2, 5, 3, 1, 9, 5);
        var blocks = box.Blocks().ToList();
        await Assert.That(blocks.Select(box.IndexOf)).IsEquivalentTo(Enumerable.Range(0, box.Size.Volume), TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(Enumerable.Range(0, box.Size.Volume).Select(box.At)).IsEquivalentTo(blocks, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
