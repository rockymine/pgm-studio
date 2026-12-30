using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>One rule as <c>GET /api/rules</c> answers it.</summary>
/// <param name="Name">The rule's own name in words.</param>
/// <param name="Group">What the rule is about, one word.</param>
/// <param name="Verdict">The worst verdict it gives.</param>
/// <param name="Rule">The older id; criteria split from one rule share it.</param>
/// <param name="Family">The letters of the id; absent with it.</param>
/// <param name="Owner">The constant that declares the id; absent with it.</param>
/// <param name="Asks">What the rule asks, in one sentence, where it states that.</param>
/// <param name="Means">What the rule finds wrong; absent without an id.</param>
/// <param name="Fix">Examples of a correction; absent where none is clear.</param>
/// <param name="Stops">Why the rule may refuse; absent where it never does.</param>
/// <param name="RefusesAt">The moments it may refuse at; absent where it never does.</param>
/// <param name="Category">What a caller does about it; absent without an id.</param>
/// <param name="Concerns">What the rule is about, one word or several.</param>
/// <param name="Level"><c>refuse</c>, <c>hint</c> or <c>measure</c>, where a setting states it.</param>
/// <param name="LevelSource">Which setting stated <paramref name="Level"/>; absent with it.</param>
/// <param name="KeptInMinimal">Whether the minimal mode leaves its verdict as it is.</param>
/// <param name="Question">The question that several rules ask, each of its own part.</param>
/// <param name="Criterion">What a criterion measures and its limits.</param>
/// <param name="Statement">The lines of the rule, by masks or measure, or null.</param>
public sealed record RuleDto(
    string Name, [property: WordSet(typeof(CriteriaGroups))] string Group, [property: WordSet(typeof(Verdicts))] string Verdict,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Rule = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Family = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Owner = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Asks = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Means = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Fix = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RuleStop? Stops = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), WordSet(typeof(RuleMoments))] IReadOnlyList<string>? RefusesAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RuleCategory? Category = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<RuleConcern>? Concerns = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), WordSet(typeof(RuleLevels))] string? Level = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), WordSet(typeof(RuleLevelSources))] string? LevelSource = null,
    bool KeptInMinimal = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), WordSet(typeof(RuleQuestions))] string? Question = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CriterionDto? Criterion = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<JsonElement>? Statement = null);

/// <summary>What a criterion measures and the limits it holds.</summary>
/// <param name="Kind">The piece kind or region judged, or <c>map</c>.</param>
/// <param name="Part">The part judged, or null for the whole piece.</param>
/// <param name="Against">The kinds, part, stage or region measured to, or null.</param>
/// <param name="Whose">Whose the thing measured to is, or null.</param>
/// <param name="Relation">The relation or statement it names, or null.</param>
/// <param name="Measure">What is measured, or null for a statement.</param>
/// <param name="Way">How it is measured, or null for a statement.</param>
/// <param name="Value">How many readings become one number, or null for a statement.</param>
/// <param name="Found">What the measure looks for by itself, or null.</param>
/// <param name="Limits">The numbers it holds the reading to.</param>
/// <param name="Over">What the reading is divided by, in words, or null.</param>
public sealed record CriterionDto(string Kind, string? Part, string? Against, Whose? Whose, string? Relation,
    MeasureName? Measure, MeasureWay? Way, MeasureValue? Value, string? Found, IReadOnlyList<LimitDto> Limits, string? Over);

/// <summary>An admin's level for one rule (<c>PUT /api/rules/{rule}/level</c>).</summary>
/// <param name="Level"><c>refuse</c> or <c>hint</c>.</param>
public sealed record RuleLevelRequest([property: WordSet(typeof(RuleLevels))] string Level);
