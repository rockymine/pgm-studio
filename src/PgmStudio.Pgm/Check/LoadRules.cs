using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

/// <summary>What PGM refuses when it loads a finished <c>map.xml</c>.</summary>
public static class LoadRules
{
    /// <summary>Two parts of the map have the same id.</summary>
    /// <remarks>Change the <c>id</c> of one of the two, and every reference to it.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.World, Stops = RuleStop.Load)]
    public const string SharedId = "LD1";

    /// <summary>A part of the map lacks a setting that PGM needs to load it.</summary>
    /// <remarks>Add the setting the message names to the part of the map it names.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.World, Stops = RuleStop.Load)]
    public const string MissingPart = "LD2";

    /// <summary>A setting of the map holds a text that PGM cannot read.</summary>
    /// <remarks>Change the setting to a value the message names.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.World, Stops = RuleStop.Load)]
    public const string UnreadableValue = "LD3";

    /// <summary>A region cannot be used for what the map uses it for.</summary>
    /// <remarks>Either draw the region as a cuboid, a cylinder, a block or a point, or name another region.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.World, Stops = RuleStop.Load)]
    public const string UnusableRegion = "LD4";

    /// <summary>A part of the map has two settings that exclude each other.</summary>
    /// <remarks>Delete one of the two settings the message names.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.World, Stops = RuleStop.Load)]
    public const string ExcludingParts = "LD5";
}
