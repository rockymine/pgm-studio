using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>Which thing a block belongs to: its kind, the authored unit it came from, and which orbit image of that unit it is.</summary>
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
        kind is null || Kinds.Contains(kind) ? kind! : throw new ArgumentException($"'{kind}' is not a thing kind", nameof(Kind));

    /// <summary>What this is, with which image of it dropped — the key a reader groups on to find every image
    /// of one thing, and the one a render colours by so a mirrored pair shares a hue.</summary>
    /// <remarks>Not serialized: a tuple crosses as <c>{item1, item2}</c> and this is the two fields beside
    /// it.</remarks>
    [JsonIgnore]
    public (string Kind, string Unit) Identity => (Kind, Unit);

    /// <summary>The same unit seen as its <paramref name="image"/>-th image, for a caller naming the partner
    /// it expects to find rather than searching for one.</summary>
    public PieceId At(int image) => this with { Image = image };

    /// <summary>A short human reading for a report, a log line or a legend — never parsed back. The fields
    /// are the record; this is only how it is shown.</summary>
    public override string ToString() => $"{Kind}:{Unit}#{Image}";
}
