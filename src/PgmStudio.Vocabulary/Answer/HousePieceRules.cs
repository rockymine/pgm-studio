namespace PgmStudio.Vocabulary;

/// <summary>The rule ids a complaint about a placed house cites.</summary>
public static class HousePieceRules
{
    /// <summary>A building has no wing.</summary>
    /// <remarks>Add a wing with two opposite <c>corners</c> to <c>wings</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure, Stops = RuleStop.Read,
        Name = "house without a wing", Group = CriteriaGroups.Pieces,
        RefusesAt = [RuleMoments.List], KeptInMinimal = true)]
    public const string NoWings = "HP1";

    /// <summary>A wing of a building is less than 5 blocks across its shorter side.</summary>
    /// <remarks>Change the <c>corners</c> of the wing in <c>wings</c> to two opposite <c>[x, z]</c> corners that
    /// form a rectangle at least 5 blocks across its shorter side.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure)]
    public const string WingShape = "HP2";

    /// <summary>The wings of a building cover more than 192 blocks of ground.</summary>
    /// <remarks>Either change the <c>corners</c> of a wing in <c>wings</c> until the wings cover at most 192
    /// blocks, or split the wings between two entries in <c>dressing.pieces</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure)]
    public const string PastCap = "HP3";

    /// <summary>A wing has fewer than 2 corners, or is less than 3 blocks across its shorter side.</summary>
    /// <remarks>Set the <c>corners</c> of the wing in <c>wings</c> to two opposite <c>[x, z]</c> corners that form a
    /// rectangle at least 5 blocks across its shorter side.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure, Stops = RuleStop.Read,
        Name = "wing without an inside", Group = CriteriaGroups.Pieces,
        RefusesAt = [RuleMoments.List], KeptInMinimal = true)]
    public const string WingWithoutInside = "HP4";
}
