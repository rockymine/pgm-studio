namespace PgmStudio.Vocabulary;

/// <summary>The rule id of a criterion that no older rule names.</summary>
public static class CriteriaRules
{
    /// <summary>A criterion the built map is judged by is not met at the blocks the finding names.</summary>
    /// <remarks>Change the shapes or the game settings until the blocks the finding names meet the criterion it
    /// names.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.World)]
    public const string Unmet = "CR1";
}
