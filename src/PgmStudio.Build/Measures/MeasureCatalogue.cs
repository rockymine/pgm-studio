namespace PgmStudio.Build.Measures;

/// <summary>One kind of a measure: its name, its kind, the unit it answers in and the method on the build record that takes it.</summary>
/// <param name="Measure">One of the agreed measure names.</param>
/// <param name="Kind">How this kind takes the measure.</param>
/// <param name="Unit">What the answer counts.</param>
/// <param name="Kernel">The type holding the method.</param>
/// <param name="Method">The method that takes it.</param>
public sealed record MeasureKind(string Measure, string Kind, string Unit, Type Kernel, string Method);

/// <summary>Every measure the studio takes over the build record, each kind once, with the one method that takes it.</summary>
public static class MeasureCatalogue
{
    /// <summary>The five agreed measures; a kind joins the catalogue once a method takes it over the record.</summary>
    public static readonly IReadOnlyList<string> Agreed = ["distance", "extent", "heightDifference", "cover", "sight"];

    /// <summary>Every kind taken over the record.</summary>
    public static readonly IReadOnlyList<MeasureKind> All =
    [
        new("distance", "straight", "blocks", typeof(Distance), nameof(Distance.Between)),
        new("distance", "steps", "steps", typeof(Distance), nameof(Distance.ToNearest)),
        new("heightDifference", "local", "blocks", typeof(HeightDifference), nameof(HeightDifference.Local)),
        new("heightDifference", "area", "blocks", typeof(HeightDifference), nameof(HeightDifference.OfThings)),
    ];
}
