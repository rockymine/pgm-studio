using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;

namespace PgmStudio.Build.Tests;

/// <summary>
/// Every seeded house in its paint, stamped over one footprint, pinned block for block. A deliberate change to
/// how an existing one stamps re-records the digests here.
/// </summary>
public sealed class SeededHouseStampTests
{
    private const int FloorY = 64, Width = 11, Depth = 9;

    private static readonly Dictionary<string, ulong> Pinned = new()
    {
        ["acacia-log-checkered-house"] = 0x3B3710F3E43912EFUL,
        ["brick-roofed-sandstone-house"] = 0xA6FD0BEE5BF01698UL,
        ["oak-and-spruce-timbered-house"] = 0x81590AF9580E4B58UL,
        ["jungle-trimmed-stilt-house"] = 0x61F5C47C7917ABC4UL,
        ["spruce-roofed-stone-cottage"] = 0x5896CF83A146D839UL,
        ["spruce-roofed-stone-longhouse"] = 0x9EC2D0D5690D7665UL,
        ["stone-and-sandstone-townhouse"] = 0x6824219273CC56F2UL,
        ["black-clay-and-dark-oak-house"] = 0x87757BF7E7C5F374UL,
        ["wool-shell"] = 0x09BF9E1D28F6F326UL,
        ["spawn-shell"] = 0x09BF9E1D28F6F326UL,
    };

    /// <summary>An FNV-1a digest of every block in the box a stamp can reach, position and block both.</summary>
    internal static ulong Digest(HouseStyle style, IReadOnlyList<PaintRuleJson> paint)
    {
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, Width, Depth)), FloorY, style,
                           doors: [new RoomDoor(Side.North, Width / 2, 1)], paint: paint);
        var hash = 14695981039346656037UL;
        void Mix(int value)
        {
            hash ^= (uint)value;
            hash *= 1099511628211UL;
        }
        for (var x = -6; x < Width + 6; x++)
            for (var z = -6; z < Depth + 6; z++)
                for (var y = FloorY - 8; y < FloorY + 48; y++)
                {
                    var (id, data) = world.GetBlock(x, y, z);
                    if (id == 0) continue;
                    Mix(x); Mix(y); Mix(z); Mix(id); Mix(data);
                }
        return hash;
    }

    [Test]
    public async Task Every_seeded_house_stamps_the_blocks_it_always_did()
    {
        var moved = SeededHouses.All
            .Select(house => (house.Name, Digest: Digest(house.Style, SeedFolder.HousePaint(house.Name))))
            .Append((Name: "wool-shell", Digest: Digest(RoomShell.Wool.Style, RoomShell.Wool.Paint)))
            .Append((Name: "spawn-shell", Digest: Digest(RoomShell.Spawn.Style, RoomShell.Spawn.Paint)))
            .Where(house => Pinned[house.Name] != house.Digest)
            .Select(house => $"{house.Name} = 0x{house.Digest:X16}UL")
            .ToList();

        await Assert.That(moved).IsEmpty();
    }
}
