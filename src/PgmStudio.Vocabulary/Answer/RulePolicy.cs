namespace PgmStudio.Vocabulary;

/// <summary>The level each rule is enforced at: an admin's setting, the configuration, the measured tier or the minimal mode.</summary>
public static class RulePolicy
{
    private sealed record Settings(
        HashSet<string>? Minimal,
        HashSet<string> Measured,
        IReadOnlyDictionary<string, string> Config,
        IReadOnlyDictionary<string, string> Studio);

    private static volatile Settings current =
        new(null, [], new Dictionary<string, string>(), new Dictionary<string, string>());

    /// <summary>Whether the studio runs the minimal mode.</summary>
    public static bool Minimal => current.Minimal is not null;

    /// <summary>Only <paramref name="enforced"/> keep their code's refusals; every other rule is a hint unless a
    /// setting says otherwise.</summary>
    public static void UseMinimal(IEnumerable<string> enforced) => current = current with { Minimal = [.. enforced] };

    /// <summary>Every rule keeps its code's refusals unless a setting says otherwise.</summary>
    public static void UseFull() => current = current with { Minimal = null };

    /// <summary>The rules measured rather than enforced: each is a <see cref="RuleLevels.Measure"/> unless a
    /// setting says otherwise.</summary>
    public static void UseMeasured(IEnumerable<string> measured) => current = current with { Measured = [.. measured] };

    /// <summary>The levels the configuration states, rule id to <see cref="RuleLevels"/> word.</summary>
    public static void Configure(IReadOnlyDictionary<string, string> levels) =>
        current = current with { Config = new Dictionary<string, string>(levels) };

    /// <summary>The levels an admin has set, rule id to <see cref="RuleLevels"/> word.</summary>
    public static void Store(IReadOnlyDictionary<string, string> levels) =>
        current = current with { Studio = new Dictionary<string, string>(levels) };

    /// <summary>The level stated for <paramref name="rule"/> and where it was stated, or null where the rule
    /// does what its code says. A finding without an id has the level of the mode.</summary>
    public static (string Level, string Source)? LevelOf(string? rule)
    {
        var settings = current;
        if (rule is null) return settings.Minimal is null ? null : (RuleLevels.Hint, RuleLevelSources.Mode);
        if (settings.Studio.TryGetValue(rule, out var studio)) return (studio, RuleLevelSources.Studio);
        if (settings.Config.TryGetValue(rule, out var config)) return (config, RuleLevelSources.Config);
        if (settings.Measured.Contains(rule)) return (RuleLevels.Measure, RuleLevelSources.Tier);
        if (settings.Minimal is { } kept && !kept.Contains(rule)) return (RuleLevels.Hint, RuleLevelSources.Mode);
        return null;
    }

    /// <summary>Whether a refusal or a decline citing <paramref name="rule"/> stops the work or turns something
    /// away.</summary>
    public static bool Enforces(string? rule) => LevelOf(rule)?.Level is not (RuleLevels.Hint or RuleLevels.Measure);

    /// <summary>The severity a finding is answered with, a decline as it is.</summary>
    public static Severity? Apply(string? rule, Severity? severity) => (severity, LevelOf(rule)?.Level) switch
    {
        (Severity.Refusal, RuleLevels.Hint or RuleLevels.Measure) => Severity.Complaint,
        (Severity.Complaint or null, RuleLevels.Refuse) => Severity.Refusal,
        _ => severity,
    };
}
