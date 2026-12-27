using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>Names one piece of a build: its kind, the authored unit it came from, and which orbit image of that unit it is.</summary>
/// <param name="Kind">The family, a <see cref="PieceKinds"/> word.</param>
/// <param name="Unit">The authored unit's id, shared by its images.</param>
/// <param name="Image">Which orbit image this is, 0 for the authored unit.</param>
[method: JsonConstructor]
public readonly record struct PieceId(string Kind, string Unit, int Image)
{
    private static readonly HashSet<string> Kinds = new(PieceKinds.All, StringComparer.Ordinal);

    private readonly string _kind = Known(Kind);

    /// <summary>The family, a <see cref="PieceKinds"/> word or null for an unset id; any other word throws.</summary>
    public string Kind { get => _kind; init => _kind = Known(value); }

    private static string Known(string kind) =>
        kind is null || Kinds.Contains(kind) ? kind! : throw new ArgumentException($"'{kind}' is not a piece kind", nameof(Kind));

    /// <summary>The kind and unit every image of one piece shares.</summary>
    [JsonIgnore]
    public (string Kind, string Unit) Identity => (Kind, Unit);

    /// <summary>Whether the piece is the water under the build areas.</summary>
    [JsonIgnore]
    public bool ZoneWater => Kind == PieceKinds.ZoneWater;

    /// <summary>Whether the piece is ground: of a <see cref="PieceKinds.OfTheGround"/> kind.</summary>
    [JsonIgnore]
    public bool OfTheGround => Array.IndexOf(PieceKinds.OfTheGround, Kind) >= 0;

    /// <summary>Whether water or lava holds the piece: of the kind <see cref="PieceKinds.Object"/>.</summary>
    [JsonIgnore]
    public bool Floats => Kind == PieceKinds.Object;

    /// <summary>Whether the piece is dressing grown over the ground: of a <see cref="PieceKinds.Grown"/> kind.</summary>
    [JsonIgnore]
    public bool Grown => Array.IndexOf(PieceKinds.Grown, Kind) >= 0;

    /// <summary>Whether the piece builds a body: neither ground, grown dressing nor an object.</summary>
    [JsonIgnore]
    public bool Built => !OfTheGround && !Grown && Kind != PieceKinds.Object;

    /// <summary>The same unit at its <paramref name="image"/>-th image.</summary>
    public PieceId At(int image) => this with { Image = image };

    /// <summary>The id of the piece of <paramref name="kind"/> built for this one, unique among its kind.</summary>
    public PieceId For(string kind) => new(kind, $"{Kind}:{Unit}", Image);

    /// <summary>The id as a sentence names it: the image only of a copy.</summary>
    [JsonIgnore]
    public string Stated => Image == 0 ? $"{Kind}:{Unit}" : ToString();

    /// <summary>The id as a report prints it, which <see cref="PieceWord"/> reads.</summary>
    public override string ToString() => $"{Kind}:{Unit}#{Image}";
}
