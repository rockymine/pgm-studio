using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm;

namespace PgmStudio.Export;

/// <summary>What a map deletes at load through a destroyable that a mode turns to air at zero seconds.</summary>
public static class PhantomErasure
{
    /// <summary>The blocks erased at load; a material or a region that cannot be read erases none.</summary>
    public static ErasedBlocks From(MapXml map)
    {
        var volumes = new List<(BlockCuboid, IReadOnlyList<(int Id, int? Data)>)>();

        foreach (var destroyable in map.Destroyables)
        {
            if (destroyable.Phantom != PhantomKind.BlockSwap) continue;

            var modes = destroyable.ModeChanges
                ? map.Modes
                : map.Modes.Where(m => destroyable.Modes?.Contains(m.Id) == true);
            if (!modes.Any(m => ErasesToAir(m))) continue;

            var match = Blocks.Matching(destroyable.Materials);
            if (match.Count == 0) continue;

            if (!map.Regions.TryGetValue(destroyable.RegionId, out var region)) continue;
            foreach (var box in RegionBoxes.Of(map.Regions, region)) volumes.Add((box, match));
        }
        return volumes.Count == 0 ? ErasedBlocks.None : new ErasedBlocks(volumes);
    }

    private static bool ErasesToAir(ObjectiveMode mode) =>
        mode.Material.Trim().Equals("air", StringComparison.OrdinalIgnoreCase) && IsZeroDuration(mode.After);

    private static bool IsZeroDuration(string after)
    {
        var text = after.Trim().TrimStart('P', 'T').TrimEnd('s', 'S', 'm', 'M', 'h', 'H', 'd', 'D');
        return text.Length == 0 || (double.TryParse(text, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var value) && value == 0);
    }
}
