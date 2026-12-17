using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>The blocks a thing's builder sets, read back over the world they land in, until the placer lays them.</summary>
public sealed class Laying(VoxelWorld world)
{
    private readonly Dictionary<(int X, int Y, int Z), (int Id, int Data)> _set = [];
    private readonly List<(int X, int Y, int Z)> _order = [];

    /// <summary>The block at x, y, z: the one set here, else the world's.</summary>
    public (int Id, int Data) GetBlock(int x, int y, int z) =>
        _set.TryGetValue((x, y, z), out var block) ? block : world.GetBlock(x, y, z);

    /// <summary>Sets the block at x, y, z, refusing a course outside the world as the world does.</summary>
    public void Set(int x, int y, int z, int id, int data = 0)
    {
        if (y is < 0 or >= VoxelWorld.MaxHeight) throw new ArgumentOutOfRangeException(nameof(y), y, "y must be 0..255");
        if (!_set.ContainsKey((x, y, z))) _order.Add((x, y, z));
        _set[(x, y, z)] = (id, data & 0xF);
    }

    /// <summary>Lays every block set so far through the placer as one part named <paramref name="part"/>, and starts empty.</summary>
    public void Lay(string part)
    {
        if (_order.Count == 0) return;
        var blocks = _order.Select(at => new LaidBlock(at.X, at.Y, at.Z, _set[at].Id, _set[at].Data)).ToList();
        _set.Clear();
        _order.Clear();
        Placer.Place(world, null, new Stamp([new StampPart(part, blocks)]),
            new Placement(null, ProvenancePass.Ground, 0, 0, new Height.Absolute(0)));
    }
}
