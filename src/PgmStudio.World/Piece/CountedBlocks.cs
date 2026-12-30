using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>Which of a list of blocks a material match counts.</summary>
public static class CountedBlocks
{
    /// <summary>Whether every name in the match is known.</summary>
    public static bool Reads(string materials) => Blocks.MatchesFully(materials);

    /// <summary>The blocks the match selects that a player can break; 0 where it names no block.</summary>
    public static int Count(IEnumerable<(int Id, int Data)> blocks, string materials)
    {
        if (!Reads(materials)) return 0;
        var match = Blocks.Matching(materials);
        return blocks.Count(block => block.Id != Blocks.Bedrock && match.Selects(block.Id, block.Data));
    }

    /// <summary>The material match of the block held most of that a player can break, or null.</summary>
    public static string? Majority(IReadOnlyCollection<(int Id, int Data)> blocks)
    {
        var held = blocks.Where(block => block.Id != Blocks.Bedrock && Blocks.At(block.Id, block.Data) is not null)
            .GroupBy(block => block).OrderByDescending(group => group.Count()).FirstOrDefault()?.Key;
        if (held is not { } most) return null;
        var word = DestroyableMaterials.All.FirstOrDefault(offered => Blocks.FromMaterial(offered) == most)
            ?? Blocks.MaterialOf(new BlockState(most.Id, most.Data));
        return !word.Contains(':') && blocks.Any(block => block.Id == most.Id && block.Data != most.Data) ? $"{word}:{most.Data}" : word;
    }
}
