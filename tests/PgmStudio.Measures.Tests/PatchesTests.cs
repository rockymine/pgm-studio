using PgmStudio.Geom;

namespace PgmStudio.Measures.Tests;

public sealed class PatchesTests
{
    [Test]
    public async Task The_largest_patches_come_first_each_with_its_box_and_a_column_inside_its_widest_part()
    {
        var bent = Columns.Of([ColumnRect.FromSize(0, 0, 30, 1), ColumnRect.FromSize(0, 0, 5, 5)]);
        await Assert.That(WayGround.Patches(bent)).IsEqualTo("all in one patch, widest round (2, 2)");

        var two = bent.Union(Columns.Of([ColumnRect.FromSize(40, 0, 1, 1)]));
        await Assert.That(WayGround.Patches(two))
            .IsEqualTo("the largest of 2 patches: 50 columns from (0, 0) to (29, 4), widest round (2, 2); 1 column from (40, 0) to (40, 0), widest round (40, 0)");
    }
}
