using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Change;

/// <summary>Builds the soil under what stands on the ground.</summary>
public static class SoilOperations
{
    /// <summary>Turns a surfacing block of the ground to dirt under every full block of another piece.</summary>
    public static void Soil(VoxelWorld world, WorldProvenance log)
    {
        var smothered = log.Every.Where(entry => !entry.Held.Piece.OfTheGround)
            .SelectMany(entry => entry.Held.Courses.Runs().Where(run => run.Floor > 0)
                .Select(run => (entry.Held.Piece, entry.Cell.X, Y: run.Floor - 1, entry.Cell.Z)))
            .Where(at => Blocks.Smothers(world.GetBlock(at.X, at.Y + 1, at.Z).Id)
                && world.GetBlock(at.X, at.Y, at.Z) is var (id, data) && Blocks.Is(id, data, BlockTag.Surfacing)
                && log.BlockAt(at.X, at.Y, at.Z)?.Piece.OfTheGround == true)
            .ToLookup(at => at.Piece, at => new LaidBlock(at.X, at.Y, at.Z, Blocks.Dirt, 0));
        foreach (var blocks in smothered)
            Commit.Write(world, log, BuildOperations.Change, blocks.Key, [], [(null, [.. blocks])]);
    }
}
