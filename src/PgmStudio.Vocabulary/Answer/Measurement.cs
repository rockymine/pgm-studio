using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>The number a finding measured and the range it is held to, an edge absent where the rule states none.</summary>
/// <param name="Value">What was measured, in the unit the rule states it in.</param>
/// <param name="Low">The least it should be, where the rule states one.</param>
/// <param name="High">The most it should be, where the rule states one.</param>
/// <param name="Measure">What was measured, where a criterion states it.</param>
/// <param name="Unit">The unit of the numbers, where a criterion states it.</param>
public sealed record Measurement(
    double Value,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Low = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? High = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MeasureName? Measure = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MeasureUnit? Unit = null);
