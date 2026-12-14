namespace PgmStudio.Geom;

/// <summary>What a step between two neighbouring standing places is, by its signed height in blocks: walked, climbed
/// by placing one block, a wall, or a fall that hurts.</summary>
public enum StepKind
{
    /// <summary>At most <see cref="Step.MaxWalk"/> up or down, and no fall past <see cref="Step.MaxSafeFall"/>.</summary>
    Walk,

    /// <summary>Up by more than <see cref="Step.MaxWalk"/> and at most <see cref="Step.MaxClimb"/>: one placed block
    /// and a jump.</summary>
    Climb,

    /// <summary>Up by more than <see cref="Step.MaxClimb"/>.</summary>
    Wall,

    /// <summary>Down by more than <see cref="Step.MaxSafeFall"/>, where fall damage starts.</summary>
    Drop,
}

/// <summary>
/// The step a player takes across one block edge, and the one set of heights every measure of a step reads: a spawn's
/// door (<c>SP8</c>), a wool room's entry (<c>WL11</c>), two shapes meeting (<c>EL1</c>), a flight's end
/// (<c>SK26</c>), an entry plate's rim (<c>SK34</c>), a structure's foundation (<c>WX11</c>), an island's way on
/// (<c>SK11</c>), the ground at a goal (<c>OB50</c>), the seams the <c>artefacts</c> read names, and the walk.
/// </summary>
public static class Step
{
    /// <summary>The tallest step walked without a jump, up or down, in blocks. A walk charges every block of rise
    /// over it as a block placed.</summary>
    public const int MaxWalk = 1;

    /// <summary>The tallest step crossed by placing one block and climbing it. Above it a step is a wall.</summary>
    public const int MaxClimb = 2;

    /// <summary>The longest fall that does no damage, in blocks; four is where fall damage starts.</summary>
    public const int MaxSafeFall = 3;

    /// <summary>The tallest rise that still reads as ground: more than five blocks is a face a player goes round
    /// rather than up (author). It is what a step <b>is</b> on a picture of where a player can walk, where
    /// <see cref="MaxWalk"/> is what a step costs.</summary>
    public const int MaxSlope = 5;

    /// <summary>The step from a column whose top is <paramref name="from"/> to the column beside it holding
    /// <paramref name="beside"/>: the least difference to any of its tops.</summary>
    public static int Of(int from, IEnumerable<int> beside) => beside.Min(top => Math.Abs(top - from));

    /// <summary>The step across <paramref name="edge"/> on ground whose standing tops are
    /// <paramref name="tops"/>: from the one top inside to the nearest top outside. Null where either column holds
    /// none.</summary>
    public static int? Across(BlockEdge edge, IReadOnlyDictionary<(int X, int Z), int> tops) =>
        tops.TryGetValue(edge.Inside, out var from) && tops.TryGetValue(edge.Outside, out var to)
            ? Math.Abs(to - from) : null;

    /// <summary>The step across <paramref name="edge"/> from a top of <paramref name="from"/> to the nearest of the
    /// tops each column of <paramref name="stands"/> holds. Null where the column outside holds none.</summary>
    public static int? Across(BlockEdge edge, int from, IReadOnlyDictionary<(int X, int Z), List<int>> stands) =>
        stands.TryGetValue(edge.Outside, out var beside) && beside.Count > 0 ? Of(from, beside) : null;

    /// <summary>Whether a step of <paramref name="height"/> blocks, up or down, is walked.</summary>
    public static bool IsWalked(int height) => Math.Abs(height) <= MaxWalk;

    /// <summary>What a signed step of <paramref name="rise"/> blocks is: positive climbs, negative falls.</summary>
    public static StepKind KindOf(int rise) =>
        rise > MaxClimb ? StepKind.Wall
        : rise > MaxWalk ? StepKind.Climb
        : rise < -MaxSafeFall ? StepKind.Drop
        : StepKind.Walk;

    /// <summary>The word a read uses for a signed step: <c>walk</c>, <c>scramble</c>, <c>barrier</c> or
    /// <c>drop</c>.</summary>
    public static string Word(int rise) => KindOf(rise) switch
    {
        StepKind.Wall => "barrier",
        StepKind.Climb => "scramble",
        StepKind.Drop => "drop",
        _ => "walk",
    };
}

/// <summary>One block edge, from a column to the column beside it across that edge.</summary>
public readonly record struct BlockEdge(Column Inside, Column Outside)
{
    /// <summary>Every edge from a column of <paramref name="columns"/> to a column beside it that
    /// <paramref name="inside"/> does not hold, in the order the columns are given and, round each, east, west, south,
    /// north.</summary>
    public static IEnumerable<BlockEdge> Leaving(IEnumerable<Column> columns, Func<Column, bool> inside)
    {
        foreach (var column in columns)
            foreach (var beside in column.Beside())
                if (!inside(beside)) yield return new BlockEdge(column, beside);
    }

    /// <summary>Every edge between two columns <paramref name="owner"/> gives different owners, each once: from a
    /// column of <paramref name="columns"/> to the column east of it and to the one south of it. A column with no
    /// owner, on either side, is no seam.</summary>
    public static IEnumerable<BlockEdge> Seams<TOwner>(IEnumerable<Column> columns, Func<Column, TOwner?> owner)
        where TOwner : notnull
    {
        foreach (var column in columns)
        {
            if (owner(column) is not { } here) continue;
            foreach (var beside in new[] { column.Shifted(1, 0), column.Shifted(0, 1) })
                if (owner(beside) is { } there && !EqualityComparer<TOwner>.Default.Equals(here, there))
                    yield return new BlockEdge(column, beside);
        }
    }
}
