using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The checked fields of a placed building.</summary>
public static class HouseFields
{
    /// <summary>The wings, of which a building has at least one.</summary>
    public static FieldRow<HousePiece> Wings { get; } =
        new FieldRow<HousePiece, object?>("piece", "wings", "wing", HousePieceRules.NoWings, Severity.Refusal, new AnyValue(),
            house => [new("wings", house.Wings.Count > 0 ? house.Wings : null, "the building")], MustState: true);
}
