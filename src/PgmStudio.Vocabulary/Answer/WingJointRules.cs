namespace PgmStudio.Vocabulary;

/// <summary>The rule ids a complaint about a wing joint cites.</summary>
public static class WingJointRules
{
    /// <summary>A wing overlaps another wing of the same house.</summary>
    /// <remarks>Either change the <c>corners</c> of one of the two wings in <c>wings</c> until they share no block,
    /// or delete one of the two from <c>wings</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure)]
    public const string Overlapping = "HJ1";

    /// <summary>A wing touches another wing along only part of the shorter of the two facing edges.</summary>
    /// <remarks>Either change the <c>corners</c> of a wing in <c>wings</c> until the shorter edge lies within the
    /// longer, or change the <c>corners</c> of a wing until the two wings no longer touch.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure)]
    public const string PartialEdge = "HJ2";

    /// <summary>A wing touches another wing, and both ridges run along the shared edge.</summary>
    /// <remarks>Either set the <c>spec.ridge</c> of one wing to the axis across the shared edge, or merge the two
    /// wings into one entry in <c>wings</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure, RuleConcern.Style)]
    public const string SideBySide = "HJ3";

    /// <summary>A wing touches another wing, and both ridges run into the shared edge.</summary>
    /// <remarks>Either set the <c>spec.ridge</c> of one wing to the axis along the shared edge, or merge the two
    /// wings into one entry in <c>wings</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure)]
    public const string EndToEnd = "HJ4";
}
