using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Authoring;

/// <summary>
/// Adding a play piece from the sketch's Layout step, and deleting one. <b>A piece arrives with its whole
/// orbit</b>, every image stored under one stamp, so the orbit moves and deletes together; and <b>it stands where
/// it was placed</b>, at the rectangle the pieces read then draws it at.
/// </summary>
public sealed class PlayPieceAddTests
{
    private static readonly SymmetryFrame MirrorX = new() { Mode = "mirror_x", CenterX = 0, CenterZ = 0 };

    private static MapIntent Board() => new()
    {
        Teams = [new TeamDef { Id = "red", Name = "Red", Color = "red" }, new TeamDef { Id = "blue", Name = "Blue", Color = "blue" }],
    };

    [Test]
    public async Task A_spawn_arrives_with_its_mirror_and_faces_the_board()
    {
        var (added, id, refused) = PlayPieceAdd.Apply(Board(), ThingKinds.Spawn, new PgmRectangle(-40, -6, -30, 6), board: MirrorX);

        await Assert.That(refused.Count).IsEqualTo(0);
        await Assert.That(added!.Spawns.Select(spawn => spawn.Team)).IsEquivalentTo(new[] { "red", "blue" });
        var red = added.Spawns.Single(spawn => spawn.Id == id);
        await Assert.That(red.Doors.Select(door => door.Edge)).IsEquivalentTo(new[] { "east" }).Because("the middle of the board is in +x of it");
        await Assert.That(added.Spawns[1].Protection.Single()).IsEqualTo(new PgmRectangle(30, -6, 40, 6));
        await Assert.That(added.Spawns[1].Stamp.Identity).IsEqualTo(red.Stamp.Identity);
    }

    [Test]
    public async Task A_room_placed_odd_across_one_axis_only_has_a_marker_a_pad_can_square_on()
    {
        var placed = new PgmRectangle(-36, 3, -18, 16);   // 18 across x, 13 across z: the centre is (-27, 9.5)
        var rot180 = new SymmetryFrame { Mode = "rot_180", CenterX = 0, CenterZ = 0 };

        var (spawned, _, _) = PlayPieceAdd.Apply(Board(), ThingKinds.Spawn, placed, board: rot180);
        foreach (var spawn in spawned!.Spawns)
            await Assert.That(SpawnPad.MixedParity(spawn.Point.X, spawn.Point.Z)).IsFalse()
                .Because($"spawn {spawn.Id} at ({spawn.Point.X}, {spawn.Point.Z}) would refuse WX3");

        var (wooled, _, _) = PlayPieceAdd.Apply(Board(), ThingKinds.WoolRoom, placed, board: rot180);
        foreach (var wool in wooled!.Wools!)
            await Assert.That(SpawnPad.MixedParity(wool.Spawn.X, wool.Spawn.Z)).IsFalse()
                .Because($"wool {wool.Id} at ({wool.Spawn.X}, {wool.Spawn.Z}) would refuse WX3");
    }

    [Test]
    public async Task A_spawn_goes_to_a_team_with_none_and_is_refused_once_every_team_has_one()
    {
        var oneSided = Board() with { Spawns = [new SpawnIntent { Id = "spawn-red", Team = "red", Protection = [new PgmRectangle(-40, -6, -30, 6)] }] };
        var (added, id, _) = PlayPieceAdd.Apply(oneSided, ThingKinds.Spawn, new PgmRectangle(30, -6, 40, 6));
        await Assert.That(added!.Spawns.Single(spawn => spawn.Id == id).Team).IsEqualTo("blue");

        var (full, _, why) = PlayPieceAdd.Apply(added, ThingKinds.Spawn, new PgmRectangle(0, 30, 10, 40));
        await Assert.That(full).IsNull();
        await Assert.That(why.Single().Field).IsEqualTo("kind");
    }

    [Test]
    public async Task A_teams_second_wool_takes_a_dye_no_wool_has()
    {
        var (once, _, _) = PlayPieceAdd.Apply(Board(), ThingKinds.WoolRoom, new PgmRectangle(-20, 10, -10, 20), board: MirrorX);
        var (twice, _, _) = PlayPieceAdd.Apply(once!, ThingKinds.WoolRoom, new PgmRectangle(-20, -20, -10, -10), board: MirrorX);

        var colours = twice!.Wools!.Select(wool => wool.Color).ToList();
        await Assert.That(colours.Take(2)).IsEquivalentTo(new[] { "", "" }).Because("a team's first wool is its own colour");
        await Assert.That(colours.Skip(2).Distinct().Count()).IsEqualTo(2);
        await Assert.That(colours.Skip(2).All(color => PieceDefaults.Dyes.Contains(color))).IsTrue();
    }

    [Test]
    public async Task Every_added_piece_owns_a_stamp_no_other_piece_owns()
    {
        var (once, _, _) = PlayPieceAdd.Apply(Board(), ThingKinds.WoolRoom, new PgmRectangle(-20, 10, -10, 20), board: MirrorX);
        var (twice, _, _) = PlayPieceAdd.Apply(once!, ThingKinds.WoolRoom, new PgmRectangle(-20, -20, -10, -10), board: MirrorX);
        var (cube, _, _) = PlayPieceAdd.Apply(twice!, ThingKinds.IronCube, new PgmRectangle(-30, 0, -29, 1), board: MirrorX);
        var (cubes, _, _) = PlayPieceAdd.Apply(cube!, ThingKinds.IronCube, new PgmRectangle(-30, 4, -29, 5), board: MirrorX);

        var stamps = twice!.Wools!.Select(wool => wool.Stamp).Concat(cubes!.Structures!.IronCubes.Select(iron => iron.Stamp)).ToList();
        await Assert.That(stamps.Distinct().Count()).IsEqualTo(stamps.Count);
    }

