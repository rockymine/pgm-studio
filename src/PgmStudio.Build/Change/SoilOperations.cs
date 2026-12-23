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

        var most = smothered.MaxBy(blocks => blocks.Count())!;
        return new Finding(TerrainThemeRules.GrassTurnedToDirt,
            $"{Wording.Count(smothered.Sum(blocks => blocks.Count()), "block")} of grass, podzol, mycelium or farmland turned to dirt under "
            + $"{Wording.Count(smothered.Count, "piece")}, {most.Count()} of them under {most.Key.Kind} '{most.Key.Unit}' from ({most.First().X}, {most.First().Y}, {most.First().Z})",
            Severity: null, Field: "themes", Subjects: [.. smothered.Select(blocks => blocks.Key.Unit).Distinct()]);
    }
}
