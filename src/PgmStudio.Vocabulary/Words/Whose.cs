using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>Whose the thing measured to is.</summary>
[JsonConverter(typeof(WordConverter<Whose>))]
public enum Whose
{
    /// <summary>The same team's.</summary>
    Own,

    /// <summary>Another team's.</summary>
    Enemy,

    /// <summary>No single team's.</summary>
    Shared,

    /// <summary>Each team's, one reading a team.</summary>
    Each,
}
