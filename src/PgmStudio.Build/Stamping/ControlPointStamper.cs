using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Stamping;

/// <summary>
/// Stamps the CP/KotH objective: a flat pad of coloured clay, square or round, level, set into the terrain
/// rather than standing over it.
///
/// <para><b>The one rule that separates it from every other objective stamper.</b> A destroyable and a core
/// <em>float</em> — the gap is what a raid has to climb and what a core's lava falls through. A hill is the
/// opposite: it is ground, and a player has to be able to stand on it, so the pad replaces the top course of
/// the terrain and the capture volume is the air immediately above. A hill stamped with a float is a hill
/// nobody can capture.</para>
///
/// <para>The pad is laid at one height across its whole footprint, because the progress display is drawn as
/// a pie about the centre of the blocks PGM finds, and a pad that follows a slope draws that pie across
/// several courses. Where the ground falls away under it the pad skirts down to meet it, so it reads as a
/// plinth cut into the hillside rather than a sheet hanging off one.</para>
/// </summary>
public static class ControlPointStamper
{
    /// <summary>How far the skirt will chase falling ground before it stops. A pad on a lip has a side or
    /// two of skirt, which is what the corpus's own plinths look like; a pad drawn over a cliff would
    /// otherwise build a tower down to the void, so the fall is bounded and the rest is left as it is.</summary>
    public const int MaxSkirt = 8;

    /// <summary>The part name of the pad's top course.</summary>
    public const string PadPart = "pad";

    /// <summary>The part name of the cleared air a player captures in.</summary>
    public const string AirPart = "air";

    /// <summary>The part name of the courses under the pad down to the ground.</summary>
    public const string SkirtPart = "skirt";

    /// <summary>The volume a player captures in: the pad's box, <paramref name="height"/> courses tall from the pad up.</summary>
    public static BlockCuboid Capture(BlockCuboid pad, int height = ObjectiveDefaults.ControlPointCaptureHeight) =>
        pad with { MaxY = pad.MinY + Math.Max(1, height) };

    /// <summary>A square or round pad of <paramref name="material"/>, the air over it cleared, <paramref name="height"/> courses in all.</summary>
    public static Stamp Pad(int size, bool round, int material = Blocks.StainedClay, int color = 0,
                            int height = ObjectiveDefaults.ControlPointCaptureHeight)
    {
        var (width, depth) = ObjectiveFootprint.ControlPoint(size);
        var cells = Cells(ObjectiveFootprint.Centred(0, 0, width, depth).Box(0, 0), round).ToList();
        return new Stamp([
            StampPart.Of(PadPart, cells.Select(cell => (cell.X, 0, cell.Z)), material, color),
            StampPart.Of(AirPart, cells.SelectMany(cell => Enumerable.Range(1, Math.Max(1, height) - 1).Select(y => (cell.X, y, cell.Z))), Blocks.Air),
        ]);
    }

    /// <summary>Under each pad column at <paramref name="padY"/>, the courses down to its ground, at most <see cref="MaxSkirt"/>.</summary>
    public static Stamp Skirt(IEnumerable<(int X, int Z)> pad, int padY, (int X, int Z) anchor,
                              IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int material = Blocks.StainedClay, int color = 0)
    {
        var blocks = new List<(int X, int Y, int Z)>();
        foreach (var (x, z) in pad)
        {
            var groundTop = surfaceTop.TryGetValue((x, z), out var top) ? top - 1 : padY;
            for (var y = padY - 1; y > groundTop && y >= padY - MaxSkirt; y--)
                blocks.Add((x - anchor.X, y - padY, z - anchor.Z));
        }
        return new Stamp([StampPart.Of(SkirtPart, blocks, material, color)]);
    }

    /// <summary>The columns a pad over <paramref name="box"/> covers: every one of its footprint, or where
    /// <paramref name="round"/> the ones whose middle lies within the disc inscribed in it.</summary>
    public static IEnumerable<(int X, int Z)> Cells(BlockCuboid box, bool round)
    {
        double cx = (box.MinX + box.MaxX) / 2.0, cz = (box.MinZ + box.MaxZ) / 2.0;
        var radius = (box.Width) / 2.0;
        for (var x = box.MinX; x < box.MaxX; x++)
        for (var z = box.MinZ; z < box.MaxZ; z++)
        {
            double dx = x + 0.5 - cx, dz = z + 0.5 - cz;
            if (!round || dx * dx + dz * dz <= radius * radius) yield return (x, z);
        }
    }
}
