using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>What is measured.</summary>
[JsonConverter(typeof(WordConverter<MeasureName>))]
public enum MeasureName
{
    /// <summary>How far two things lie apart.</summary>
    Distance,

    /// <summary>How much higher one place lies than another.</summary>
    HeightDifference,

    /// <summary>How large a thing is, or how much there is of it.</summary>
    Extent,

    /// <summary>What stands over, under or beside a block.</summary>
    Cover,

    /// <summary>What a player sees.</summary>
    Sight,
}
