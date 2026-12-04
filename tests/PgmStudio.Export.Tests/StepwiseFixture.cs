using PgmStudio.Domain;
using PgmStudio.Geom;

namespace PgmStudio.Export.Tests;

/// <summary>A stepwise ground made in memory: a 40 × 40 plate whose top course is 4, then a review mark, then a
/// bedrock box over its middle — walls on the ring x, z = ±4 from course 5 to 15, a bedrock roof at 15 under one
/// course of stone, the hollow inside it standing on the plate, and a three-wide opening in its +x wall. Block 36
/// replaces the bedrock under (8, 8).</summary>
internal static class StepwiseFixture
{
    public const int Air = 0, Stone = 1, Bedrock = 2, Unbreakable = 3, Wool = 4;

    public static readonly GroundSpace Hall = new("hall", new BlockBox(-3, 3, -3, 3, 5, 3));

    public static StepwiseGround Boxed()
    {
        var (origin, size) = ((-20, 0, -20), (40, 24, 40));
        byte[] Plate()
        {
            var blocks = new byte[size.Item1 * size.Item2 * size.Item3];
            for (var x = -20; x < 20; x++)
                for (var z = -20; z < 20; z++)
                {
                    Set(blocks, x, 0, z, Bedrock);
                    for (var y = 1; y <= 4; y++) Set(blocks, x, y, z, Stone);
                }
            return blocks;
        }

        var plate = Plate();
        var marked = Plate();
        Set(marked, 0, 5, 0, Wool);
        var boxed = Plate();
        for (var x = -4; x <= 4; x++)
            for (var z = -4; z <= 4; z++)
            {
                var wall = Math.Abs(x) == 4 || Math.Abs(z) == 4;
                for (var y = 5; y <= 15; y++)
                    if (wall || y == 15) Set(boxed, x, y, z, Bedrock);
                Set(boxed, x, 16, z, Stone);
            }
        for (var z = -1; z <= 1; z++)
            for (var y = 5; y <= 7; y++) Set(boxed, 4, y, z, Air);
        Set(boxed, 8, 0, 8, Unbreakable);

        var board = new StepwiseBoard("boxed", null, 0, 0, new BlockRect(origin.Item1, origin.Item3,
            origin.Item1 + size.Item1, origin.Item3 + size.Item3), origin.Item2, size.Item2, []);
        return new StepwiseGround(board, [(0, 0), (1, 0), (7, 0), (36, 0), (35, 14)],
            [new StepBlocks("1 the plate", StepBlocks.Ground, plate),
             new StepBlocks("2 a mark", StepBlocks.Marks, marked),
             new StepBlocks("3 the box", StepBlocks.Ground, boxed)]);

        void Set(byte[] blocks, int x, int y, int z, int index) =>
            blocks[((x - origin.Item1) * size.Item3 + (z - origin.Item3)) * size.Item2 + y] = (byte)index;
    }
}
