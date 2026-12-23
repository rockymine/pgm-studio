namespace PgmStudio.Vocabulary;

/// <summary>What a player does that a region's rule may filter.</summary>
public static class RegionEvents
{
    /// <summary>Changing a block, breaking one, placing one, and walking in.</summary>
    public static readonly string[] Access = ["block", "block_break", "block_place", "enter"];
}
