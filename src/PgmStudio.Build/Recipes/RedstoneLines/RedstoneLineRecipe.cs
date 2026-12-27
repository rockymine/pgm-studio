using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using fNbt;

namespace PgmStudio.Build.Recipes.RedstoneLines;

/// <summary>What an entrance line is laid from.</summary>
public static class RedstoneLineRecipe
{
    /// <summary>An entrance line: redstone wire with a torch at each end, and one torch where the ends are one block.</summary>
    public static Stamp Build(LineSettings line)
    {
        List<Column> cells = line.From == line.To ? [line.From] : [.. Shape.Line([line.From, line.To], 0.5).Cells()];
        return new Stamp([new StampPart(StampParts.Line, [.. cells.Select((cell, at) => at == 0 || at == cells.Count - 1
            ? new LaidBlock(cell.X, 0, cell.Z, Blocks.RedstoneTorch, 0)
            : new LaidBlock(cell.X, 0, cell.Z, Blocks.RedstoneWire, Blocks.RedstoneFullPower))])]);
    }
}
