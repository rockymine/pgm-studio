namespace PgmStudio.Measures;

/// <summary>One kind of a measure: its name, its kind, the unit it answers in and the method on the build record that takes it.</summary>
/// <param name="Measure">One of the agreed measure names.</param>
/// <param name="Kind">How this kind takes the measure.</param>
/// <param name="Unit">What the answer counts.</param>
/// <param name="Kernel">The type holding the method.</param>
/// <param name="Method">The method that takes it.</param>
/// <param name="Read">Takes it for a criterion, or null where none asks.</param>
public sealed record MeasureKind(string Measure, string Kind, string Unit, Type Kernel, string Method, TakesReading? Read = null);

/// <summary>A relation named once over a measure kind, which a criterion names with no value to set.</summary>
/// <param name="Name">The relation's name.</param>
/// <param name="Measure">The measure it reads.</param>
/// <param name="Kind">The kind of that measure it reads.</param>
/// <param name="Of">The method answering it of one subject, or null.</param>
/// <param name="Between">The method answering it between two subjects, or null.</param>
public sealed record NamedRelation(
    string Name, string Measure, string Kind,
    Func<Space, Subject, Reading?>? Of = null, Func<Space, Subject, Subject, Reading?>? Between = null);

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
        new("heightDifference", "across", "blocks", typeof(HeightDifference), nameof(HeightDifference.Across)),
        new("heightDifference", "along", "blocks", typeof(HeightDifference), nameof(HeightDifference.Along)),
        new("heightDifference", "lip", "blocks", typeof(GroundJoins), nameof(GroundJoins.Lips)),
        new("heightDifference", "flat face", "blocks", typeof(GroundJoins), nameof(GroundJoins.FlatFaces)),
        new("distance", "walked", "blocks", typeof(Distance), nameof(Distance.Walked)),
        new("distance", "held", "blocks", typeof(Distance), nameof(Distance.Unheld)),
        new("distance", "across", "columns", typeof(Distance), nameof(Distance.Across), Readings.Across),
        new("distance", "touching", "blocks", typeof(Distance), nameof(Distance.Touching)),
        new("distance", "beside", "columns", typeof(Distance), nameof(Distance.Beside)),
        new("extent", "box", "blocks", typeof(Extent), nameof(Extent.Box)),
        new("extent", "front", "blocks", typeof(Extent), nameof(Extent.Front)),
        new("extent", "breadth", "blocks", typeof(Extent), nameof(Extent.Breadth)),
        new("extent", "pits", "columns", typeof(Extent), nameof(Extent.Pits)),
        new("extent", "void", "columns", typeof(Extent), nameof(Extent.Void)),
        new("extent", "faces", "share", typeof(Extent), nameof(Extent.Faces)),
        new("extent", "laid over", "blocks", typeof(Extent), nameof(Extent.LaidOver)),
        new("cover", "up", "blocks", typeof(Cover), nameof(Cover.Over)),
        new("cover", "under", "blocks", typeof(Cover), nameof(Cover.Under)),
        new("cover", "faces", "faces", typeof(Cover), nameof(Cover.Faces)),
        new("sight", "line", "seen", typeof(Sightline), nameof(Sightline.Sees)),
    ];

    /// <summary>Every named relation, each read off one kind above.</summary>
    public static readonly IReadOnlyList<NamedRelation> Named =
    [
        new("floats", "distance", "steps", Of: Relations.Floats),
        new("standsOnGround", "heightDifference", "local", Of: Relations.StandsOnGround),
        new("meetsNothingAtCornersAlone", "distance", "steps", Of: Relations.MeetsNothingAtCornersAlone),
        new("liesLevel", "heightDifference", "beside", Of: Relations.LiesLevel),
        new("floatsWithWhatItTouches", "distance", "steps", Of: Relations.FloatsWithWhatItTouches),
        new("absent", "extent", "box", Of: Relations.Absent),
        new("reachableOnFoot", "distance", "walked", Of: Relations.ReachableOnFoot),
        new("openToTheSky", "cover", "up", Of: Relations.OpenToTheSky),
        new("rootsInSoil", "cover", "under", Of: Relations.RootsInSoil),
        new("sharesNoFace", "distance", "touching", Between: Relations.SharesNoFace),
        new("walkableBetween", "distance", "walked", Between: Relations.WalkableBetween),
        new("inSightOf", "sight", "line", Between: Relations.InSightOf),
    ];

    /// <summary>The named relation called <paramref name="name"/>.</summary>
    public static NamedRelation Relation(string name) => Named.Single(relation => relation.Name == name);
}
