using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests;

/// <summary>The pad of a copied room lies on the image of the drawn pad where the marker stands on a block edge along one axis only.</summary>
public sealed class SpawnPadImageTests
{
    private static readonly Rectangle Ground = new(-30, 40, -6, 64);

    private static Pt Image(Fold fold, double x, double z, int image)
    {
        var (atX, atZ) = fold.Point(x, z, image);
        return new Pt(atX, 0, atZ);
    }

    private static MapIntent Map(Fold fold, double x, double z)
    {
        SpawnIntent Spawn(string team, int image) => new()
        {
            Team = team, Stamp = new PieceId(PieceKinds.Spawn, "spawn-1", image), Protection = [fold.Image(Ground, image)], X = Image(fold, x, z, image).X, Z = Image(fold, x, z, image).Z,
        };
        WoolIntent Wool(string owner, int image) => new()
        {
            Owner = owner, Stamp = new PieceId(PieceKinds.WoolRoom, "wool-1", image), Protection = [fold.Image(Ground, image)], Spawn = WoolSpawnIntent.At(Image(fold, x, z, image)),
        };
        return new MapIntent
        {
            Symmetry = fold,
            Teams = [new TeamDef { Id = "red", Name = "Red", Color = "red" }, new TeamDef { Id = "blue", Name = "Blue", Color = "blue" }],
            Spawns = [Spawn("red", 0), Spawn("blue", 1)], Wools = [Wool("red", 0), Wool("blue", 1)],
        };
    }

    [Test]
    [MatrixDataSource]
    public async Task The_pad_of_the_copy_is_the_image_of_the_drawn_pad(
        [Matrix(FoldMode.Rot180, FoldMode.MirrorX, FoldMode.MirrorZ, FoldMode.MirrorD1, FoldMode.MirrorD2)] FoldMode mode,
        [Matrix(-18.0, -18.5)] double x, [Matrix(52.0, 52.5)] double z)
    {
        var fold = new Fold(mode);
        var played = Map(fold, x, z).Played();
        var spawns = played.Spawns.Select(spawn => RoomFraming.SpawnRoom(spawn, HouseStyle.Spawn).Frame.Pad.Footprint).ToList();
        var wools = played.Wools!.Select(wool => RoomFraming.WoolFrame(wool, HouseStyle.Wool).Pad.Footprint).ToList();

        await Assert.That(spawns[1]).IsEqualTo(fold.Image(spawns[0], 1));
        await Assert.That(wools[1]).IsEqualTo(fold.Image(wools[0], 1));
    }

    [Test]
    public async Task The_drawn_marker_stays_as_it_is_stated() =>
        await Assert.That(Map(new Fold(FoldMode.MirrorX), -18.5, 52).Played().Spawns[0].Point).IsEqualTo(new Pt(-18.5, 0, 52));
}
