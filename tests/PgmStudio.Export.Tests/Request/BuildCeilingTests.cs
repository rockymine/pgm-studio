using PgmStudio.Tests;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>
/// <b>How high a player may build, and how far above that a goal marker hangs</b> — the author's rule, and
/// the one measurement that makes it right.
///
/// <para>The cap is twenty blocks over the <em>mean</em> top of the built terrain columns. Every assertion
/// here is about what is in that measure and what is not: the ground the relief actually built is in, taken
/// whole rather than at its highest point, and nothing standing on it is — not a cage, not a house, not a
/// balloon, not a goal.</para>
/// </summary>
public sealed class BuildCeilingTests
{
    // One flat plate at y=1. Everything stamped on this map — cages, spawn cubes, the observer stand —
    // therefore stands *above* the terrain, which is what makes it a fixture for the distinction.
    private const string Flat =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]} }]}
        """;

    // The same plate with a second one thirty blocks up, in a corner nothing is stamped on — so the terrain
    // is the tallest thing on the board and the cap has only it to follow. The corner is chosen for its
    // `rot_180` IMAGE as much as for itself: a layout stating no group is fanned shape by shape, so a plate
    // dropped opposite the spawn puts the spawn cube on it and the cap then reads the roof it raised.
    private const string Stepped =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1},{"id":"b","type":"rectangle","operation":"add","min_x":28,"min_z":-40,"max_x":40,"max_z":-28,"height":31}],"groups":[]} }]}
        """;

    // The flat plate with a thing flying eighty blocks over the red wool room — a piece layer, which is
    // what a balloon or a ship is drawn as. It stands on nothing and a player meets it nowhere.
    private const string Flown =
        """
        {"pieces":[{"id":"balloon","kind":"object"}],"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]} }, { "id": "sky", "base_y": 80, "piece": "balloon", "layout":{"shapes":[{"id":"s","type":"rectangle","operation":"add","min_x":-15,"min_z":5,"max_x":-5,"max_z":15,"height":4}],"groups":[]} }]}
        """;

    private static MapIntent Intent() => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = -20, Z = -20, Height = new Height.Absolute(2), Turn = 0 }],
        Wools =
        [
            new WoolIntent { Owner = "red", Color = "red", Spawn = WoolSpawnIntent.At(new Pt(-10, 2, 10)) },
            new WoolIntent { Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(10, 2, 10)) },
        ],
    };

    /// <summary>The tallest thing standing over the red wool room's own footprint, read off the finished
    /// world below the cap — the cage, not the sky marker hanging five over it. A cage is hollow, so this
    /// finds its walls rather than the column through its middle.</summary>
    private static int CageTop(BuiltWorld built) =>
        Enumerable.Range(0, built.Standing.MaxHeight!.Value).Reverse().First(y =>
            Enumerable.Range(-15, 11).Any(x =>
                Enumerable.Range(5, 11).Any(z => built.World.GetBlock(x, y, z).Id != Blocks.Air)));

    /// <summary>
    /// <b>The measurement, and the assertion this file exists for.</b> The map stamps wool cages, a spawn
    /// cube and an observer stand on ground at y=1, and the cap sits twenty over the ground rather than
    /// over their roofs. A cap that climbed for every building would follow the tallest thing an author
    /// happened to place.
    /// </summary>
    [Test]
    public async Task A_building_standing_on_the_ground_does_not_raise_the_cap()
    {
        var built = WorldBuilder.Build(Flat, Intent());
        var cap = built.Standing.MaxHeight!.Value;

        // The fixture is only meaningful if something really does stand above the ground.
        await Assert.That(CageTop(built)).IsGreaterThan(1);
        await Assert.That(cap).IsEqualTo(BuildCeiling.Of(1));
    }

    /// <summary>And where the terrain itself rises, the cap follows the ground's <em>average</em> rather
    /// than its peak. The second plate stands thirty blocks up over a small corner of the board and its
    /// rot_180 image over another, so the mean is a little over the plain: the cap clears the plain by more
    /// than twenty and the plateau by far less, which is the shape asked for.</summary>
    [Test]
    public async Task The_cap_follows_the_terrain_average_rather_than_its_peak()
    {
        var built = WorldBuilder.Build(Stepped, Intent());
        var cap = built.Standing.MaxHeight!.Value;

        await Assert.That(cap).IsGreaterThan(BuildCeiling.Of(1));
        await Assert.That(cap).IsLessThan(BuildCeiling.Of(31));
    }

    /// <summary>The mean is taken over the terrain columns and rounded to the nearest block, so a board of
    /// one height answers that height and nothing standing on it moves the answer.</summary>
    [Test]
    public async Task The_surface_is_the_mean_of_the_terrain_columns()
    {
        await Assert.That(BuildCeiling.Surface([])).IsEqualTo(0);
        await Assert.That(BuildCeiling.Surface([7, 7, 7])).IsEqualTo(7);
        await Assert.That(BuildCeiling.Surface([1, 1, 1, 31])).IsEqualTo(9);    // 34 / 4 = 8.5, rounded up
        await Assert.That(BuildCeiling.Surface([1, 31])).IsEqualTo(16);
    }

    /// <summary><b>A thing does not decide it.</b> A balloon, a ship, a sculpture drawn out of layers is
    /// scenery the author hung in the air, and a cap that tracked it would follow whatever altitude was felt
    /// like. The piece here flies eighty blocks over the red room, so the cage's columns and its own are the
    /// same ones — which is the case that has to be got right, because one column carries both and the read
    /// wants the roof under the balloon rather than the balloon.
    ///
    /// <para>Both rooms name the layer they stand on, which is what puts the cage under the piece instead of
    /// on it: a room naming none takes the board's top surface, and on this fixture that is the piece.</para>
    /// </summary>
    [Test]
    public async Task A_piece_flying_over_a_building_does_not_raise_the_ceiling()
    {
        var onGround = Intent() with
        {
            Wools = [.. Intent().Wools!.Select(wool => wool with { Layer = LayoutText.GroundId })],
        };
        var flown = WorldBuilder.Build(Flown, onGround);
        var grounded = WorldBuilder.Build(Flat, onGround);

        await Assert.That(flown.World.GetBlock(-10, 80, 10).Id).IsNotEqualTo(Blocks.Air);   // it is really there
        await Assert.That(CageTop(flown)).IsLessThan(80);                                   // and the cage is under it
        await Assert.That(flown.Standing.MaxHeight)
            .IsEqualTo(grounded.Standing.MaxHeight);
    }

    /// <summary><b>Nor does an objective.</b> A goal floats over the ground by design — a core on the ground
    /// cannot leak — so a cap derived from one could never be beneath it, and
    /// <see cref="A_goal_over_the_cap_is_a_complaint_naming_its_top_and_the_ceiling"/> could never
    /// fire.</summary>
    [Test]
    public async Task A_floating_objective_does_not_raise_the_ceiling()
    {
        var bare = WorldBuilder.Build(Flat, Intent());
        var floated = WorldBuilder.Build(Flat, Intent() with
        {
            Cores =
            [
                new CoreIntent
                {
                    Owner = "red", Name = "Red Core", Anchor = new Pt(0, 0, 0),
                    Shape = TestBoard.Cored(3, 5),
                    Height = new Height.Area(ObjectiveDefaults.MaxOver), Leak = ObjectiveDefaults.CoreLeak,
                },
            ],
        });

        await Assert.That(floated.Standing.MaxHeight)
            .IsEqualTo(bare.Standing.MaxHeight);

        // And a goal cannot reach the DERIVED ceiling at all: the tallest one a core can be is
        // MaxOver + the tallest casing the offered interiors imply, which is under BuildCeiling.OverGround.
        // The complaint below it is therefore about a ceiling the author stated, not one the ground gave.
        await Assert.That(floated.Standing.BoxOf(floated.Intent.Cores![0])!.Value.LastY)
            .IsLessThanOrEqualTo(bare.Standing.MaxHeight!.Value);
    }

    /// <summary>A goal marker hangs five over the cap, which is one rule for every goal kind — the
    /// simplification the author asked for, in place of a destroyable and a core each reasoning about the
    /// height of their own structure.</summary>
    [Test]
    public async Task A_goal_marker_hangs_five_blocks_over_the_cap()
    {
        var built = WorldBuilder.Build(Flat, Intent());
        var floor = built.Standing.MaxHeight!.Value + BuildCeiling.MarkerOver;

        // The wool-room markers are cubes of the room's own wool, floor..floor+2 over the room's centre.
        await Assert.That(built.World.GetBlock(-10, floor + 1, 10).Id).IsEqualTo(Blocks.Wool);
        await Assert.That(built.World.GetBlock(-10, floor - 1, 10).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>A ceiling the author states is the one the map plays and writes, above or below the measured one.</summary>
    [Test]
    [Arguments(18)]
    [Arguments(34)]
    public async Task A_stated_ceiling_is_the_one_written(int stated)
    {
        var written = MapExport.BuildAndWrite([], Flat, Intent() with { Build = new BuildIntent { MaxHeight = stated } }, overrideRefusals: true);

        await Assert.That(written.World!.Standing.MeasuredCeiling).IsNotEqualTo(stated);
        await Assert.That(written.Xml).Contains($"<maxbuildheight>{stated}</maxbuildheight>");
    }

    /// <summary>A goal marker hangs over the higher of the stated and the measured ceiling.</summary>
    [Test]
    [Arguments(5)]
    [Arguments(34)]
    public async Task A_marker_hangs_over_the_higher_ceiling(int stated)
    {
        var built = WorldBuilder.Build(Flat, Intent() with { Build = new BuildIntent { MaxHeight = stated } });
        var floor = Math.Max(stated, built.Standing.MeasuredCeiling!.Value) + BuildCeiling.MarkerOver;

        await Assert.That(built.World.GetBlock(-10, floor + 1, 10).Id).IsEqualTo(Blocks.Wool);
        await Assert.That(built.World.GetBlock(-10, floor - 1, 10).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary><b>No goal the studio can state reaches the ceiling.</b> <c>OB23</c> complains when
    /// a goal's own structure tops out over the line players may build to; a core that stated its casing
    /// freely could reach it, since twenty courses of obsidian at the most a goal may float clear the cap by
    /// eleven. A core is chosen from four interiors, so the tallest is five courses of lava under a floor
    /// and a cap — seven — and <c>MaxOver + 7 − 1</c> is eighteen against the ceiling's twenty. A
    /// destroyable's own styles stop at four courses and never come near it.
    ///
    /// <para>So this pins the arithmetic rather than the complaint. The rule stays because the numbers it
    /// reads are the author's and may move; what does not exist is a way to build a goal that trips it.</para></summary>
    [Test]
    public async Task No_offered_core_can_stand_over_the_build_ceiling()
    {
        for (var lava = ObjectiveDefaults.MinCoreLava; lava <= ObjectiveDefaults.MaxCoreLava; lava++)
        for (var height = ObjectiveDefaults.MinCoreLavaHeight; height <= ObjectiveDefaults.MaxCoreLavaHeight; height++)
        foreach (var open in new[] { false, true })
        {
            var built = WorldBuilder.Build(Flat, Intent() with
            {
                Cores =
                [
                    new CoreIntent
                    {
                        Owner = "red", Name = "Red Core", Anchor = new Pt(0, 0, 0),
                        Shape = TestBoard.Cored(lava, height, open),
                        Height = new Height.Area(ObjectiveDefaults.MaxOver), Leak = ObjectiveDefaults.CoreLeak,
                    },
                ],
            });
            var cap = built.Standing.MaxHeight!.Value;
            var top = built.Standing.BoxOf(built.Intent.Cores![0])!.Value.LastY;

            await Assert.That(top).IsLessThanOrEqualTo(cap)
                .Because($"lava {lava}x{height}{(open ? " open" : "")} at the most a goal may float");
            await Assert.That(MapCriteria.OfGoals(built).Any(f => f.Rule == ObjectiveRules.OverBuildCeiling)).IsFalse();
        }
    }

    [Test]
    public async Task A_goal_under_the_cap_says_nothing()
    {
        var seated = Intent() with
        {
            Destroyables =
            [
                new DestroyableIntent
                {
                    Owner = "red", Name = "Red Monument", Recipe = "pillar-3",
                    Anchor = new Pt(0, 0, 0), Height = new Height.Area(ObjectiveDefaults.DestroyableOver),
                },
            ],
        };
        var built = WorldBuilder.Build(Flat, seated);
        await Assert.That(MapCriteria.OfGoals(built).Any(f => f.Rule == ObjectiveRules.OverBuildCeiling)).IsFalse();
    }
}
