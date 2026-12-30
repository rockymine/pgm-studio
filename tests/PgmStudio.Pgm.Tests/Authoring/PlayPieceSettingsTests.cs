using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests.Authoring;

/// <summary>
/// Setting one of a play piece's settings by its id. <b>What a unit shares, every image takes</b> — a goal's
/// structure is the same goal for every team — and <b>a name and a colour belong to the image they name</b>.
/// </summary>
public sealed class PlayPieceSettingsTests
{
    private static readonly Fold MirrorX = new(FoldMode.MirrorX);

    private static MapIntent Board() => new()
    {
        Spawns =
        [
            new SpawnIntent { Id = "spawn-red", Team = "red", Stamp = new PieceId("spawn", "0", 0), Turn = 270,
                              Doors = [new StatedDoor("east")], Protection = [new Rectangle(-40, -6, -30, 6)] },
            new SpawnIntent { Id = "spawn-blue", Team = "blue", Stamp = new PieceId("spawn", "0", 1), Turn = 90,
                              Doors = [new StatedDoor("west")], Protection = [new Rectangle(30, -6, 40, 6)] },
        ],
        Wools = [new WoolIntent { Id = "wool-red", Owner = "red", Stamp = new PieceId(PieceKinds.WoolRoom, "0", 0) },
                 new WoolIntent { Id = "wool-blue", Owner = "blue", Stamp = new PieceId(PieceKinds.WoolRoom, "0", 1) }],
        Destroyables =
        [
            new DestroyableIntent { Id = "destroyable-red", Owner = "red", Name = "Red Monument", Stamp = new PieceId("destroyable", "0", 0) },
            new DestroyableIntent { Id = "destroyable-blue", Owner = "blue", Name = "Blue Monument", Stamp = new PieceId("destroyable", "0", 1) },
        ],
        Cores = [new CoreIntent { Id = "core-red", Recipe = "core-5", Owner = "red", Stamp = new PieceId("core", "0", 0) },
                 new CoreIntent { Id = "core-blue", Recipe = "core-5", Owner = "blue", Stamp = new PieceId("core", "0", 1) }],
    };

    [Test]
    public async Task A_goals_structure_is_set_on_every_image_and_its_name_on_the_one_named()
    {
        var (styled, _) = PlayPieceSettings.Apply(Board(), "destroyable-red", PieceSettings.Materials, new PieceValue(Text: "gold block"));
        var (named, _) = PlayPieceSettings.Apply(Board(), "destroyable-red", PieceSettings.Name, new PieceValue(Text: "Keep"));

        await Assert.That(styled!.Destroyables!.Select(goal => goal.Counted)).IsEquivalentTo(new[] { "gold block", "gold block" });
        await Assert.That(named!.Destroyables!.Select(goal => goal.Name)).IsEquivalentTo(new[] { "Keep", "Blue Monument" });
    }

    [Test]
    public async Task Alone_sets_a_shared_setting_on_the_named_image_only()
    {
        var (set, _) = PlayPieceSettings.Apply(Board(), "core-red", PieceSettings.Recipe, new PieceValue(Text: "core-7"), alone: true);

        await Assert.That(set!.Cores!.Select(core => core.Recipe!)).IsEquivalentTo(new[] { "core-7", "core-5" });
    }

    [Test]
    public async Task Null_puts_a_setting_back_to_its_default()
    {
        var (raised, _) = PlayPieceSettings.Apply(Board(), "core-red", PieceSettings.Height, new PieceValue(Height: new Height.Area(9)));
        var (reset, _) = PlayPieceSettings.Apply(raised!, "core-red", PieceSettings.Height, default);

        await Assert.That(reset!.Cores!.All(core => core.Height.OverGround == ObjectiveDefaults.CoreOver)).IsTrue();
    }

    [Test]
    public async Task A_goals_height_can_be_set_at_a_course_and_back_over_the_ground()
    {
        var (at, _) = PlayPieceSettings.Apply(Board(), "core-red", PieceSettings.Height, new PieceValue(Height: new Height.Absolute(20)));
        var (moved, _) = PlayPieceSettings.Apply(at!, "core-red", PieceSettings.Height, new PieceValue(Height: new Height.Absolute(22)));
        var (over, _) = PlayPieceSettings.Apply(moved!, "core-red", PieceSettings.Height, new PieceValue(Height: new Height.Area(3)));

        await Assert.That(moved!.Cores!.All(core => core.Height == new Height.Absolute(22))).IsTrue();
        await Assert.That(over!.Cores!.All(core => core.Height == new Height.Area(3))).IsTrue();
    }

    [Test]
    public async Task A_markers_height_is_set_on_every_image_and_cleared_by_null()
    {
        foreach (var id in new[] { "destroyable-red", "core-red", "wool-red" })
        {
            var (set, _) = PlayPieceSettings.Apply(Board(), id, PieceSettings.MarkerHeight, new PieceValue(Height: new Height.Area(12)));
            var (reset, _) = PlayPieceSettings.Apply(set!, id, PieceSettings.MarkerHeight, default);

            await Assert.That(Heights(set!).Count(height => height == new Height.Area(12))).IsEqualTo(2);
            await Assert.That(Heights(reset!).All(height => height is null)).IsTrue();
        }

        static IEnumerable<Height?> Heights(MapIntent intent) =>
            intent.Destroyables!.Select(goal => goal.MarkerHeight).Concat(intent.Cores!.Select(core => core.MarkerHeight))
                .Concat(intent.Wools!.Select(wool => wool.MarkerHeight));
    }

