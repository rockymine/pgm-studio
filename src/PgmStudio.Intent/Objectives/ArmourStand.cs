using System.Text.Json.Serialization;

namespace PgmStudio.Intent;

/// <summary>An armour stand a part of a recipe stands: where, how posed, and what it wears and holds.</summary>
public sealed record ArmourStand
{
    /// <summary>The place of its feet, <c>[x, y, z]</c>, in the part's own frame.</summary>
    public IReadOnlyList<double> At { get; init; } = [];

    /// <summary>Which way it looks, in degrees clockwise with 0 south.</summary>
    public double Turn { get; init; }

    /// <summary>Angles in degrees by limb: `head`, `body`, `leftArm`, `rightArm`, `leftLeg`, `rightLeg`.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, IReadOnlyList<double>>? Pose { get; init; }

    /// <summary>What its right hand holds.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChestItem? Hand { get; init; }

    /// <summary>What it wears on its head.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChestItem? Head { get; init; }

    /// <summary>Its chestplate.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChestItem? Chest { get; init; }

    /// <summary>Its leggings.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChestItem? Legs { get; init; }

    /// <summary>Its boots.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChestItem? Feet { get; init; }

    /// <summary>The name over it, one line.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SignLine? Name { get; init; }

    /// <summary>Half as high.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Small { get; init; }

    /// <summary>Only what it wears, holds and is called shows.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Invisible { get; init; }
}
