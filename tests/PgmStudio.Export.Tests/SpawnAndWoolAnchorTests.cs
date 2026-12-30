using PgmStudio.World;
using PgmStudio.Build.Builder;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;

using PgmStudio.Geom;
using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

/// <summary>
/// <b>Where a spawn and a wool actually end up.</b> An intent states a Y on both markers, and the world build
/// does not take it as the answer: it resolves both anchors against the terrain it has just laid,
/// <c>FrameFloor</c> over the room's own footprint, the way the destroyable and core anchors resolve.
///
/// <para>The first test shows the resolved Y is <b>derived</b> (it moves when the ground moves); the second
/// shows it is <b>not the stated one</b> (it does not move when only that number does).</para>
/// </summary>
public sealed class SpawnAndWoolAnchorTests
{
    /// <summary>A mirrored CTW board in two heights: red's spawn room at the north west on ground
    /// <paramref name="spawnSurface"/> high, red's wool room at the south east on ground
    /// <paramref name="woolSurface"/> high, and a lane 20 high between them. The rooms sit apart on x, so
    /// neither image lands on the other's ground.</summary>
    internal static TestBoard Rooms(int spawnSurface, int woolSurface) => new TestBoard("mirror_z", name: "")
        .Land(-40, -70, -10, -40, spawnSurface)
        .Land(10, 40, 40, 70, woolSurface)
        .Land(-40, -40, 40, 40, 20)
        .Spawn(new Rectangle(-40, -70, -10, -40), new Pt(-37.5, spawnSurface, -67.5), 0, Side.South)
        .Wool(new Rectangle(10, 40, 40, 70), new Pt(12.5, woolSurface, 42.5), Side.North);

    private static (double Spawn, double Wool) Built(TestBoard board, MapIntent? substitute = null)
    {
        var built = WorldBuilder.Build(board.Layout().ToJson(), substitute ?? board.Intent());
        return (built.Standing.PointOf(built.Intent.Spawns[0]).Y, built.Standing.PointOf(built.Intent.Wools![0]).Y);
    }

    /// <summary>Raise the ground the rooms stand on and both anchors rise with it. This is what makes them
    /// derived rather than constant — and it is the half that would fail if the world build ever stopped
    /// measuring and started trusting a stored number.</summary>
    [Test]
    public async Task Both_anchors_follow_the_ground_the_world_build_laid()
    {
        var low = Built(Rooms(spawnSurface: 12, woolSurface: 12));
        var high = Built(Rooms(spawnSurface: 30, woolSurface: 24));

        await Assert.That(high.Spawn - low.Spawn).IsEqualTo(18);   // 30 − 12
        await Assert.That(high.Wool - low.Wool).IsEqualTo(12);     // 24 − 12
    }

    /// <summary>And neither reads the Y the intent states. The number on both markers is replaced with a lie
    /// before the world is built, same XZ and same ground, and nothing moves.</summary>
    [Test]
    public async Task Neither_anchor_reads_the_height_the_intent_states()
    {
        var board = Rooms(spawnSurface: 30, woolSurface: 24);
        var honest = board.Intent();

        var lying = honest with
        {
            Spawns = [.. honest.Spawns.Select(s => new SpawnIntent
            {
                Team = s.Team, X = s.Point.X, Z = s.Point.Z, Height = new Height.Absolute(9), Protection = s.Protection,
                House = s.House, Iron = s.Iron, Turn = s.Turn,
            })],
            Wools = [.. honest.Wools!.Select(w => new WoolIntent
            {
                Owner = w.Owner, Color = w.Color, Protection = w.Protection, House = w.House,
                Doors = w.Doors,
                Spawn = WoolSpawnIntent.At(new Pt(w.Spawn.X, 9, w.Spawn.Z)),
            })],
        };

        await Assert.That(Built(board, lying)).IsEqualTo(Built(board));
    }

    /// <summary>The resolved spawn and wool are the authored ones with the point moved: their id, layer,
    /// stamp and doors reach the export unchanged.</summary>
    [Test]
    public async Task The_resolved_spawn_and_wool_keep_what_they_were_stated_with()
    {
        var board = Rooms(spawnSurface: 12, woolSurface: 12);
        var stated = board.Intent();
        var built = WorldBuilder.Build(board.Layout().ToJson(), stated);

        var spawn = built.Intent.Spawns[0];
        var wool = built.Intent.Wools![0];
        await Assert.That(spawn.Id).IsEqualTo(stated.Spawns[0].Id);
        await Assert.That(spawn.Stamp).IsEqualTo(stated.Spawns[0].Stamp);
        await Assert.That(spawn.Doors).IsEquivalentTo(stated.Spawns[0].Doors);
        await Assert.That(wool.Id).IsEqualTo(stated.Wools![0].Id);
        await Assert.That(wool.Stamp).IsEqualTo(stated.Wools[0].Stamp);
    }
}
