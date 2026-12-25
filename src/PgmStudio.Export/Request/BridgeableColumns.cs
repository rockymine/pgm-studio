using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Pgm;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Export;

/// <summary>The columns a world's map document opens to bridging, as <see cref="Editability"/> answers them.</summary>
public static class BridgeableColumns
{
    /// <summary>The whole edit pass over a world the studio has just built.</summary>
    public static Editability.Result Zones(VoxelWorld world, Dictionary<string, object?> doc, int margin = 16, WorldProvenance? record = null)
    {
        var y0 = new HashSet<Column>();
        var marks = new HashSet<Column>();
        var water = new List<Column>();
        var over = Editability.RegionBbox(doc, margin);
        foreach (var (chunkX, chunkZ) in world.ChunkCoords)
        {
            var chunk = ColumnRect.FromSize(chunkX * 16, chunkZ * 16, 16, 16);
            over = over.Around(chunk.Grown(margin));
            foreach (var (x, z) in chunk.Cells())
            {
                var floor = BlockRead.Of(world, x, 0, z);
                if (floor.IsAir) continue;
                y0.Add((x, z));
                if (record is not null && Extent.Flooded(record, x, 0, z)) water.Add((x, z));
                if (BlockGroups.IsFloorMark(floor.Id)) marks.Add((x, z));
            }
        }
        return Editability.Compute(doc, y0, over, floorMarks: marks, water: Columns.Of(water));
    }
}
