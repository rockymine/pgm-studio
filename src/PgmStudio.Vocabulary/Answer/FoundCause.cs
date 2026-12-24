using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>What a piece did to the blocks of a finding.</summary>
public static class CauseDeeds
{
    /// <summary>It laid them.</summary>
    public const string Laid = "laid";

    /// <summary>It gave them their material.</summary>
    public const string Painted = "painted";

    /// <summary>It took them away or stands in their place.</summary>
    public const string Took = "took";

    /// <summary>It took away what stood beside, over or under them.</summary>
    public const string DugBeside = "dugBeside";

    /// <summary>It laid the blocks in the way.</summary>
    public const string InTheWay = "inTheWay";

    /// <summary>It laid the ground stood on or climbed.</summary>
    public const string Ground = "ground";

    /// <summary>It stands at one end of what was measured.</summary>
    public const string Stands = "stands";

    /// <summary>It is drawn too small or too large.</summary>
    public const string Sized = "sized";

    /// <summary>Every deed.</summary>
    public static readonly string[] All = [Laid, Painted, Took, DugBeside, InTheWay, Ground, Stands, Sized];
}

/// <summary>One piece that caused a finding.</summary>
/// <param name="Piece">The piece, its copies counted with it.</param>
/// <param name="Did">What it did.</param>
/// <param name="Blocks">How many of the blocks, or null for a position or size.</param>
/// <param name="Of">Out of how many, or null for a position or size.</param>
/// <param name="At">Where it stands, x and z, for a position or size.</param>
public sealed record FoundCause(string Piece, [property: WordSet(typeof(CauseDeeds))] string Did,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Blocks = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Of = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? At = null);

/// <summary>One place where blocks of a finding lie together.</summary>
/// <param name="Count">How many blocks.</param>
/// <param name="At">The column where it is widest, x and z.</param>
/// <param name="Min">The least x, y and z of them.</param>
/// <param name="Max">The greatest x, y and z of them.</param>
public sealed record FoundPlace(int Count, int[] At, int[] Min, int[] Max);
