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

    /// <summary>The pad's square of <paramref name="blockId"/>, one course, centred on its frame's origin.</summary>
    public static Stamp Pad(int size, int blockId, int data)
    {
        return new Stamp([StampPart.Of(PadPart, ObjectiveFootprint.Centred(0, 0, size, size).Box(0, 0).Blocks(), blockId, data)]);
    }

    /// <summary>Where the pad's frame origin lands: the centre column of its square.</summary>
    public static (int X, int Z) Anchor(SpawnPad pad) => new ColumnRect(pad.MinX, pad.MinZ, pad.MinX + pad.Size, pad.MinZ + pad.Size).Centre;

    /// <summary>Lays the pad unclaimed into the floor course <paramref name="floorY"/> and answers the point it resolves to.</summary>
    public static PlacedPad Lay(VoxelWorld world, SpawnPad pad, int floorY, int blockId, int data)
    {
        var (x, z) = Anchor(pad);
        Placer.Place(world, null, Pad(pad.Size, blockId, data), new Placement(null, ProvenancePass.Structure, x, z, new Height.Absolute(floorY)));
        return new PlacedPad(pad.CenterX, floorY + 1, pad.CenterZ);
    }
}
