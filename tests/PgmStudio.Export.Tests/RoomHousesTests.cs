using PgmStudio.Build.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>
/// The wings a room's house is stamped from: the resolved frame first, then the joined wings, max-inclusive. A
/// joined wing off the room's region, or one overlapping the room, leaves the room standing alone with a
/// complaint naming the room.
/// </summary>
public sealed class RoomHousesTests
{
    private static readonly RoomFrame Frame =
        RoomFrames.Resolve(new ColumnRect(0, 0, 14, 10), new ColumnRect(1, 1, 7, 9), shellBound: true, 4, 4, [new AskedDoor(Side.North)], spawn: true, out _)!;

    private static RoomHouse House(params Rectangle[] wings) =>
        new() { Wings = [.. wings.SelectMany(wing => RoomHouse.Over(wing).Wings)] };

    [Test]
    public async Task A_joined_wing_follows_the_frame()
    {
        var (wings, raised) = RoomHouses.Of(House(new Rectangle(1, 1, 7, 9), new Rectangle(7, 3, 13, 7)), Frame, [new Rectangle(0, 0, 14, 10)], "spawn-red");

        await Assert.That(raised).IsEmpty();
        await Assert.That(wings.Select(wing => (wing.MinX, wing.MinZ, wing.MaxX, wing.MaxZ)))
            .IsEquivalentTo(new[] { (Frame.MinX, Frame.MinZ, Frame.MaxX - 1, Frame.MaxZ - 1), (7, 3, 12, 6) });
    }

    [Test]
    public async Task A_house_of_one_wing_stamps_the_frame_alone()
    {
        var (wings, raised) = RoomHouses.Of(House(new Rectangle(1, 1, 7, 9)), Frame, [new Rectangle(0, 0, 14, 10)], "spawn-red");

        await Assert.That(wings).IsEmpty();
        await Assert.That(raised).IsEmpty();
    }

    [Test]
    public async Task A_wing_off_the_region_leaves_the_room_alone_and_says_so()
    {
        var (wings, raised) = RoomHouses.Of(House(new Rectangle(1, 1, 7, 9), new Rectangle(7, 3, 15, 7)), Frame, [new Rectangle(0, 0, 14, 10)], "spawn-red");

        await Assert.That(wings).IsEmpty();
        await Assert.That(raised.Single().Rule).IsEqualTo(RoomFrameRules.FootprintOffPiece);
        await Assert.That(raised.Single().Subjects!).IsEquivalentTo(new[] { "spawn-red" });
    }

    [Test]
    public async Task A_wing_overlapping_the_room_is_raised_with_a_complaint()
    {
        var (wings, raised) = RoomHouses.Of(House(new Rectangle(1, 1, 7, 9), new Rectangle(5, 3, 13, 7)), Frame, [new Rectangle(0, 0, 14, 10)], "spawn-red");

        await Assert.That(wings).IsNotEmpty();
        await Assert.That(raised.Select(finding => (finding.Rule, finding.Refuses))).IsEquivalentTo([(WingJointRules.Overlapping, false)]);
    }
}
