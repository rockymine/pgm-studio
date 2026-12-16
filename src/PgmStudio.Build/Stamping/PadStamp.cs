using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>Where something entered the world: the pad's centre and the course above it, which is what the
/// exported element names (<c>WX5</c>). What the pad <em>is</em> — a spawn, a wool, a generator's ground — is
/// the caller's, and the caller already knows it.</summary>
public sealed record PlacedPad(double CenterX, int Y, double CenterZ);

/// <summary>
/// Laying a <see cref="SpawnPad"/>: one square of a stated block at the floor course, and the point that
/// square resolves to.
///
/// <para><b>Into the floor rather than onto it.</b> A pad replaces the course a player stands on, so a wool
/// is broken out of the ground rather than picked up off it and a generator's stack lands on the marked block
/// rather than on a step.</para>
/// </summary>
public static class PadStamp
{
    /// <summary>The pad's one part name.</summary>
    public const string PadPart = "pad";

    /// <summary>The pad's square of <paramref name="blockId"/> laid into the floor course <paramref name="floorY"/>.</summary>
    public static Stamp Pad(StampId? owner, SpawnPad pad, int floorY, int blockId, int data) =>
        new(owner, ProvenancePass.Structure,
            [StampPart.Of(PadPart, new ColumnRect(pad.MinX, pad.MinZ, pad.MinX + pad.Size, pad.MinZ + pad.Size)
                .Box(floorY, floorY).Blocks(), blockId, data)]);

    /// <summary>Lays the pad unclaimed and answers the point it resolves to.</summary>
    public static PlacedPad Lay(VoxelWorld world, SpawnPad pad, int floorY, int blockId, int data)
    {
        Placer.Place(world, null, Pad(null, pad, floorY, blockId, data));
        return new PlacedPad(pad.CenterX, floorY + 1, pad.CenterZ);
    }
}
