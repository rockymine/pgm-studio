using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

/// <summary>Flat ground of courses 0 to 9 over a 21 by 21 board, as a record, built blocks and walked ground.</summary>
internal static class SpaceFixtures
{
    public static WorldProvenance Record()
    {
        var record = new WorldProvenance();
        record.ClaimRect(-10, -10, 10, 10, 0, 9);
        return record;
    }

    public static VoxelWorld World()
    {
        var world = new VoxelWorld();
        for (var x = -10; x <= 10; x++)
            for (var z = -10; z <= 10; z++)
                for (var y = 0; y <= 9; y++)
                    world.SetBlock(x, y, z, Blocks.Stone);
        return world;
    }

    public static WalkGround Ground(Func<int, int, bool>? open = null)
    {
        var places = new HashSet<WalkPlace>();
        for (var x = -10; x <= 10; x++)
            for (var z = -10; z <= 10; z++)
                if (open?.Invoke(x, z) ?? true)
                    places.Add(new WalkPlace(x, z, 9));
        return new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(-10, -10, 21, 21));
    }
}
