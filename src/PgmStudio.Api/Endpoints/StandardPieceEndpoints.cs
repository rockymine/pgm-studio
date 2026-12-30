using FastEndpoints;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/library/standard-pieces: the standard goal marker and spawn pad as recipes to copy.</summary>
[Operation(Area.Library, "Show the standard pieces a map can replace")]
public sealed class StandardPieceEndpoint : EndpointWithoutRequest<IReadOnlyList<StandardForm>>
{
    public override void Configure() { Get("/library/standard-pieces"); }

    public override async Task HandleAsync(CancellationToken ct) => await Send.OkAsync(StandardForms.All, ct);
}
