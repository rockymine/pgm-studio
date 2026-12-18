using PgmStudio.Build.Measures;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

public sealed class DistanceTests
{
    private static readonly StampId Marker = new("marker", "red", 0);
    private static readonly StampId Tree = new("tree", "oak", 0);

    // Flat ground 0..9 over a 21 by 21 board.
    private static WorldProvenance Board()
    {
        var record = new WorldProvenance();
        record.ClaimRect(-10, -10, 10, 10, 0, 9);
        return record;
    }

    [Test]
    public async Task A_marker_with_air_all_around_has_nothing_within_one_step()
    {
        var record = Board();
        record.ClaimRect(0, 0, 2, 2, 30, 32, Marker);

        await Assert.That(Distance.ToNearest(record, Marker, 1)).IsNull();
        await Assert.That(Distance.ToNearest(record, Marker, 30)).IsEqualTo(21);
    }

    [Test]
    public async Task A_tree_crown_meeting_a_marker_at_its_corner_is_one_step_away_and_shares_no_face()
    {
        var record = Board();
        record.ClaimRect(0, 0, 2, 2, 30, 32, Marker);
        record.Claim(3, 3, 10, 33, Tree);

        await Assert.That(Distance.ToNearest(record, Marker, 1)).IsEqualTo(1);
        var relation = Distance.Between(record, Marker, Tree);
        await Assert.That((relation.Reach, relation.TouchesOnlyAtCorners)).IsEqualTo((1, true));
    }

    [Test]
    public async Task A_thing_standing_on_the_ground_shares_its_foot_with_it()
    {
        var record = Board();
        record.ClaimRect(0, 0, 2, 2, 10, 12, Marker);

        await Assert.That(Distance.Between(record, Marker, RecordFixtures.Ground).Faces).IsEqualTo(9);
        await Assert.That(Distance.ToNearest(record, Marker, 1)).IsEqualTo(1);
    }
}