    [Test]
    public async Task An_added_piece_stands_where_it_was_placed()
    {
        var placed = new PgmRectangle(-12, 4, -11, 5);
        foreach (var kind in new[] { ThingKinds.Destroyable, ThingKinds.Core, ThingKinds.IronCube })
        {
            var (added, id, _) = PlayPieceAdd.Apply(Board(), kind, placed, board: MirrorX);
            var drawn = PlayPieces.Of(added!).Single(piece => piece.Id == id).Rect;

            await Assert.That(drawn.MinX <= placed.MinX && drawn.MaxX >= placed.MaxX
                              && drawn.MinZ <= placed.MinZ && drawn.MaxZ >= placed.MaxZ).IsTrue()
                .Because($"{kind} is drawn over the block it was placed on, at {drawn}");
        }

        var (areas, area, _) = PlayPieceAdd.Apply(Board(), ThingKinds.BuildArea, new PgmRectangle(-30, -4, -20, 4), board: MirrorX);
        await Assert.That(PlayPieces.Of(areas!).Single(piece => piece.Id == area).Rect).IsEqualTo(new PgmRectangle(-30, -4, -20, 4));
        await Assert.That(areas!.Build!.Areas.Count).IsEqualTo(2);
    }

    [Test]
    public async Task An_area_across_the_axis_is_its_own_image()
    {
        var (added, _, _) = PlayPieceAdd.Apply(Board(), ThingKinds.BuildArea, new PgmRectangle(-5, -4, 5, 4), board: MirrorX);

        await Assert.That(added!.Build!.Areas.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_wall_runs_through_its_corners_and_its_mirror_through_the_mirrored_ones()
    {
        var (added, id, _) = PlayPieceAdd.Wall(Board(), [[-9, 0], [-9, 8], [-14, 12]], board: MirrorX);

        await Assert.That(added!.Structures!.Walls[0].Corners()).IsEquivalentTo(new[] { (-9, 0), (-9, 8), (-14, 12) });
        await Assert.That(added.Structures.Walls[1].Corners()).IsEquivalentTo(new[] { (9, 0), (9, 8), (14, 12) });
        await Assert.That(added.Structures.Walls[0].Id).IsEqualTo(id);
        await Assert.That(PlayPieceAdd.Wall(Board(), [[3, 3], [3, 3]]).Intent).IsNull();
    }

    [Test]
    public async Task A_wall_is_not_placed_as_a_rectangle()
    {
        var (added, _, why) = PlayPieceAdd.Apply(Board(), ThingKinds.Wall, new PgmRectangle(-10, 0, -8, 8), board: MirrorX);

        await Assert.That(added).IsNull();
        await Assert.That(why.Single().Field).IsEqualTo("kind");
    }

    [Test]
    public async Task A_chest_beside_a_wall_fronts_away_from_it_and_its_mirror_the_other_way()
    {
        var (walled, _, _) = PlayPieceAdd.Wall(Board(), [[-9, 0], [-9, 8]], board: MirrorX);
        var (added, _, _) = PlayPieceAdd.Apply(walled!, ThingKinds.Chest, new PgmRectangle(-11, 4, -10, 5), board: MirrorX);

        await Assert.That(added!.Structures!.Chests.Select(chest => (chest.X, chest.Z, chest.Facing)))
            .IsEquivalentTo(new[] { (-11, 4, "west"), (10, 4, "east") });
    }

    [Test]
    public async Task Deleting_a_piece_deletes_its_orbit_unless_alone()
    {
        var (added, id, _) = PlayPieceAdd.Apply(Board(), ThingKinds.Spawn, new PgmRectangle(-40, -6, -30, 6), board: MirrorX);

        var (gone, _) = PlayPieceAdd.Delete(added!, id, board: MirrorX);
        var (one, _) = PlayPieceAdd.Delete(added!, id, alone: true, board: MirrorX);

        await Assert.That(gone!.Spawns).IsEmpty();
        await Assert.That(one!.Spawns.Single().Team).IsEqualTo("blue");
    }

    [Test]
    public async Task A_second_observer_and_an_unknown_team_are_refused()
    {
        var withObserver = Board() with { Observer = new ObserverIntent { Point = new Pt(0.5, 30, 0.5) } };
        var (observer, _, why) = PlayPieceAdd.Apply(withObserver, ThingKinds.Observer, new PgmRectangle(4, 4, 5, 5));
        var (team, _, which) = PlayPieceAdd.Apply(Board(), ThingKinds.Spawn, new PgmRectangle(0, 0, 8, 8), team: "green");

        await Assert.That(observer).IsNull();
        await Assert.That(why.Single().Field).IsEqualTo("kind");
        await Assert.That(team).IsNull();
        await Assert.That(which.Single().Field).IsEqualTo("team");
    }
}
