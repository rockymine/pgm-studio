using PgmStudio.Vocabulary;

namespace PgmStudio.Api;

/// <summary>Reads which rules stop the work, and stops the studio starting on a level or a mode it does not know.</summary>
public static class RuleSettings
{
    public static void Configure(IConfiguration configuration)
    {
        RulePolicy.UseMeasured(RuleList.ById.Values.Where(rule => rule.Measured).Select(rule => rule.Rule));

        var mode = configuration["Rules:Mode"];
        if (string.Equals(mode, "minimal", StringComparison.OrdinalIgnoreCase))
            RulePolicy.UseMinimal(RuleList.ById.Values.Where(rule => rule.KeptInMinimal).Select(rule => rule.Rule));
        else if (mode is not null && !string.Equals(mode, "full", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Rules:Mode '{mode}' is not one of full, minimal");

        var levels = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in configuration.GetSection("Rules:Levels").GetChildren())
        {
            if (!RuleList.ById.ContainsKey(entry.Key))
                throw new InvalidOperationException($"Rules:Levels:{entry.Key} names no rule the studio declares");
            if (!RuleLevels.IsValid(entry.Value))
                throw new InvalidOperationException(
                    $"Rules:Levels:{entry.Key} is '{entry.Value}', not one of {string.Join(", ", RuleLevels.All)}");
            levels[entry.Key] = entry.Value!;
        }
        RulePolicy.Configure(levels);
    }
}
