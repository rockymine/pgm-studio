using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Paint;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Caves;

/// <summary>What dresses the cave a carve left.</summary>
public static class CaveDressingRecipe
{
    /// <summary>The share of floor blocks that carry a mushroom under a roof, or a loose block under the open sky.</summary>
    public const double CarriesShare = 0.015;

    /// <summary>The share of roof blocks a stalactite hangs from.</summary>
    public const double DripShare = 0.05;

    /// <summary>The share of stone in walls and roof that is ore.</summary>
    public const double OreShare = 0.02;

    /// <summary>The longest stalactite.</summary>
    public const int LongestDrip = 3;

    private const double BrownShare = 0.6, CoalShare = 0.6, DripGrowth = 2.5;

    private static readonly BlockState[] Floors =
        [new(Blocks.Gravel, 0), new(Blocks.Gravel, 0), new(Blocks.Stone, 5), new(Blocks.Clay, 0), new(Blocks.Cobblestone, 0)];

    private enum Row { Floor, Carries, Mushroom, Drip, DripLength, Ore, OreKind }

    /// <summary>The floor, mushrooms, loose blocks, stalactites and ore of a cave.</summary>
    public static Stamp Build(CaveDressingSettings cave)
    {
        double Draw(BlockPlace at, Row row)
        {
            var (sampleX, sampleZ) = cave.SampleOf(at.X, at.Z);
            return ValueNoise.Hash(sampleX * 31 + at.Y, sampleZ * 17 + (int)row, cave.Seed);
        }
        LaidBlock Of(BlockPlace at, BlockState block) => new(at.X, at.Y, at.Z, block.Id, block.Data);
        LaidBlock Floor(BlockPlace under) =>
            Of(new(under.X, under.Y - 1, under.Z), Floors[(int)(Draw(under, Row.Floor) * Floors.Length)]);

        var (floor, loose, mushrooms, drips) = (new List<LaidBlock>(), new List<LaidBlock>(), new List<LaidBlock>(), new List<LaidBlock>());
        foreach (var run in cave.Runs)
        {
            BlockPlace At(int course) => new(run.At.X, course, run.At.Z);
            var free = run.Floor;
            if (run.Stands)
            {
                floor.Add(Floor(At(free)));
                if (Draw(At(free), Row.Carries) < CarriesShare)
                {
                    if (run.Roofed) mushrooms.Add(Of(At(free), Draw(At(free), Row.Mushroom) < BrownShare ? Blocks.BrownMushroom : Blocks.RedMushroom));
                    else if (free + 1 < run.Top) loose.Add(Floor(At(free + 1)));
                    free++;
                }
            }
            var roof = At(run.Top - 1);
            if (!run.Roofed || Draw(roof, Row.Drip) >= DripShare) continue;
            var headroom = run.Top - free + run.FreeUnder;
            var length = Math.Min(1 + (int)(Draw(roof, Row.DripLength) * DripGrowth), headroom - Walk.Headroom);
            for (var hung = 0; hung < length; hung++)
                drips.Add(Of(At(roof.Y - hung), hung < length - 1 ? Blocks.Stone : Blocks.CobblestoneWall));
        }

        var ore = cave.Runs
            .SelectMany(run => Enumerable.Range(run.Floor, run.Top - run.Floor).Select(course => new BlockPlace(run.At.X, course, run.At.Z)))
            .SelectMany(open => BlockStep.Faces.Where(face => face.Y >= 0).Select(face => face.From(open)))
            .Distinct().Where(wall => Draw(wall, Row.Ore) < OreShare)
            .Select(wall => Of(wall, Draw(wall, Row.OreKind) < CoalShare ? Blocks.CoalOre : Blocks.IronOre));
        return new Stamp([
            new StampPart(StampParts.Floor, floor) { Colours = true },
            new StampPart(StampParts.Loose, loose),
            new StampPart(StampParts.Mushrooms, mushrooms),
            new StampPart(StampParts.Stalactites, drips),
            new StampPart(StampParts.Ore, [.. ore]) { Colours = true, Masks = [new BlockMask([(Blocks.Stone, 0)])] },
        ]);
    }
}
