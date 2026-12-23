namespace PgmStudio.Vocabulary;

/// <summary>The rules on laying a form in a box.</summary>
public static class FillRules
{
    /// <summary>The width or the depth of the box is less than the least of the form.</summary>
    /// <remarks>Set the width and the depth of the box to at least the size the finding states.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, Stops = RuleStop.Read,
        Name = "box too small", Group = CriteriaGroups.Layout, RefusesAt = [RuleMoments.Request])]
    public const string BoxTooSmall = "BX1";

    /// <summary>The form is not one a box of this role takes.</summary>
    /// <remarks>Change the form of the box to one the finding states.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, Stops = RuleStop.Read,
        Name = "form not offered", Group = CriteriaGroups.Layout, RefusesAt = [RuleMoments.Request])]
    public const string FormNotOffered = "BX2";

    /// <summary>The form is not built with these settings in a box of this size.</summary>
    /// <remarks>Change the setting or the size the finding names.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, Stops = RuleStop.Read,
        Name = "form not built", Group = CriteriaGroups.Layout, RefusesAt = [RuleMoments.Request])]
    public const string FormNotBuilt = "BX3";
}
