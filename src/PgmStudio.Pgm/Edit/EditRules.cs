using PgmStudio.Vocabulary;
namespace PgmStudio.Pgm.Editing;

/// <summary>The faults of an edit the map as it stands cannot take; a fault of the request is a <see cref="RequestRules"/>.</summary>
public static class EditRules
{
    /// <summary>An apply rule or a filter names a region or a filter that does not exist, or a filter names
    /// itself.</summary>
    /// <remarks>Either add the named region to <c>regions</c> or the named filter to <c>filters</c>, or change the
    /// reference to a region or filter that exists and is not the filter itself.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Request, RuleConcern.World, Stops = RuleStop.Load)]
    public const string UnresolvedReference = "ED1";

    /// <summary>A compound region has fewer than 2 children, or a negative region fewer than 1.</summary>
    /// <remarks>Add a region to the <c>children</c> of the compound region.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, RuleConcern.World, Stops = RuleStop.Load)]
    public const string Inapplicable = "ED2";

    /// <summary>An apply rule has no region, filter or action.</summary>
    /// <remarks>Either set the <c>region</c> of the apply rule to a region in <c>regions</c>, or set its
    /// <c>filter</c> to a filter in <c>filters</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, RuleConcern.World, Stops = RuleStop.Load)]
    public const string EmptyApplyRule = "ED3";

    /// <summary>A quarter-turn copy names a region that is not a rectangle, cuboid, cylinder, circle, sphere,
    /// point or block.</summary>
    /// <remarks>Send the request again with the region in its path set to a rectangle, cuboid, cylinder, circle,
    /// sphere, point or block.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Request, RuleConcern.World, Stops = RuleStop.Load)]
    public const string QuarterTurnOfACompound = "ED4";

    /// <summary>The map names an include whose body the studio does not have.</summary>
    /// <remarks>Add the rules the include defines to the <c>map.xml</c> of the map.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.World)]
    public const string UnresolvedInclude = "ED5";
}
