namespace PgmStudio.Intent;

/// <summary>How a match ends: by a score, a clock, a goal or the last team left alive.</summary>
/// <param name="ScoreLimit">The score that ends the match, or null for none.</param>
/// <param name="Clock">The duration the match runs, or null for no clock.</param>
/// <param name="ByGoal">Whether an objective or the last team left alive ends it.</param>
public sealed record MatchEnd(int? ScoreLimit, string? Clock, bool ByGoal)
{
    /// <summary>Whether anything ends the match.</summary>
    public bool Ends => ScoreLimit is not null || Clock is not null || ByGoal;

    /// <summary>How a match on <paramref name="intent"/> ends, its stated limits first and the default ones where it states none.</summary>
    /// <param name="intent">The intent, its pieces copied to every side.</param>
    /// <param name="hills">The control points of it a player can hold.</param>
    public static MatchEnd Of(MapIntent intent, IEnumerable<ControlPointIntent> hills)
    {
        var byGoal = intent.Wools is { Count: > 0 } || intent.Destroyables is { Count: > 0 } || intent.Cores is { Count: > 0 } || intent.Lives > 0;
        var limit = intent.ScoreLimit is { } stated ? (stated > 0 ? stated : null) : DefaultLimit(intent, PaidPerSecond(hills), byGoal);
        var clock = intent.TimeLimit is { } time ? (time.Duration.Length > 0 ? time.Duration : null)
            : limit is null && (Kills(intent) || (!byGoal && Scores(intent))) ? ObjectiveDefaults.TimeLimit : null;
        return new MatchEnd(limit, clock, byGoal);
    }

    /// <summary>What a team holding every one of <paramref name="hills"/> is paid, per second.</summary>
    public static double PaidPerSecond(IEnumerable<ControlPointIntent> hills) => hills.Where(hill => hill.Points > 0).Sum(hill => hill.Points);

    /// <summary>Whether <paramref name="intent"/> states anything a team is paid a score for.</summary>
    public static bool Scores(MapIntent intent) =>
        Kills(intent) || intent.ControlPoints is { Count: > 0 } || intent.Flags is { Count: > 0 } || intent.ScoreBoxes is { Count: > 0 };

    private static bool Kills(MapIntent intent) => intent.KillPoints > 0;

    private static int? DefaultLimit(MapIntent intent, double paidPerSecond, bool byGoal)
    {
        var flags = (intent.Flags ?? []).Where(flag => flag.Posts.Count > 0).ToList();
        var box = (intent.ScoreBoxes ?? []).Select(score => score.Points).DefaultIfEmpty(0).Max();
        if (paidPerSecond > 0) return (int)Math.Ceiling(paidPerSecond * ObjectiveDefaults.ControlPointHoldSeconds);
        if (flags.Any(flag => flag.Owned)) return ObjectiveDefaults.CtfScoreLimit;
        if (flags.Any(flag => flag.PaysPerSecond > 0)) return ObjectiveDefaults.FlagScoreLimit;
        return box > 0 && !byGoal && !Kills(intent) ? box * ObjectiveDefaults.ScoreBoxEntriesToWin : null;
    }
}
