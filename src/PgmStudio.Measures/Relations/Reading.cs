using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>What a measure or a relation answers for one subject.</summary>
/// <param name="Holds">Whether the relation asked holds; a measured value leaves it true.</param>
/// <param name="Value">The value measured, or null for a relation.</param>
/// <param name="Where">The blocks read, or null for the subject's own.</param>
/// <param name="Says">The reading in words.</param>
/// <param name="Against">What the subject was measured to.</param>
/// <param name="Subject">The piece found, where the whole map was asked.</param>
/// <param name="InTheWay">The blocks hiding the subject or climbed to it, or null.</param>
public sealed record Reading(bool Holds = true, double? Value = null, IReadOnlyList<BlockPlace>? Where = null,
    string? Says = null, Subject? Against = null, Subject? Subject = null, IReadOnlyList<BlockPlace>? InTheWay = null,
    int? Air = null)
{
    /// <summary>The bare answer of a relation.</summary>
    public static implicit operator Reading(bool holds) => new(holds);
}
