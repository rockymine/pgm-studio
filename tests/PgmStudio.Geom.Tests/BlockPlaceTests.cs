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
}
