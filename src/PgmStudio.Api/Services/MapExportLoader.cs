using System.Text;
using System.Text.Json;
using PgmStudio.Api.Endpoints;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Export;
using PgmStudio.Build.Dressing;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Api.Services;

using Dict = Dictionary<string, object?>;

/// <summary>
/// The DB-touching prologue shared by <c>GET /map/{slug}/xml</c> and <c>GET /map/{slug}/export</c>. It loads
/// exactly what <see cref="MapExportComposer.Compose"/> needs from the store — whether the map is
/// intent-authored, the walk's segments and edit pass, the stored authoring intent, the world's
/// block census, spawn-ore renewables and banners for everything else, and the accounts behind the tree builders a
/// sketch names — and hands them to the pure composer, so the database and the network stay here and the
/// composition itself stays reachable by a driver that has neither. <c>overrideRefusals</c> is the route's
/// <c>?override=true</c>, which exports the map despite what its rules refuse.
/// </summary>
public static class MapExportLoader
{
    public static async Task<ExportComposition> ComposeAsync(
        long mapId, Dict doc, byte[]? layoutBytes, FeatureData feature, MapArtifactStore artifacts,
        PlayerLookup players, CancellationToken ct, bool overrideRefusals = false)
    {
        // A map is intent-authored iff it holds an intent — corpus maps have none, which is what scopes
        // the traversability judgement below to maps the studio itself authored.
        var isIntent = await artifacts.HasAsync(mapId, ArtifactKind.MapIntentJson, ct);

        var segments = isIntent ? await feature.SegmentsAsync(mapId, ct) : null;

        // A sketch-originated map resolves the stored intent against the world it builds, and one that states no
        // game yet builds on an empty intent, so its checks say what is missing; any other intent map's document
        // was composed from it.
        MapIntent? intent = isIntent || layoutBytes is not null
            ? await artifacts.LoadJsonOrEmptyAsync<MapIntent>(mapId, ArtifactKind.MapIntentJson, ct)
            : null;

        // Only a non-sketch intent map draws on what the world scan recorded: the block ids the world holds and
        // its resource blocks. Read from the store, never by scanning the world on export.
        IReadOnlyList<int>? worldBlocks = null;
        IReadOnlyList<(string Type, int X, int Y, int Z)> resources = [];
        IReadOnlyList<(int X, int Y, int Z)> banners = [];
        PgmStudio.Analysis.Playability.Editability.Result? zones = null;
        if (isIntent && layoutBytes is null)
        {
            banners = await feature.BannersAsync(mapId, ct);
            if (segments is not null) zones = (await feature.ZonesAsync(mapId, doc, ct)).Zones;
            if (await artifacts.LoadAsync(mapId, ArtifactKind.WorldBlocksJson, ct) is { } census)
                worldBlocks = JsonSerializer.Deserialize<int[]>(census);
            resources = (await feature.ResourceBlocksAsync(mapId, ct)).Select(b => (b.Type, b.X, b.Y, b.Z)).ToList();
        }

        var accounts = layoutBytes is null ? null : await AccountsAsync(Encoding.UTF8.GetString(layoutBytes), players, ct);
        var places = layoutBytes is null ? null : await artifacts.LoadPlacesAsync(mapId, ct);
        return MapExportComposer.Compose(doc, layoutBytes, isIntent, segments, intent, worldBlocks, resources, accounts, banners,
                                         zones, places, overrideRefusals);
    }

    /// <summary>The account behind each builder the layout names (<see cref="BuilderCredits.Named"/>, which
    /// bounds how many), where one answers. A dressing document that does not parse names nobody here; the
    /// composer refuses it by name.</summary>
    private static async Task<IReadOnlyDictionary<string, (string Uuid, string Name)>> AccountsAsync(
        string layoutJson, PlayerLookup players, CancellationToken ct)
    {
        IReadOnlyList<string> named;
        try { named = BuilderCredits.Named(layoutJson); }
        catch (DressingParseException) { named = []; }

        var accounts = new Dictionary<string, (string Uuid, string Name)>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in named)
            if (await players.ResolveAsync(name, ct) is { } account) accounts[name] = account;
        return accounts;
    }
}
