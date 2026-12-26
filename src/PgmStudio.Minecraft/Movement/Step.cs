using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>What the move between two neighbouring standing places asks of a player, by its signed height in
/// blocks.</summary>
public enum StepKind
{
    /// <summary>At most <see cref="Step.MaxWalk"/> up or down.</summary>
    Walk,

    /// <summary>Down past a walk without damage.</summary>
    Drop,

    /// <summary>Down by more than <see cref="Step.MaxSafeFall"/>, where fall damage starts.</summary>
    Fall,

    /// <summary>Up by more than <see cref="Step.MaxWalk"/>: blocks placed, then a jump.</summary>
    Climb,
}

/// <summary>A player's move across one block edge, and the one set of heights every measure of it reads.</summary>
public static class Step
{
    /// <summary>The tallest move walked without placing a block, in blocks.</summary>
    public const int MaxWalk = 1;

    /// <summary>The greatest rise one placed block crosses.</summary>
    public const int OneBlockClimb = 2;

    /// <summary>The longest fall that does no damage, in blocks; four is where fall damage starts.</summary>
    public const int MaxSafeFall = 3;

    /// <summary>The step from a column whose top is <paramref name="from"/> to the column beside it holding
    /// <paramref name="beside"/>: the least difference to any of its tops.</summary>
    public static int Of(int from, IEnumerable<int> beside) => beside.Min(top => Math.Abs(top - from));

    /// <summary>The step from the one top inside <paramref name="edge"/> to the nearest top outside, or null where
    /// either is missing.</summary>
    public static int? Across(BlockEdge edge, IReadOnlyDictionary<Column, int> tops) =>
        tops.TryGetValue(edge.Inside, out var from) && tops.TryGetValue(edge.Outside, out var to)
            ? Math.Abs(to - from) : null;

    /// <summary>The step from top <paramref name="from"/> to the nearest top outside <paramref name="edge"/>, or null
    /// where there is none.</summary>
    public static int? Across(BlockEdge edge, int from, IReadOnlyDictionary<Column, List<int>> stands) =>
        stands.TryGetValue(edge.Outside, out var beside) && beside.Count > 0 ? Of(from, beside) : null;

    /// <summary>Whether a step of <paramref name="height"/> blocks, up or down, is walked.</summary>
    public static bool IsWalked(int height) => Math.Abs(height) <= MaxWalk;

    /// <summary>What a signed difference of <paramref name="rise"/> blocks asks: positive is up.</summary>
    public static StepKind KindOf(int rise) =>
        rise > MaxWalk ? StepKind.Climb
        : rise < -MaxSafeFall ? StepKind.Fall
        : rise < -MaxWalk ? StepKind.Drop
        : StepKind.Walk;

    /// <summary>The blocks a player places to climb a rise of <paramref name="rise"/>; zero where none.</summary>
    public static int Blocks(int rise) => Math.Max(0, rise - MaxWalk);

    /// <summary>The word a read uses for a signed difference: <c>walk</c>, <c>drop</c>, <c>fall</c> or
    /// <c>climb</c>.</summary>
    public static string Word(int rise) => KindOf(rise) switch
    {
        StepKind.Climb => "climb",
        StepKind.Fall => "fall",
        StepKind.Drop => "drop",
        _ => "walk",
    };
}
