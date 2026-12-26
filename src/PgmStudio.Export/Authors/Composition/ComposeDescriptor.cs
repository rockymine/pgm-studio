using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Geom;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>The composer's output version. Stamped onto every generated plan's descriptor so a stored row is
/// honest about which composer made it: a descriptor reproduces its plan exactly within one version, and only
/// approximately across versions. Bump when a change to the pipeline alters the geometry a given
/// (request, seed) produces — or the document it is written into: the promise is that a descriptor reproduces
/// its <b>plan</b>, and a plan whose globals carry a different set of fields is a different plan even when
/// every rectangle in it is where it was. <c>markers-in-blocks-1</c> is the second kind: every board it
/// composes stands exactly where it did, and each states its markers as block offsets under document version
/// 2 rather than as cell offsets under version 1.</summary>
public static class ComposerVersion
{
    public const string Current = "wool-thirty-off-spawn-1";
}

/// <summary>
/// The canonical, versioned request that reproduces a generated plan: the composer version plus every field
/// of the <see cref="ComposeRequest"/> (including the seed). This is a generated plan's identity — stored in
/// the plan row's <c>request_json</c> and used as the card key in the browse feed. <see cref="Schema"/> is the
/// descriptor's own shape version, bumped if these fields change, so an old stored descriptor still reads.
/// </summary>
public sealed record ComposeDescriptor(
    int Schema,
    string ComposerVersion,
    int PlayersPerTeam,
    int Teams,
    FoldMode Symmetry,
    int Cell,
    ulong Seed)
{
    /// <summary>The current descriptor schema version.</summary>
    public const int CurrentSchema = 1;

    /// <summary>Build the descriptor for a request under the current composer + schema version.</summary>
    public static ComposeDescriptor For(ComposeRequest request) => new(
        CurrentSchema, PgmStudio.Export.Authors.Composition.ComposerVersion.Current,
        request.PlayersPerTeam, request.Teams, request.Symmetry, request.Cell, request.Seed);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static ComposeDescriptor? Parse(string json) =>
        JsonSerializer.Deserialize<ComposeDescriptor>(json, Json);
}
