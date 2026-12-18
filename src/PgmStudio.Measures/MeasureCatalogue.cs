using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>One kind of a measure: its name, its kind, the unit it answers in and the method on the build record that takes it.</summary>
/// <param name="Measure">One of the agreed measure names.</param>
/// <param name="Kind">How this kind takes the measure.</param>
/// <param name="Unit">What the answer counts.</param>
/// <param name="Kernel">The type holding the method.</param>
/// <param name="Method">The method that takes it.</param>
public sealed record MeasureKind(string Measure, string Kind, string Unit, Type Kernel, string Method);

/// <summary>A relation named once over a measure kind, which a criterion names with no value to set.</summary>
/// <param name="Name">The relation's name.</param>
/// <param name="Measure">The measure it reads.</param>
/// <param name="Kind">The kind of that measure it reads.</param>
/// <param name="Reads">The method on <see cref="Relations"/> that answers it.</param>
public sealed record NamedRelation(string Name, string Measure, string Kind, Func<WorldProvenance, Subject, bool> Reads);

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
        new("heightDifference", "beside", "blocks", typeof(HeightDifference), nameof(HeightDifference.Beside)),
    ];

    /// <summary>Every named relation, each read off one kind above.</summary>
    public static readonly IReadOnlyList<NamedRelation> Named =
    [
        new("floats", "distance", "steps", Relations.Floats),
        new("standsOnGround", "heightDifference", "local", Relations.StandsOnGround),
        new("touchesOnlyAtCorners", "distance", "steps", Relations.TouchesOnlyAtCorners),
        new("liesLevel", "heightDifference", "beside", Relations.LiesLevel),
        new("floatsWithWhatItTouches", "distance", "steps", Relations.FloatsWithWhatItTouches),
    ];

    /// <summary>The named relation called <paramref name="name"/>.</summary>
    public static NamedRelation Relation(string name) => Named.Single(relation => relation.Name == name);
}
