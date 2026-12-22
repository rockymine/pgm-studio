using PgmStudio.Build.Reading;
using System.Text;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Export;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Api.Services;

/// <summary>Loads a map's documents as stored, the one way every read that asks them does.</summary>
public static class MapDocumentsLoad
{
    /// <summary>The documents <paramref name="mapId"/> stores: its layout, its intent and its places, each null where
    /// the map has none.</summary>
    public static async Task<MapDocuments> OfAsync(MapArtifactStore artifacts, long mapId, CancellationToken ct)
    {
        var layout = await artifacts.LoadLayoutAsync(mapId, ct);
        var intent = await artifacts.LoadJsonAsync<MapIntent>(mapId, ArtifactKind.MapIntentJson, ct);
        return new MapDocuments(intent, layout is { Length: > 0 } ? Encoding.UTF8.GetString(layout) : null,
                                await artifacts.LoadPlacesAsync(mapId, ct));
    }
}
