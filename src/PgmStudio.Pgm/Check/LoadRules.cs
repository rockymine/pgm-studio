using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

/// <summary>What PGM refuses when it loads a finished <c>map.xml</c>.</summary>
public static class LoadRules
{
    /// <summary>Two parts of the map have the same id.</summary>
    /// <remarks>Change the <c>id</c> of one of the two, and every reference to it.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.World, Stops = RuleStop.Load,
        Name = "id stated twice", Group = CriteriaGroups.Reading,
        RefusesAt = [RuleMoments.File], KeptInMinimal = true)]
    public const string SharedId = "LD1";

    /// <summary>A part of the map has no value for a setting that PGM needs.</summary>
    /// <remarks>Set the setting the finding names to a value.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.World, Stops = RuleStop.Load,
        Name = "part missing", Group = CriteriaGroups.Reading, RefusesAt = [RuleMoments.File])]
    public const string MissingPart = "LD2";

    /// <summary>A setting of the map has a text that is not a value PGM reads.</summary>
    /// <remarks>Change the setting to a value the finding names.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.World, Stops = RuleStop.Load,
        Name = "value not readable", Group = CriteriaGroups.Reading, RefusesAt = [RuleMoments.File])]
    public const string UnreadableValue = "LD3";

    /// <summary>A region is not of a kind that PGM takes where the map uses it.</summary>
    /// <remarks>Either change the region to a cuboid, cylinder, block or point, or change the reference to another
    /// region.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.World, Stops = RuleStop.Load,
        Name = "region not usable", Group = CriteriaGroups.Reading,
        RefusesAt = [RuleMoments.File], KeptInMinimal = true)]
    public const string UnusableRegion = "LD4";

    /// <summary>A part of the map has both of two settings that exclude each other.</summary>
    /// <remarks>Delete one of the two settings from the <c>map.xml</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.World, Stops = RuleStop.Load,
        Name = "parts exclude each other", Group = CriteriaGroups.Reading,
        RefusesAt = [RuleMoments.File], KeptInMinimal = true)]
    public const string ExcludingParts = "LD5";
}
