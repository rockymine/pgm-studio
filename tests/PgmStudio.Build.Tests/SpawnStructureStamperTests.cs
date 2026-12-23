using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Tests;

/// <summary>The building of a spawn, over a 10×10 piece centred on (0,0) with its floor at 64 and its door to the north.</summary>
public sealed class SpawnStructureStamperTests
{
    private static readonly PieceId Spawn = new("spawn", "red", 0);

    private static RoomFrame Baseline() => RoomFrames.Resolve(new ColumnRect(-5, -5, 5, 5), new ColumnRect(-4, -4, 4, 4), shellBound: true, 0, 0, [new AskedDoor(Side.North)], spawn: true, out _)!;

    [Test]
    public async Task A_joined_wing_is_built_onto_the_room()
    {
        var frame = Baseline();
        Wing[] wings = [new(frame.Footprint), new(ColumnRect.FromLast(frame.MaxX, -2, frame.MaxX + 3, 2))];
        var alone = new VoxelWorld();
        SpawnStructureStamper.StampShell(alone, new SpawnStructure { Frame = frame, FloorY = 64, TeamColor = 11 }, new WorldProvenance(), Spawn);
        var joined = new VoxelWorld();
        SpawnStructureStamper.StampShell(joined, new SpawnStructure { Frame = frame, FloorY = 64, TeamColor = 11, Wings = wings }, new WorldProvenance(), Spawn);

        var farWall = (X: frame.MaxX + 3, Y: 65, Z: 0);
        await Assert.That(alone.GetBlock(farWall.X, farWall.Y, farWall.Z).Item1).IsEqualTo(Blocks.Air);
        await Assert.That(joined.GetBlock(farWall.X, farWall.Y, farWall.Z).Item1).IsNotEqualTo(Blocks.Air)
            .Because("the joined wing's far wall stands");
    }
}
