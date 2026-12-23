namespace PgmStudio.Vocabulary;

/// <summary>The rules on laying a form in a box.</summary>
public static class FillRules
{
    /// <summary>The box is smaller than the least box of the form.</summary>
    /// <remarks>Make the box at least as wide and as deep as the least size the finding states.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, Stops = RuleStop.Read)]
    public const string BoxTooSmall = "BX1";

    /// <summary>The form is not one a box of this role takes.</summary>
    /// <remarks>Ask for one of the forms the finding lists.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, Stops = RuleStop.Read)]
    public const string FormNotOffered = "BX2";

    /// <summary>The form is not built with these settings in a box of this size.</summary>
    /// <remarks>Change the setting or the size the finding names.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, Stops = RuleStop.Read)]
    public const string FormNotBuilt = "BX3";
}
