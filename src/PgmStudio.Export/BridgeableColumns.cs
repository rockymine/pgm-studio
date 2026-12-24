using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Pgm;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Scan;

namespace PgmStudio.Export;

/// <summary>The columns a world's map document opens to bridging, as <see cref="Editability"/> answers them.</summary>
public static class BridgeableColumns
{
    /// <summary>The bridgeable columns of a world the studio has just built, read off its blocks.</summary>
    public static HashSet<Column> Of(VoxelWorld world, Dictionary<string, object?> doc, int margin = 16)
        => [.. Zones(world, doc, margin).BridgeableCells()];

    /// <summary>The whole edit pass over a world the studio has just built, for a caller that asks more of a
    /// column than whether it is bridged.</summary>
    public static Editability.Result Zones(VoxelWorld world, Dictionary<string, object?> doc, int margin = 16)
    {
        var y0 = new HashSet<Column>();
        var marks = new HashSet<Column>();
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
                if (FeatureExtractors.IsFloorMark(floor.Id)) marks.Add((x, z));
            }
        }
        return Editability.Compute(doc, y0, over, floorMarks: marks);
    }
}
