using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class LookoutTests
{
    [Test]
    public async Task A_room_is_looked_for_from_its_pad_up_and_as_a_whole_where_it_has_none()
    {
        var padded = new PieceId(PieceKinds.WoolRoom, "padded", 0);
        var bare = new PieceId(PieceKinds.WoolRoom, "bare", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 5, 20, padded);
        record.LayPad(padded, 2, 2, 2, 2, 10);
        record.LayRect(10, 0, 12, 2, 5, 20, bare);

        await Assert.That(Lookout.Box(record, padded.For(PieceKinds.House))).IsEqualTo(BlockCuboid.FromLast(0, 10, 0, 4, 10 + Lookout.RoomCourses - 1, 4));
        await Assert.That(Lookout.Box(record, bare.For(PieceKinds.House))).IsEqualTo(BlockCuboid.FromLast(10, 5, 0, 12, 20, 2));
    }

    [Test]
    public async Task A_region_is_no_box_to_look_for()
        => await Assert.That(Lookout.Box(new WorldProvenance(), Subject.Region(PlayRegions.Goal))).IsNull();
}
