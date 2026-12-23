using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>One rule, as <c>GET /api/rules</c> answers it.</summary>
/// <param name="Rule">The stable id a finding carries, such as <c>EX1</c>.</param>
/// <param name="Family">The letters of the id, which say what the rule is about.</param>
/// <param name="Owner">The constant that declares the rule.</param>
/// <param name="Means">What the rule finds wrong, in one sentence.</param>
/// <param name="Fix">What to do about a finding citing the rule.</param>
/// <param name="Category">What a caller does about it; absent where nothing raises it.</param>
/// <param name="Concerns">What the rule is about, one word or several.</param>
/// <param name="Level"><c>refuse</c>, <c>hint</c> or <c>measure</c>, where a setting states it.</param>
/// <param name="LevelSource">Which setting stated <paramref name="Level"/>; absent with it.</param>
/// <param name="Stops">Why the rule may refuse; absent where it never does.</param>
/// <param name="Name">The rule's name in words.</param>
/// <param name="Group">What the rule is about, one word.</param>
public sealed record RuleDto(
    string Rule, string Family, string Owner, string Means, string? Fix = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RuleCategory? Category = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<RuleConcern>? Concerns = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), WordSet(typeof(RuleLevels))] string? Level = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), WordSet(typeof(RuleLevelSources))] string? LevelSource = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RuleStop? Stops = null,
    string? Name = null, [property: WordSet(typeof(CriteriaGroups))] string? Group = null);

/// <summary>An admin's level for one rule (<c>PUT /api/rules/{rule}/level</c>).</summary>
/// <param name="Level"><c>refuse</c> or <c>hint</c>.</param>
public sealed record RuleLevelRequest([property: WordSet(typeof(RuleLevels))] string Level);
