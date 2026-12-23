using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>How many readings become one number.</summary>
[JsonConverter(typeof(WordConverter<MeasureValue>))]
public enum MeasureValue
{
    /// <summary>The smallest reading.</summary>
    Least,

    /// <summary>The largest reading.</summary>
    Greatest,

    /// <summary>How many there are.</summary>
    Count,

    /// <summary>One reading divided by another.</summary>
    Ratio,

    /// <summary>The largest reading less the smallest.</summary>
    Spread,
}