    [Test]
    [Arguments("core-red", "core-7")]
    [Arguments("monument-red", "pillar-2")]
    public async Task A_goals_stated_recipe_takes_the_place_of_its_box(string id, string recipe)
    {
        var board = Board();
        var box = PgmStudio.Geom.BlockCuboid.FromLast(0, 0, 0, 1, 1, 1);
        board = board with
        {
            Cores = [.. board.Cores!.Select(core => core with { Box = box })],
            Destroyables = [.. board.Destroyables!.Select(goal => goal with { Box = box })],
        };

        var (set, _) = PlayPieceSettings.Apply(board, id == "core-red" ? id : board.Destroyables![0].Id, PieceSettings.Recipe,
            new PieceValue(Text: recipe), alone: true);

        await Assert.That(id == "core-red" ? set!.Cores![0].Box : set!.Destroyables![0].Box).IsNull();
    }

    [Test]
    public async Task A_goals_height_stated_as_a_number_is_refused()
    {
        var (set, why) = PlayPieceSettings.Apply(Board(), "core-red", PieceSettings.Height, new PieceValue(Number: 9));

        await Assert.That(set).IsNull();
        await Assert.That(why.Single().Field).IsEqualTo("value");
    }

    [Test]
    public async Task A_wool_colour_is_its_own()
    {
        var (set, _) = PlayPieceSettings.Apply(Board(), "wool-red", PieceSettings.Color, new PieceValue(Text: "lime"));

        await Assert.That(set!.Wools!.Select(wool => wool.Color)).IsEquivalentTo(new[] { "lime", "" });
    }

    [Test]
    public async Task A_spawns_facing_turns_its_mirror_the_other_way_and_leaves_its_region()
    {
        var (faced, _) = PlayPieceSettings.Apply(Board() with { Symmetry = MirrorX }, "spawn-red", PieceSettings.Facing, new PieceValue(Number: 1));

        await Assert.That(faced!.Spawns.Select(spawn => spawn.Turn)).IsEquivalentTo(new[] { 0.0, 0.0 })
            .Because("red turns from east to south and its mirror from west to south");
        await Assert.That(faced.Spawns[0].Doors.Select(door => door.Edge)).IsEquivalentTo(new[] { "south" });
        await Assert.That(faced.Spawns[0].Protection.Single()).IsEqualTo(new Rectangle(-40, -6, -30, 6));
    }

    [Test]
    public async Task A_setting_the_kind_lacks_or_a_value_out_of_range_is_refused()
    {
        var (wrong, why) = PlayPieceSettings.Apply(Board(), "wool-red", PieceSettings.Leak, new PieceValue(Number: 3));
        var (range, which) = PlayPieceSettings.Apply(Board(), "core-red", PieceSettings.Leak, new PieceValue(Number: -1));
        var (missing, none) = PlayPieceSettings.Apply(Board(), "nothing", PieceSettings.Name, new PieceValue(Text: "x"));

        await Assert.That(wrong).IsNull();
        await Assert.That(why.Single().Field).IsEqualTo("key");
        await Assert.That(range).IsNull();
        await Assert.That(which.Single().Field).IsEqualTo("value");
        await Assert.That(missing).IsNull();
        await Assert.That(none.Single().Rule).IsEqualTo(RequestRules.NoSuchSubject);
    }

    [Test]
    public async Task A_stamp_switched_off_is_off_on_every_image_and_back_on_leaves_nothing_listed()
    {
        var (off, refused) = PlayPieceSettings.Apply(Board(), "destroyable-red", StampSwitches.Marker, new PieceValue(Flag: false));
        var (on, _) = PlayPieceSettings.Apply(off!, "destroyable-red", StampSwitches.Marker, new PieceValue(Flag: true));

        await Assert.That(refused.Count).IsEqualTo(0);
        await Assert.That(off!.Destroyables!.All(goal => goal.StampsOff!.SequenceEqual([StampSwitches.Marker]))).IsTrue();
        await Assert.That(on!.Destroyables!.All(goal => goal.StampsOff is null)).IsTrue();
    }

    [Test]
    public async Task A_stamp_a_piece_does_not_have_is_refused()
    {
        var (lined, why) = PlayPieceSettings.Apply(Board(), "destroyable-red", StampSwitches.Line, new PieceValue(Flag: false));
        var (worded, unread) = PlayPieceSettings.Apply(Board(), "wool-red", StampSwitches.Loot, new PieceValue(Text: "off"));

        await Assert.That(lined).IsNull();
        await Assert.That(why.Single().Field).IsEqualTo("key");
        await Assert.That(worded).IsNull();
        await Assert.That(unread.Single().Field).IsEqualTo("value");
    }
}
