using fNbt;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What the structures of a match are built of, each facing north in its own frame.</summary>
public static class StructureRecipes
{
    /// <summary>A pad of one course, in its material or else in wool of its colour.</summary>
    public static Stamp Pad(PadSettings pad, BlockState? material) =>
        new([PadOf(StampParts.Pad, pad.Size, material ?? TeamColours.Dyed(Blocks.Wool, pad.Color!))]);

    /// <summary>One course of <paramref name="block"/>, <paramref name="size"/> blocks square, as the part <paramref name="name"/>.</summary>
    public static StampPart PadOf(string name, int size, BlockState block) =>
        StampPart.Of(name, ObjectiveFootprint.Centred(0, 0, size, size).Box(0, 0).Blocks(), block);

    /// <summary>A cube of iron.</summary>
    public static Stamp IronCube(CubeSettings cube) =>
        new([StampPart.Of(StampParts.Cube, ObjectiveFootprint.Centred(0, 0, cube.Size, cube.Size).Box(0, cube.Size - 1).Blocks(), Blocks.IronBlock)]);

    /// <summary>An approach wall: bedrock in each column from its floor up to one level top.</summary>
    public static Stamp Wall(WallSettings wall) =>
        new([StampPart.Of(StampParts.Wall, wall.Columns.SelectMany(column =>
            Enumerable.Range(column.Course, Math.Max(0, wall.Top + 1 - column.Course)).Select(y => new BlockPlace(column.At.X, y, column.At.Z))), Blocks.Bedrock)]);

    /// <summary>An entrance line: redstone wire with a torch at each end, and one torch where the ends are one block.</summary>
    public static Stamp RedstoneLine(LineSettings line)
    {
        List<Column> cells = line.From == line.To ? [line.From] : [.. Shape.Line([line.From, line.To], 0.5).Cells()];
        return new Stamp([new StampPart(StampParts.Line, [.. cells.Select((cell, at) => at == 0 || at == cells.Count - 1
            ? new LaidBlock(cell.X, 0, cell.Z, Blocks.RedstoneTorch, 0)
            : new LaidBlock(cell.X, 0, cell.Z, Blocks.RedstoneWire, Blocks.RedstoneFullPower))])]);
    }

    /// <summary>A flag's standing banner, turned to its yaw.</summary>
    public static Stamp Banner(BannerSettings banner) =>
        new([new StampPart(StampParts.Banner, [new LaidBlock(0, 0, 0, Blocks.StandingBanner, BlockGeometry.Standing(banner.Yaw ?? 0))],
        [
            new NbtCompound
            {
                new NbtString("id", "Banner"), new NbtInt("x", 0), new NbtInt("y", 0), new NbtInt("z", 0),
                new NbtInt("Base", WoolColors.DyeDamageOf(banner.Color)), new NbtList("Patterns", NbtTagType.Compound),
            },
        ])]);

    /// <summary>What a wool is placed on, its back to the north: pedestal, open cell, glass cap and sign.</summary>
    public static Stamp WoolMonument(WoolMonumentSettings monument)
    {
        var chat = SignRecipe.ChatColor(monument.Color);
        return new Stamp([
            .. SignRecipe.Holder(StampParts.Pedestal, StampParts.Sign,
                [new SignLine("Place the"), new SignLine(WoolColors.Label(monument.Color), chat, Bold: true), new SignLine("Wool", chat), new SignLine("here!")]),
            StampPart.Of(StampParts.Cap, [(0, 2, 0)], TeamColours.Dyed(Blocks.StainedGlass, monument.Color)),
        ]);
    }
}
