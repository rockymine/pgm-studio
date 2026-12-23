using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>What a measured number counts.</summary>
[JsonConverter(typeof(WordConverter<MeasureUnit>))]
public enum MeasureUnit
{
    /// <summary>Blocks of length.</summary>
    Blocks,

    /// <summary>Columns of area.</summary>
    Columns,

    /// <summary>Degrees of an angle.</summary>
    Degrees,

    /// <summary>Part of a whole, from 0 to 1.</summary>
    Share,

    /// <summary>One reading divided by another.</summary>
    Times,

    /// <summary>Single things, named beside the number.</summary>
    Count,
}
