using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class LookoutTests
{
    [Test]
    [Arguments(PieceKinds.WoolRoom)]
    [Arguments(PieceKinds.Destroyable)]
    public async Task A_whole_piece_is_looked_for_from_its_pad_up_and_as_a_whole_where_it_has_none(string kind)
    {
        var padded = new PieceId(kind, "padded", 0);
        var bare = new PieceId(kind, "bare", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 5, 20, padded);
        record.LayRect(2, 2, 2, 2, 10, 10, padded, StampParts.Pad);
        record.LayRect(10, 0, 12, 2, 5, 20, bare);

        await Assert.That(Lookout.Box(record, padded)).IsEqualTo(BlockCuboid.FromLast(0, 10, 0, 4, 10 + Lookout.RoomCourses - 1, 4));
        await Assert.That(Lookout.Box(record, new Subject(padded, StampParts.Pad))).IsEqualTo(BlockCuboid.FromLast(2, 10, 2, 2, 10, 2));
        await Assert.That(Lookout.Box(record, bare)).IsEqualTo(BlockCuboid.FromLast(10, 5, 0, 12, 20, 2));
    }

    [Test]
    public async Task A_region_is_no_box_to_look_for()
        => await Assert.That(Lookout.Box(new WorldProvenance(), Subject.Region(PlayRegions.Goal))).IsNull();
}
