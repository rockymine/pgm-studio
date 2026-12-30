namespace PgmStudio.Vocabulary;

/// <summary>The rule ids for the kits a map states.</summary>
public static class KitRules
{
    /// <summary>A long match ends by a faster pickaxe, and the stated spawn kit has no pickaxe.</summary>
    /// <remarks>Either add a pickaxe to the <c>items</c> of the <c>spawn-kit</c>, or change the <c>longMatch</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Intent, RuleConcern.Objective,
        Name = "long match without a pickaxe", Group = CriteriaGroups.Goals)]
    public const string LongMatchWithoutPickaxe = "KT1";

    /// <summary>A worn piece has <c>teamColor</c>, and it is not leather.</summary>
    /// <remarks>Either change the <c>material</c> of the piece to leather, or set <c>teamColor</c> to <c>false</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Intent, RuleConcern.Style,
        Name = "colour without effect", Group = CriteriaGroups.Goals)]
    public const string ColourWithoutEffect = "KT2";

    /// <summary>A map has rage, and no weapon of its stated spawn kit has sharpness, and no bow has power.</summary>
    /// <remarks>Either add the enchantment <c>sharpness</c> to the <c>items</c> of the <c>spawn-kit</c>, or set <c>rage</c> to <c>false</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Intent, RuleConcern.Spawn,
        Name = "rage without an instant weapon", Group = CriteriaGroups.Goals)]
    public const string RageWithoutWeapon = "KT3";
}
