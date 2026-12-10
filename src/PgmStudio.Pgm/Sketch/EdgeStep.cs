namespace PgmStudio.Pgm.Sketch;

/// <summary>The step a player takes across one block edge: from the top of the column they stand on to the nearest
/// top standing in the column beside it. A step of at most <see cref="Walked"/> blocks is walked; a larger one is a
/// drop or a climb. Every rule about where walked ground meets the ground beside it measures with this: a spawn's
/// door (<c>SP8</c>), a wool room's entry (<c>WL11</c>), a flight's end (<c>SK26</c>) and a flat entry plate's rim
/// (<c>SK34</c>).</summary>
public static class EdgeStep
{
    /// <summary>The largest step walked without a jump, in blocks.</summary>
    public const int Walked = 1;

    /// <summary>The step from a column whose top is <paramref name="from"/> to the column beside it holding
    /// <paramref name="beside"/>: the least difference to any of its tops.</summary>
    public static int Of(int from, IEnumerable<int> beside) => beside.Min(top => Math.Abs(top - from));

    /// <summary>Whether a step of <paramref name="step"/> blocks is walked.</summary>
    public static bool IsWalked(int step) => step <= Walked;
}
