using PgmStudio.Api.Access;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Domain;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>
/// Bringing a map row into existence, which every way into the studio does exactly once.
///
/// <para><b>Five callers, one row.</b> A plan created blank, a sketch, a folder import, a URL import and a load
/// from documents — a composed board among them — all begin here and differ only in the progress they start at,
/// what they seed afterwards, and whether the slug they want is theirs to take. What a map row says about itself
/// the moment it exists — the gamemode it is born at, the two timestamps a newest-touched-first list is ordered
/// by — is the same sentence for all five, and is said here.</para>
///
/// <para><b>Every map has an owner from its first moment</b> — the person who originated it, who may always
/// edit it whoever it later credits (<c>docs/access.md</c>) — and it is credited to them as its author, which
/// they may take back from the map's metadata without ceasing to own it. An open studio's local admin has no
/// account, so a map it originates belongs and is credited to nobody.</para>
///
/// <para><b>Two ways to take a slug, and the difference is a product statement.</b> Everything an author
/// originates gets a slug of its own — a fresh id, or a stated slug suffixed past a collision, because two
/// sketches called "Weirgate" are two maps. A load from
/// documents replaces instead, because the documents name one map and loading them twice is a reload.</para>
/// </summary>
public static class MapOrigin
{
    /// <summary>A map under a slug of its own: the first free one from <paramref name="statedSlug"/> where the
    /// caller states one — <c>weirgate</c>, then <c>weirgate-2</c> — and a fresh random id where it does not
    /// (<see cref="Slugs.Fresh"/>). Answers the id and the slug it actually took, which is not always the one
    /// asked for.</summary>
    public static async Task<(long Id, string Slug)> UnderFreeSlugAsync(
        MapRepository repo, string? statedSlug, string name, string progress, MapOriginator? originator, CancellationToken ct)
    {
        await EnsureRoomAsync(repo, originator, ct);
        var slug = await FreeSlugAsync(repo, statedSlug, ct);
        return (await RowAsync(repo, slug, name, progress, originator, originator?.Uuid), slug);
    }

    /// <summary>The slug a new map takes: the first free one from a stated slug, else a fresh id no map holds.</summary>
    public static async Task<string> FreeSlugAsync(MapRepository repo, string? statedSlug, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(statedSlug)) return await repo.UniqueSlugAsync(Slugs.Of(statedSlug), ct);
        while (true)
        {
            var fresh = Slugs.Fresh();
            if (await repo.GetBySlugAsync(fresh, ct) is null) return fresh;
        }
    }

    /// <summary>A map at exactly <paramref name="slug"/>, replacing whatever is stored there — the foreign
    /// keys cascade, so the old map's artifacts go with it. A replaced map keeps its owner and counts its
    /// revision on from the one it replaces, so a note written against the old board reads as older than the
    /// new one; its documents' revisions count on through the slug's change log (<c>MapChangeLog</c>), which
    /// the replacement leaves where it is.</summary>
    public static async Task<long> ReplacingAsync(
        MapRepository repo, string slug, string name, string progress, MapOriginator? originator, CancellationToken ct)
    {
        var owner = originator?.Uuid;
        var agentMade = originator?.Agent ?? false;
        long revision = 1;
        if (await repo.GetBySlugAsync(slug, ct) is { } existing)
        {
            owner = existing.OwnerUuid ?? owner;
            agentMade = existing.AgentMade;
            revision = existing.Revision + 1;
            await repo.DeleteMapAsync(existing.Id, ct);
        }
        else await EnsureRoomAsync(repo, originator, ct);
        return await RowAsync(repo, slug, name, progress, originator, owner, revision, agentMade);
    }

    /// <summary>A map at a slug the caller has already established is free — a world import, which refuses a
    /// taken slug outright rather than suffixing past it, because the slug is where the world's files sit.
    /// </summary>
    public static async Task<long> AtAsync(
        MapRepository repo, string slug, string name, string progress, MapOriginator? originator)
    {
        await EnsureRoomAsync(repo, originator, CancellationToken.None);
        return await RowAsync(repo, slug, name, progress, originator, originator?.Uuid);
    }

    /// <summary>Refuse a new map to a person already owning as many as they may, <c>RQ20</c> at 403. Only a
    /// person waiting for approval has a limit; deleting a map of theirs frees its place.</summary>
    private static async Task EnsureRoomAsync(MapRepository repo, MapOriginator? originator, CancellationToken ct)
    {
        if (originator?.MapLimit is not { } limit) return;
        if (await repo.CountOwnedAsync(originator.Uuid, ct) < limit) return;
        throw new RequestRefused(403, "not permitted", new Finding(RequestRules.MapLimit,
            $"a person waiting for approval may own {limit} maps at once, and you own {limit}"));
    }

    /// <summary>The row itself. Every map is <c>ctw</c> at birth — the gamemode is derived from the objective
    /// modules a map ends up carrying, and the column holds the author's original label, which a map that has
    /// not been authored yet does not have.</summary>
    private static async Task<long> RowAsync(
        MapRepository repo, string slug, string name, string progress, MapOriginator? originator, string? owner,
        long revision = 1, bool? agentMade = null)
    {
        var now = DateTime.UtcNow;
        var mapId = await repo.InsertAsync(new MapRow
        {
            Slug = slug, Name = name, Gamemode = "ctw", Progress = progress,
            CreatedAt = now, UpdatedAt = now, OwnerUuid = owner, Revision = revision,
            AgentMade = agentMade ?? originator?.Agent ?? false,
        });
        if (originator is not null)
            await repo.InsertAsync(new AuthorRow
            {
                MapId = mapId, Uuid = originator.Uuid, Name = originator.Name, Role = "author",
            });
        return mapId;
    }
}

/// <summary>The signed-in person a map is originated by: it is owned under their uuid and credited to them
/// under their Minecraft name.</summary>
/// <param name="Uuid">The account the map is owned and credited under.</param>
/// <param name="Name">Their Minecraft name, as the map credits them.</param>
/// <param name="Agent">Whether a token brought the map into being, which is how an agent drives the studio, so
/// the map is agent-made.</param>
/// <param name="MapLimit">The most maps the person may own at once, for a person waiting for approval; null for
/// everyone else.</param>
public sealed record MapOriginator(string Uuid, string? Name, bool Agent = false, int? MapLimit = null);
