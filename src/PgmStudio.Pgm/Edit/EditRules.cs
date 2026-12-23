using PgmStudio.Vocabulary;
namespace PgmStudio.Pgm.Editing;

/// <summary>The faults of an edit the map as it stands cannot take; a fault of the request is a <see cref="RequestRules"/>.</summary>
public static class EditRules
{
    /// <summary>A part of the map names a team, region, filter, kit, mode, post or flag that does not exist, or a
    /// filter names itself.</summary>
    /// <remarks>Either add the named part to the <c>map.xml</c>, or change the reference to one that exists and is not
    /// the filter itself.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Request, RuleConcern.World, Stops = RuleStop.Load,
        Name = "unresolved reference", Group = CriteriaGroups.Reading,
        RefusesAt = [RuleMoments.Request, RuleMoments.File])]
    public const string UnresolvedReference = "ED1";

    /// <summary>A compound region has fewer children than it needs, or a filter that takes one filter does not have
    /// exactly 1.</summary>
    /// <remarks>Either add a region to the <c>children</c> of the compound region, or leave exactly 1 filter in the
    /// filter the finding names.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, RuleConcern.World, Stops = RuleStop.Load,
        Name = "region with too few children", Group = CriteriaGroups.Reading,
        RefusesAt = [RuleMoments.Request, RuleMoments.File], KeptInMinimal = true)]
    public const string Inapplicable = "ED2";

    /// <summary>An apply rule has no region, filter or action.</summary>
    /// <remarks>Either set the <c>region</c> of the apply rule to a region in <c>regions</c>, or set its
    /// <c>filter</c> to a filter in <c>filters</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, RuleConcern.World, Stops = RuleStop.Load,
        Name = "empty apply rule", Group = CriteriaGroups.Reading,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string EmptyApplyRule = "ED3";

    /// <summary>A quarter-turn copy names a region that is not a rectangle, cuboid, cylinder, circle, sphere,
    /// point or block.</summary>
    /// <remarks>Send the request again with the region in its path set to a rectangle, cuboid, cylinder, circle,
    /// sphere, point or block.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Request, RuleConcern.World, Stops = RuleStop.Load,
        Name = "quarter turn of a compound", Group = CriteriaGroups.Reading,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string QuarterTurnOfACompound = "ED4";

    /// <summary>The map names an include whose body the studio does not have.</summary>
    /// <remarks>Add the rules the include defines to the <c>map.xml</c> of the map.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.World, Name = "unresolved include", Group = CriteriaGroups.Reading)]
    public const string UnresolvedInclude = "ED5";
}
