using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Intent.Tests;

/// <summary>Where the pieces of an intent stand, with a build log and without one.</summary>
public sealed class StandingTests
{
    private static readonly PieceId GoalPiece = new(PieceKinds.Destroyable, "goal", 0);
    private static readonly PieceId PointPiece = new(PieceKinds.ControlPoint, "point", 0);
    private static readonly PieceId SpawnPiece = new(PieceKinds.Spawn, "spawn", 0);
    private static readonly PieceId WoolPiece = new(PieceKinds.WoolRoom, "wool", 0);

    private static readonly DestroyableIntent Goal = new()
    {
        Owner = "red", Stamp = GoalPiece, Anchor = new Pt(0, 0, 0), Box = BlockCuboid.FromLast(0, 5, 0, 1, 6, 1),
    };

    private static readonly ControlPointIntent Point = new() { Stamp = PointPiece, Anchor = new Pt(20, 0, 20), Size = 3 };

    private static MapIntent Board() => new()
    {
        Teams = [new TeamDef { Id = "red" }, new TeamDef { Id = "blue" }],
        Spawns = [new SpawnIntent { Team = "blue", Stamp = SpawnPiece, Point = new Pt(-20, 0, -20) }],
        Wools = [new WoolIntent { Owner = "red", Stamp = WoolPiece, Spawn = new Pt(40, 0, 40) }],
        Destroyables = [Goal],
        ControlPoints = [Point],
    };

    [Test]
    public async Task A_goal_stands_where_the_log_laid_it()
    {
        var record = new WorldProvenance();
        record.LayRect(10, 10, 12, 12, 20, 22, GoalPiece, StampParts.Body);

        await Assert.That(new Standing(Board(), record).BoxOf(Goal)).IsEqualTo(BlockCuboid.FromLast(10, 20, 10, 12, 22, 12));
    }

    [Test]
    public async Task A_goal_the_build_laid_nothing_of_stands_nowhere() =>
        await Assert.That(new Standing(Board(), new WorldProvenance()).BoxOf(Goal)).IsNull();

    [Test]
    public async Task A_goal_keeps_its_box_where_a_later_piece_replaces_its_blocks()
    {
        var record = new WorldProvenance();
        record.LayRect(10, 10, 12, 12, 20, 22, GoalPiece, StampParts.Body);
        record.LayRect(10, 10, 12, 10, 20, 22, RecordFixtures.Built);

        await Assert.That(new Standing(Board(), record).BoxOf(Goal)!.Value.MinZ).IsEqualTo(10);
    }

    [Test]
    public async Task Without_a_world_a_goal_stands_where_it_is_stated()
    {
        await Assert.That(Standing.Stated(Board()).BoxOf(Goal)).IsEqualTo(Goal.Box);
        await Assert.That(Standing.Stated(Board()).PadOf(Point)).IsNull();
        await Assert.That(Standing.Stated(Board()).PointOf(Board().Spawns[0])).IsEqualTo(new Pt(-20, 0, -20));
    }

    [Test]
    public async Task A_control_point_is_captured_over_its_laid_pad()
    {
        var record = new WorldProvenance();
        record.LayRect(19, 19, 21, 21, 30, 30, PointPiece, StampParts.Pad);
        var standing = new Standing(Board(), record);

        await Assert.That(standing.PadOf(Point)).IsEqualTo(BlockCuboid.FromLast(19, 30, 19, 21, 30, 21));
        await Assert.That(standing.CaptureOf(Point)).IsEqualTo(ObjectiveFootprint.Capture(standing.PadOf(Point)!.Value));
    }

    [Test]
    public async Task A_player_spawns_on_the_laid_pad_and_a_wool_inside_its_own()
    {
        var record = new WorldProvenance();
        record.LayRect(-21, -21, -19, -19, 11, 11, SpawnPiece, StampParts.Pad);
        record.LayRect(39, 39, 41, 41, 14, 14, WoolPiece, StampParts.Pad);
        var standing = new Standing(Board(), record);

        await Assert.That(standing.PointOf(Board().Spawns[0])).IsEqualTo(new Pt(-19.5, 12, -19.5));
        await Assert.That(standing.PointOf(Board().Wools![0])).IsEqualTo(new Pt(40.5, 14, 40.5));
    }

    [Test]
    public async Task A_built_room_without_stated_ground_is_protected_as_the_default_room()
    {
        var record = new WorldProvenance();
        record.LayRect(-21, -21, -19, -19, 11, 11, SpawnPiece, StampParts.Pad);

        await Assert.That(new Standing(Board(), record).ProtectionOf(Board().Spawns[0]).Count).IsEqualTo(1);
        await Assert.That(Standing.Stated(Board()).ProtectionOf(Board().Spawns[0])).IsEmpty();
    }

    [Test]
    public async Task A_built_world_has_build_rules_and_the_height_it_was_built_to()
    {
        var built = new Standing(Board(), new WorldProvenance()) { BuiltHeight = 40 };

        await Assert.That(built.Build).IsNotNull();
        await Assert.That(built.MaxHeight).IsEqualTo(40);
        await Assert.That(Standing.Stated(new MapIntent()).Build).IsNull();
        await Assert.That(Standing.Stated(Board()).Build).IsNotNull().Because("the board is played for a score");
    }
}
