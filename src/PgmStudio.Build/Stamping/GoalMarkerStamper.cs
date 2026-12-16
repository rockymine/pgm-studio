using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;
namespace PgmStudio.Build.Stamping;

/// <summary>The sky marker: a small wool cube floating over the build ceiling above a wool room, destroyable, core or capture point.</summary>
public static class GoalMarkerStamper
{
    /// <summary>Cube edge, in blocks.</summary>
    public const int Size = 3;

    /// <summary>The part name of a sky marker.</summary>
    public const string MarkerPart = "marker";

    /// <summary>The thing kind a sky marker is owned as, beside the goal it marks.</summary>
    public const string Kind = "marker";

    /// <summary>The box a marker centred on the column over <paramref name="floorY"/> fills.</summary>
    public static BlockCuboid Box(int centerX, int centerZ, int floorY)
    {
        const int half = Size / 2;
        return BlockCuboid.FromLast(centerX - half, floorY, centerZ - half,
                            centerX + half, floorY + Size - 1, centerZ + half);
    }

    /// <summary>The marker of <paramref name="goal"/>, a wool cube in <paramref name="woolDamage"/>; empty outside the world.</summary>
    public static Stamp Marker(StampId? goal, int centerX, int centerZ, int floorY, int woolDamage) =>
        new(goal is { } owner ? new StampId(Kind, $"{owner.Kind}:{owner.Unit}", owner.Image) : null, ProvenancePass.Structure,
            floorY < 0 || floorY + Size > VoxelWorld.MaxHeight ? []
                : [StampPart.Of(MarkerPart, Box(centerX, centerZ, floorY).Blocks(), Blocks.Wool, woolDamage)],
            Aloft: true);
}
