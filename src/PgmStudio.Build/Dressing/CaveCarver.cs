using PgmStudio.Build.Stamping;
using PgmStudio.Geom.Relief;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Dressing;

/// <summary>
/// Cuts a board's carves into its built world after the paint, so a cave's walls are the theme's fill, and dresses
/// what it cut: floors of gravel, andesite, clay and cobble, a mushroom here
/// and there, stalactites from the roof and ore in the faces. A carve never cuts water, the block under water,
/// bedrock or a course a stamp or a thing holds, so an opening cut beside a wall stays open where the wall holds
/// only the courses over it. Every draw is hashed at the folded cell, so the halves of a mirrored
/// board are dressed alike.
/// </summary>
public static class CaveCarver
{
    /// <summary>The headroom a stalactite always leaves under it, so a passage stays one a player walks.</summary>
    private const int StandingRoom = 2;

    private const int CobblestoneWall = 139, BrownMushroom = 39, RedMushroom = 40, CoalOre = 16, IronOre = 15;

    private static readonly (int Id, int Data)[] Floors =
        [(Blocks.Gravel, 0), (Blocks.Gravel, 0), (Blocks.Stone, 5), (Blocks.Clay, 0), (Blocks.Cobblestone, 0)];

    /// <summary>Cuts one carve and dresses it where it asks, answering how many blocks were emptied.</summary>
    /// <param name="world">The world cut into.</param>
    /// <param name="record">The record its step is appended to.</param>
    /// <param name="piece">The carve's piece.</param>
    /// <param name="carve">What it cuts.</param>
    /// <param name="groundTop">The first course of air over a column's terrain.</param>
    /// <param name="held">Whether a stamp or a thing laid a block, which stays.</param>
    /// <param name="fold">A cell's member of its orbit, where the draws are made.</param>
    public static int Carve(VoxelWorld world, WorldProvenance record, PieceId piece, CarveSpec carve, Func<int, int, int?> groundTop,
                            Func<int, int, int, bool> held, Func<int, int, (int X, int Z)> fold)
    {
        var cut = Carves.Cut(carve, groundTop);
        var laying = new Laying(world);
        var opened = new List<(int X, int Y, int Z)>();
        foreach (var (x, y, z) in cut.Air)
        {
            if (y <= 0 || held(x, y, z)) continue;
            var (id, _) = laying.GetBlock(x, y, z);
            if (id is Blocks.Air or Blocks.Bedrock or Blocks.Water or Blocks.StationaryWater
                   or Blocks.Lava or Blocks.StationaryLava) continue;
            if (laying.GetBlock(x, y + 1, z).Id is Blocks.Water or Blocks.StationaryWater) continue;
            laying.Set(piece, x, y, z, Blocks.Air);
            opened.Add((x, y, z));
        }
        if (carve.Dress) Dress(laying, piece, opened, carve.Seed, fold);
        foreach (var (x, y, z, data) in cut.Ladders)
            if (!held(x, y, z) && laying.GetBlock(x, y, z).Id == Blocks.Air && laying.GetBlock(x, y, z + 1).Id != Blocks.Air)
                laying.Set(piece, x, y, z, Blocks.Ladder, data);
        laying.Lay(record, BuildOperations.Change);
        return opened.Count;
    }

    private static void Dress(Laying laying, PieceId piece, List<(int X, int Y, int Z)> opened, int seed, Func<int, int, (int X, int Z)> fold)
    {
        double Draw(int x, int y, int z, int row)
        {
            var (foldX, foldZ) = fold(x, z);
            return ValueNoise.Hash(foldX * 31 + y, foldZ * 17 + row, seed);
        }
        bool Solid(int x, int y, int z) => laying.GetBlock(x, y, z).Id is not (Blocks.Air or Blocks.Water or Blocks.StationaryWater);

        foreach (var (x, y, z) in opened)
        {
            if (laying.GetBlock(x, y, z).Id != Blocks.Air) continue;
            var below = laying.GetBlock(x, y - 1, z).Id;
            if (below is not (Blocks.Air or Blocks.Bedrock or Blocks.Water or Blocks.StationaryWater or Blocks.Ladder))
            {
                var floor = Floors[(int)(Draw(x, y, z, 0) * Floors.Length)];
                laying.Colour(piece, x, y - 1, z, floor.Id, floor.Data);
                if (Draw(x, y, z, 1) < 0.015) laying.Set(piece, x, y, z, Draw(x, y, z, 2) < 0.6 ? BrownMushroom : RedMushroom);
                continue;
            }
            if (Solid(x, y + 1, z) && below == Blocks.Air && Draw(x, y, z, 3) < 0.05)
            {
                var headroom = 0;
                while (headroom < 8 && laying.GetBlock(x, y - headroom, z).Id == Blocks.Air) headroom++;
                var drip = Math.Min(1 + (int)(Draw(x, y, z, 4) * 2.5), headroom - StandingRoom);
                for (var k = 0; k < drip; k++)
                    laying.Set(piece, x, y - k, z, k < drip - 1 ? Blocks.Stone : CobblestoneWall);
            }
        }

        foreach (var (x, y, z) in opened)
            foreach (var (dx, dy, dz) in Faces)
            {
                var (wallX, wallY, wallZ) = (x + dx, y + dy, z + dz);
                if (laying.GetBlock(wallX, wallY, wallZ) != (Blocks.Stone, 0) || Draw(wallX, wallY, wallZ, 5) >= 0.02) continue;
                laying.Colour(piece, wallX, wallY, wallZ, Draw(wallX, wallY, wallZ, 6) < 0.6 ? CoalOre : IronOre);
            }
    }

    private static readonly (int Dx, int Dy, int Dz)[] Faces = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0)];
}
