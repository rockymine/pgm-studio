using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Change;

/// <summary>Builds the soil under what stands on the ground.</summary>
public static class SoilOperations
{
    /// <summary>What a surfacing block becomes once covered.</summary>
    /// <param name="world">The world read.</param>
    /// <param name="x">The block's x.</param>
    /// <param name="y">The block's course.</param>
    /// <param name="z">The block's z.</param>
    /// <param name="byFluid">Whether a fluid covers it, which shows the ground's own block beneath.</param>
    public static LaidBlock Covered(VoxelWorld world, int x, int y, int z, bool byFluid)
    {
        for (var course = y - 1; byFluid && course > 0; course--)
        {
            var below = BlockRead.Of(world, x, course, z);
            if (below.Is(BlockTag.Surfacing)) continue;
            if (below.IsAir || below.Id == Blocks.Bedrock) break;
            return new LaidBlock(x, y, z, below.Id, below.Block.Data);
        }
        return new LaidBlock(x, y, z, Blocks.Dirt, 0);
    }

    /// <summary>Turns the ground of a site to dirt where something stands on it, and says so.</summary>
    public static void Soil(BuildSite site)
    {
        if (Soil(site.World, site.Log) is { } turned) site.Answers.Add(turned);
    }

    /// <summary>Turns the ground's surfacing blocks to dirt under every full block of another piece, and reports it.</summary>
    public static Finding? Soil(VoxelWorld world, WorldProvenance log)
    {
        var smothered = log.Every.Where(entry => !entry.Held.Piece.OfTheGround)
            .SelectMany(entry => entry.Held.Courses.Runs().Where(run => run.Floor > 0)
                .Select(run => (entry.Held.Piece, entry.Cell.X, Y: run.Floor - 1, entry.Cell.Z)))
            .Where(at => Cover.Above(world, at.X, at.Y, at.Z, within: 1).Until is { } over && Blocks.Smothers(over.Id)
                && BlockRead.Of(world, at.X, at.Y, at.Z).Is(BlockTag.Surfacing)
                && Extent.OfTheGround(log, at.X, at.Y, at.Z))
            .ToLookup(at => at.Piece, at => Covered(world, at.X, at.Y, at.Z, byFluid: false));
        if (smothered.Count == 0) return null;
        foreach (var blocks in smothered)
            Commit.Write(world, log, BuildOperations.Change, blocks.Key, [], [(null, [.. blocks])]);

        var pieces = smothered.OrderByDescending(blocks => blocks.Count()).ToList();
        var turned = pieces.SelectMany(blocks => blocks).Select(block => (block.X, block.Y, block.Z)).ToList();
        return new Finding(TerrainThemeRules.GrassTurnedToDirt,
            $"{Wording.Count(turned.Count, "block")} of grass, podzol, mycelium or farmland turned to dirt under "
            + $"{Wording.Count(pieces.Count, "piece")}, {pieces[0].Count()} of them under {pieces[0].Key.Kind} '{pieces[0].Key.Unit}'",
            Severity: null, Field: "themes", Subjects: [.. pieces.Select(blocks => blocks.Key.Unit).Distinct()]) { Blocks = FoundBlocks.Of(turned) };
    }
}
