using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>A wool monument stands where the intent states it, and on a seat of the spawn house where it states nothing.</summary>
public sealed class WoolMonumentPlaceTests
{
    private const int Ground = 8;

    // Red's spawn and wool, each with a door to the south; blue's are their images under rot_180.
    private static TestBoard Board() => new TestBoard(name: "Monument Probe")
        .Land(-40, -40, 40, -5, Ground)
        .Spawn(new Rectangle(10, -30, 20, -20), new Pt(15, Ground, -25), 0, Side.South)
        .Wool(new Rectangle(-20, -30, -10, -20), new Pt(-15, Ground, -25), Side.South);

    private static (BuiltWorld Built, IReadOnlyList<WoolIntent> Red) Built(TestBoard board, params Pt[] blueMonuments)
    {
        if (blueMonuments.Length > 0)
            board.With(intent => intent with
            {
                Wools = [intent.Wools![0] with { Monuments = [.. blueMonuments.Select(at => new MonumentIntent { Team = "blue", Location = at })] }, .. intent.Wools.Skip(1)],
            });
        var built = WorldBuilder.Build(board.Layout().ToJson(), board.Intent());
        return (built, [.. built.Intent.Wools!.Where(wool => wool.Owner == "red")]);
    }

    private static Pt Held(BuiltWorld built, WoolIntent wool) => built.Standing.MonumentsOf(wool).Single().Location;

    [Test]
    public async Task A_monument_stated_outside_the_spawn_stands_on_its_column_facing_the_spawn()
    {
        var (built, red) = Built(Board(), new Pt(5, 0, 25));
        var at = Held(built, red.Single());
        var (x, y, z) = ((int)at.X, (int)at.Y, (int)at.Z);

        await Assert.That((x, z)).IsEqualTo((5, 25));
        await Assert.That(built.World.GetBlock(x, y - 1, z).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(built.World.GetBlock(x, y + 1, z).Id).IsEqualTo(Blocks.StainedGlass);
        // blue spawns west of it, so the sign hangs on the west side of the pedestal
        await Assert.That(built.World.GetBlock(x - 1, y - 1, z).Id).IsEqualTo(Blocks.WallSign);
        await Assert.That(built.World.GetBlock(x + 1, y - 1, z).Id).IsNotEqualTo(Blocks.WallSign);

        var blue = built.Intent.Wools!.Single(wool => wool.Owner == "blue");
        var image = Held(built, blue);
        await Assert.That(((int)image.X, (int)image.Z)).IsEqualTo((-6, -26)).Because("the image of a block under rot_180");
    }

    [Test]
    public async Task A_sign_on_the_diagonal_from_its_spawn_turns_with_each_image()
    {
        var board = new TestBoard("rot_90", "Diagonal Probe")
            .Land(-40, -40, 40, -5, Ground)
            .Spawn(new Rectangle(10, -30, 20, -20), new Pt(15, Ground, -25), 0, Side.South)
            .Wool(new Rectangle(-20, -30, -10, -20), new Pt(-15, Ground, -25), Side.South);
        // Blue spawns at (25, 15), exactly diagonal from the centre of column (12, 2).
        var (built, _) = Built(board, new Pt(12, 0, 2));
        var fold = built.Intent.Symmetry!;

        var signs = built.Intent.Wools!.Select(wool =>
        {
            var at = Held(built, wool);
            var (x, y, z) = ((int)at.X, (int)at.Y - 1, (int)at.Z);
            return (wool.Stamp.Image, Side: Sides.All.Single(side => built.World.GetBlock(x + side.Outward().X, y, z + side.Outward().Z).Id == Blocks.WallSign));
        }).ToList();

        await Assert.That(signs.Count).IsEqualTo(4);
        var authored = signs.Single(sign => sign.Image == 0).Side;
        foreach (var (image, side) in signs)
            await Assert.That(side).IsEqualTo(authored.Turned(fold.ImageTurn(image)));
    }

    [Test]
    public async Task A_stated_seat_is_taken_and_the_other_wool_takes_the_next_one()
    {
        TestBoard Two() => Board().Wool(new Rectangle(-35, -30, -25, -20), new Pt(-30, Ground, -25), "orange", Side.South);
        var (plain, reds) = Built(Two());
        var seats = reds.Select(wool => Held(plain, wool)).ToList();
        await Assert.That(seats.Count).IsEqualTo(2);

        var (stated, again) = Built(Two(), seats[1]);
        var held = again.Select(wool => Held(stated, wool)).ToList();
        await Assert.That(held[0]).IsEqualTo(seats[1]);
        await Assert.That(held[1]).IsEqualTo(seats[0]);
    }
}
