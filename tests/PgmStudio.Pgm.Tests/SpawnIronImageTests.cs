using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.World;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

/// <summary>The iron cube beside a spawn stands on the image of the authored cube, wherever its marker lies.</summary>
public sealed class SpawnIronImageTests
{
    private static SpawnIntent Spawn(string team, double x, int image, Fold fold)
    {
        var at = fold.Point(Math.Floor(x), 56, image);
        var ground = fold.Image(new Rectangle(Math.Floor(x) - 20, 40, Math.Floor(x) + 20, 80), image);
        return new SpawnIntent
        {
            Team = team, Stamp = new PieceId(PieceKinds.Spawn, "spawn-1", image), Protection = [ground],
            House = RoomHouse.Over(fold.Image(new Rectangle(Math.Floor(x) - 6, 50, Math.Floor(x) + 6, 62), image)),
            X = at.X, Z = at.Z, Iron = [IronCube.Around(x, 70).Image(fold, image)],
        };
    }

    private static ColumnRect CubeOf(SpawnIntent spawn) =>
        ColumnRect.FromSize(spawn.Iron.Single().MinX, spawn.Iron.Single().MinZ, RoomFrames.IronSpan, RoomFrames.IronSpan);

    // Two teams on a centre off the origin or on it, one spawn stated or both.
    private static MapIntent Map(FoldMode mode, double centre, double x, bool both)
    {
        var fold = new Fold(mode, centre, centre);
        return new MapIntent
        {
            Symmetry = fold,
            Teams = [new TeamDef { Id = "red", Name = "Red", Color = "red" }, new TeamDef { Id = "blue", Name = "Blue", Color = "blue" }],
            Spawns = both ? [Spawn("red", x, 0, fold), Spawn("blue", x, 1, fold)] : [Spawn("red", x, 0, fold)],
        };
    }

    [Test]
    [MatrixDataSource]
    public async Task The_cube_of_the_copy_is_the_image_of_the_authored_cube(
        [Matrix(FoldMode.Rot180, FoldMode.MirrorX, FoldMode.MirrorZ)] FoldMode mode, [Matrix(0.0, 0.5, 6.0)] double centre,
        [Matrix(-29.0, -1.0, 0.0, 1.0, 2.5, 6.0, 29.0)] double x, [Matrix(true, false)] bool both)
    {
        var played = Map(mode, centre, x, both).Played();
        var cubes = played.Spawns.Select(spawn => RoomFraming.SpawnRoom(spawn, HouseStyle.Spawn).Iron.Single())
            .Select(iron => ColumnRect.FromSize(iron.MinX, iron.MinZ, iron.Size, iron.Size)).ToList();

        await Assert.That(cubes[1]).IsEqualTo(played.Symmetry!.Image(cubes[0], 1));
        await Assert.That(cubes[0]).IsEqualTo(RoomFrames.IronCube(x, 70));
    }

    [Test]
    public async Task The_editor_draws_the_cube_where_it_is_built()
    {
        var intent = Map(FoldMode.Rot180, 0, 0, both: true);
        var drawn = PlayPieces.Of(intent).Where(piece => piece.Kind == PieceKinds.IronCube).Select(piece => piece.Rect).ToList();

        await Assert.That(drawn).IsEquivalentTo(new[] { new Rectangle(-2, 69, 1, 72), new Rectangle(-1, -72, 2, -69) });
    }

    [Test]
    public async Task A_moved_spawn_is_stored_with_the_marker_as_it_is_stated()
    {
        var stored = PlayIds.Assign(Map(FoldMode.Rot180, 0, 0, both: true));
        var ground = stored.Spawns[0].Protection[0].Bounds;
        var (moved, refused) = PlayPieceMove.Apply(stored, stored.Spawns[0].Id, null,
            new Rectangle(ground.MinX + 4, ground.MinZ + 6, ground.MaxX + 4, ground.MaxZ + 6));

        await Assert.That(refused.Count).IsEqualTo(0);
        await Assert.That(CubeOf(moved!.Spawns[0])).IsEqualTo(ColumnRect.FromSize(2, 75, 3, 3));
        await Assert.That(CubeOf(moved.Spawns[1])).IsEqualTo(ColumnRect.FromSize(-5, -78, 3, 3));
    }
}
