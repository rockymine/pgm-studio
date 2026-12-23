using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Change;

/// <summary>Builds the soil under what stands on the ground.</summary>
public static class SoilOperations
{
    /// <summary>Turns the ground's surfacing blocks to dirt under every full block of another piece, and reports it.</summary>
    public static Finding? Soil(VoxelWorld world, WorldProvenance log)
    {
        var smothered = log.Every.Where(entry => !entry.Held.Piece.OfTheGround)
            .SelectMany(entry => entry.Held.Courses.Runs().Where(run => run.Floor > 0)
                .Select(run => (entry.Held.Piece, entry.Cell.X, Y: run.Floor - 1, entry.Cell.Z)))
            .Where(at => Blocks.Smothers(world.GetBlock(at.X, at.Y + 1, at.Z).Id)
                && world.GetBlock(at.X, at.Y, at.Z) is var (id, data) && Blocks.Is(id, data, BlockTag.Surfacing)
                && log.BlockAt(at.X, at.Y, at.Z)?.Piece.OfTheGround == true)
            .ToLookup(at => at.Piece, at => new LaidBlock(at.X, at.Y, at.Z, Blocks.Dirt, 0));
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
