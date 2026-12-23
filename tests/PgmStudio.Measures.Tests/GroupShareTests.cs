using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

/// <summary>Things on flat stone whose top course is 9.</summary>
public sealed class GroupShareTests
{
    private static readonly PieceId Rock = new(PieceKinds.Boulder, "rock", 0);

    private static Space With(PieceId piece, IReadOnlyList<(int X, int Z)> cells, int floor, int top, Action<Minecraft.Anvil.VoxelWorld>? change = null)
    {
        var (world, record) = (SpaceFixtures.World(), SpaceFixtures.Record());
        change?.Invoke(world);
        foreach (var (x, z) in cells)
            for (var y = floor; y <= top; y++) world.SetBlock(x, y, z, Blocks.Cobblestone);
        record.Lay(cells, floor, top, piece);
        return new Space(record, world);
    }

    private static List<(int X, int Y, int Z)> Ring(Space space, PieceId piece, bool bare = false) =>
        [.. GroupShare.Beside(space, new Subject(piece), bare)!.Select(block => block.At)];

    [Test]
    public async Task The_ring_is_the_eight_blocks_round_one_column_and_never_the_block_under_it()
    {
        var ring = Ring(With(Rock, [(0, 0)], 10, 12), Rock);
        await Assert.That(ring).IsEquivalentTo([(-1, 9, -1), (0, 9, -1), (1, 9, -1), (-1, 9, 0), (1, 9, 0), (-1, 9, 1), (0, 9, 1), (1, 9, 1)]);
    }

    [Test]
    public async Task Ground_that_climbs_or_falls_two_blocks_is_read_at_its_top_and_a_deeper_drop_is_left_out()
    {
        var ring = Ring(With(Rock, [(0, 0)], 10, 12, world =>
        {
            world.SetBlock(1, 10, 0, Blocks.Grass);
            for (var y = 8; y <= 9; y++) world.SetBlock(-1, y, 0, Blocks.Air);
            for (var y = 7; y <= 9; y++) world.SetBlock(0, y, 1, Blocks.Air);
        }), Rock);
        await Assert.That(ring).Contains((1, 10, 0)).And.Contains((-1, 7, 0));
        await Assert.That(ring.Any(at => at.X == 0 && at.Z == 1)).IsFalse();
    }

    [Test]
    public async Task An_overhang_has_its_ring_at_the_wall_under_it()
    {
        var space = With(Rock, [(0, 0)], 10, 12);
        for (var x = -2; x <= 2; x++)
            for (var z = -2; z <= 2; z++) space.World!.SetBlock(x, 13, z, Blocks.Cobblestone);
        space.Record.Lay([.. Enumerable.Range(-2, 5).SelectMany(x => Enumerable.Range(-2, 5).Select(z => (x, z)))], 13, 13, Rock);

        await Assert.That(Ring(space, Rock).Count).IsEqualTo(8);
        await Assert.That(Ring(space, Rock).All(at => at.Y == 9)).IsTrue();
    }

    [Test]
    public async Task Plants_are_looked_through_water_and_other_built_things_are_left_out_and_snow_only_where_asked()
    {
        var space = With(Rock, [(0, 0)], 10, 12, world =>
        {
            world.SetBlock(1, 10, 0, Blocks.TallGrass, 1);
            world.SetBlock(-1, 9, 0, Blocks.StationaryWater);
            world.SetBlock(0, 10, 1, Blocks.SnowBlock);
            world.SetBlock(0, 10, -1, Blocks.Planks);
        });
        space.Record.Lay([(0, -1)], 10, 10, new PieceId(PieceKinds.House, "hut", 0));

        await Assert.That(Ring(space, Rock)).Contains((1, 9, 0)).And.Contains((0, 10, 1));
        await Assert.That(Ring(space, Rock).Any(at => (at.X, at.Z) is (-1, 0) or (0, -1))).IsFalse();
        await Assert.That(Ring(space, Rock, bare: true)).Contains((0, 9, 1));
    }

    [Test]
    public async Task Tones_alike_run_from_one_for_the_same_mix_to_zero_for_none_shared()
    {
        BlockRead Of(int id) => new(id, 0, default);
        BlockRead[] mixed = [Of(Blocks.Stone), Of(Blocks.Sand)];

        await Assert.That(GroupShare.ToneShare(mixed, [Of(Blocks.Gravel), Of(Blocks.Sandstone)])).IsEqualTo(1);
        await Assert.That(GroupShare.ToneShare(mixed, [Of(Blocks.Stone)])).IsEqualTo(0.5);
        await Assert.That(GroupShare.ToneShare([Of(Blocks.Planks)], [Of(Blocks.Dirt)])).IsEqualTo(0);
        await Assert.That(GroupShare.ToneShare(mixed, [Of(Blocks.Grass)])).IsEqualTo(0);
        await Assert.That(GroupShare.ToneShare(mixed, [Of(Blocks.Bedrock)])).IsNull();
    }
}
