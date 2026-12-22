using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>Every listed block whose data states a direction, turned through the eight turns of a team image.</summary>
public class TurnedBlockTests
{
    private static readonly Turn[] EveryTurn = Enum.GetValues<Turn>();

    private static readonly DataMeaning[] WithoutDirection =
        [DataMeaning.None, DataMeaning.Half, DataMeaning.Level, DataMeaning.Growth, DataMeaning.Power, DataMeaning.State];

    private static readonly (int X, int Z) East = (1, 0), West = (-1, 0), South = (0, 1), North = (0, -1);

    private static IEnumerable<(int Id, DataMeaning Meaning, int Data)> EveryBlock() =>
        Blocks.All.Select(block => (block.Id, block.Meaning)).Distinct()
            .SelectMany(block => Enumerable.Range(0, 16).Select(data => (block.Id, block.Meaning, data)));

    /// <summary>The directions a data value states, each a way the block points, opens to, runs along or is closed on.</summary>
    private static (int X, int Z)[] Stated(DataMeaning meaning, int data) => meaning switch
    {
        DataMeaning.Axis => (data & 12) switch { 4 => [East, West], 8 => [North, South], _ => [] },
        DataMeaning.PillarAxis => data switch { 3 => [East, West], 4 => [North, South], _ => [] },
        DataMeaning.PortalAxis => data switch { 1 => [East, West], 2 => [North, South], _ => [] },
        DataMeaning.Stair => [(data & 3) switch { 0 => East, 1 => West, 2 => South, _ => North }],
        DataMeaning.Front => (data & 7) switch { 2 => [North], 3 => [South], 4 => [West], 5 => [East], _ => [] },
        DataMeaning.Facing => [(data & 3) switch { 0 => South, 1 => West, 2 => North, _ => East }],
        DataMeaning.Mount => (data & 7) switch { 1 => [East], 2 => [West], 3 => [South], 4 => [North], _ => [] },
        DataMeaning.Lever => (data & 7) switch
        {
            1 => [East], 2 => [West], 3 => [South], 4 => [North], 5 or 7 => [North, South], _ => [East, West],
        },
        DataMeaning.Door when data < 8 => [(data & 3) switch { 0 => East, 1 => South, 2 => West, _ => North }],
        DataMeaning.Trapdoor => [(data & 3) switch { 0 => South, 1 => North, 2 => East, _ => West }],
        DataMeaning.Rail => Rail(data),
        DataMeaning.PoweredRail => (data & 7) < 6 ? Rail(data & 7) : [],
        DataMeaning.Rotation => [Step(data)],
        DataMeaning.Vine => [.. new[] { South, West, North, East }.Where((_, bit) => (data & (1 << bit)) != 0)],
        DataMeaning.CapFaces => data switch
        {
            1 => [North, West], 2 => [North], 3 => [North, East], 4 => [West], 6 => [East],
            7 => [South, West], 8 => [South], 9 => [South, East], _ => [],
        },
        _ => [],
    };

    private static (int X, int Z)[] Rail(int data) => data switch
    {
        0 => [North, South], 1 => [East, West], 2 => [East], 3 => [West], 4 => [North], 5 => [South],
        6 => [South, East], 7 => [South, West], 8 => [North, West], 9 => [North, East], _ => [],
    };

    private static (int X, int Z) Step(int data)
    {
        var angle = data * Math.PI / 8;
        return ((int)Math.Round(-100 * Math.Sin(angle)), (int)Math.Round(100 * Math.Cos(angle)));
    }

    [Test]
    public async Task Every_direction_a_block_states_is_sent_where_the_turn_sends_it()
    {
        var wrong = new List<string>();
        foreach (var (id, meaning, data) in EveryBlock())
            foreach (var turn in EveryTurn)
            {
                var turned = BlockGeometry.Turned(id, data, turn);
                var expected = Stated(meaning, data).Select(side => turn.Direction(side.X, side.Z)).ToHashSet();
                if (!expected.SetEquals(Stated(meaning, turned))) wrong.Add($"{id}:{data} {turn} gives {turned}");
            }

        await Assert.That(wrong).IsEmpty();
    }

    [Test]
    public async Task Turning_by_two_turns_is_turning_by_the_one_they_combine_to()
    {
        var wrong = new List<string>();
        foreach (var (id, _, data) in EveryBlock())
            foreach (var first in EveryTurn)
                foreach (var second in EveryTurn)
                {
                    var one = first.Then(second);
                    if (BlockGeometry.Turned(id, BlockGeometry.Turned(id, data, first), second) != BlockGeometry.Turned(id, data, one))
                        wrong.Add($"{id}:{data} {first} then {second}");
                }

        await Assert.That(wrong).IsEmpty();
    }

    /// <summary>The bits beside the direction: a stair upside down, an open gate, a powered rail, a kind of anvil.</summary>
    [Test]
    [Arguments(53, 4)]
    [Arguments(96, 12)]
    [Arguments(107, 4)]
    [Arguments(27, 8)]
    [Arguments(29, 8)]
    [Arguments(77, 8)]
    [Arguments(26, 12)]
    [Arguments(145, 12)]
    [Arguments(170, 3)]
    public async Task The_bits_beside_the_direction_stay(int id, int bits)
    {
        foreach (var turn in EveryTurn)
            foreach (var data in Enumerable.Range(0, 16))
                await Assert.That((id, data, turn, BlockGeometry.Turned(id, data, turn) & bits)).IsEqualTo((id, data, turn, data & bits));
    }

    [Test]
    public async Task A_block_without_a_direction_keeps_its_data()
    {
        foreach (var (id, meaning, data) in EveryBlock().Where(block => WithoutDirection.Contains(block.Meaning)))
            foreach (var turn in EveryTurn)
                await Assert.That((id, meaning, data, BlockGeometry.Turned(id, data, turn))).IsEqualTo((id, meaning, data, data));
    }

    /// <summary>A door's hinge stands left or right of the way it faces, so a mirror moves it to the other hand.</summary>
    [Test]
    public async Task A_door_keeps_its_hinge_on_the_same_post_in_every_image()
    {
        foreach (var turn in EveryTurn)
            foreach (var facing in Enumerable.Range(0, 4))
                foreach (var hinge in new[] { 8, 9 })
                {
                    var post = Post(facing, hinge);
                    var (lower, upper) = (BlockGeometry.Turned(64, facing, turn), BlockGeometry.Turned(64, hinge, turn));
                    await Assert.That((turn, facing, hinge, Post(lower, upper))).IsEqualTo((turn, facing, hinge, turn.Direction(post.X, post.Z)));
                }

        static (int X, int Z) Post(int lower, int upper)
        {
            var (x, z) = Stated(DataMeaning.Door, lower)[0];
            return (upper & 1) == 0 ? (z, -x) : (-z, x);
        }
    }
}
