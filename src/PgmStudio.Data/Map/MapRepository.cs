using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Schema;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Data.Map;

/// <summary>
/// Data access for maps and their child rows. Thin over linq2db — the domain/codec layer
/// (PgmStudio.Pgm) owns translating between these rows and the PGM map contract.
/// </summary>
public sealed class MapRepository(PgmDb db)
{
    /// <summary>Insert a row and return its generated identity.</summary>
    public Task<long> InsertAsync<T>(T row) where T : class => db.InsertWithInt64IdentityAsync(row);

    public Task<MapRow?> GetBySlugAsync(string slug, CancellationToken ct = default)
        => db.Maps.FirstOrDefaultAsync(m => m.Slug == slug, ct);

    /// <summary>A slug not already taken: <paramref name="baseSlug"/> if free, else the first free
    /// <c>baseSlug-2</c>, <c>baseSlug-3</c>, …. A download URL carries the world's own name, so two
    /// imports collide on it — suffix to the next free slug instead of failing.</summary>
    public async Task<string> UniqueSlugAsync(string baseSlug, CancellationToken ct = default)
    {
        var taken = (await db.Maps.Select(m => m.Slug).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(baseSlug)) return baseSlug;
        for (var i = 2; ; i++)
            if (!taken.Contains($"{baseSlug}-{i}")) return $"{baseSlug}-{i}";
    }

    public Task<MapRow?> GetByIdAsync(long id, CancellationToken ct = default)
        => db.Maps.FirstOrDefaultAsync(m => m.Id == id, ct);

    public Task<List<MapRow>> ListAsync(CancellationToken ct = default)
        => db.Maps.OrderBy(m => m.Slug).ToListAsync(ct);

    /// <summary>Maps at one progress, most recently touched first — except <see cref="MapProgress.Edit"/>,
    /// which is ordered by slug. An edit row's <c>updated_at</c> records when the ingest pipeline last wrote
    /// it rather than when its author last worked on it, so recency there carries no authoring signal and
    /// renders the list as runs of alphabetical batches. The other two hold real edits.</summary>
    public Task<List<MapRow>> ListByProgressAsync(string progress, CancellationToken ct = default)
    {
        var atProgress = db.Maps.Where(m => m.Progress == progress);
        return progress == MapProgress.Edit
            ? atProgress.OrderBy(m => m.Slug).ToListAsync(ct)
            : atProgress.OrderByDescending(m => m.UpdatedAt).ThenBy(m => m.Slug).ToListAsync(ct);
    }

    /// <summary>Every map's credited authors, keyed by map id, in the order each map states them. One query
    /// for the whole list; a map credited to nobody is absent.</summary>
    public async Task<Dictionary<long, List<AuthorRow>>> AuthorsAsync(CancellationToken ct = default) =>
        (await db.Authors.OrderBy(a => a.Id).ToListAsync(ct))
            .GroupBy(a => a.MapId).ToDictionary(g => g.Key, g => g.ToList());

    /// <summary>
    /// Every map's gamemodes, keyed by map id — derived from the objective rows it owns and the destroyables and
    /// cores its intent states, never from the <c>&lt;gamemode&gt;</c> label, which most maps don't declare and
    /// some contradict. One set per module for the whole list rather than a join per map; the derivation itself
    /// is <see cref="PgmStudio.Vocabulary.Gamemodes.From"/>, shared with the parser so the two can't drift.
    /// <para>A map with no objective module is absent from the result: it has no gamemode, which is
    /// different from having an unknown one.</para>
    /// </summary>
    public async Task<Dictionary<long, IReadOnlyList<string>>> GamemodesAsync(CancellationToken ct = default)
    {
        var withWools = (await db.Wools.Select(w => w.MapId).Distinct().ToListAsync(ct)).ToHashSet();
        // A phantom is not an objective, so a map whose every destroyable is hidden contributes no DTM.
        var withDestroyables = (await db.Destroyables.Where(d => d.Show).Select(d => d.MapId).Distinct().ToListAsync(ct)).ToHashSet();
        var withCores = (await db.Cores.Select(c => c.MapId).Distinct().ToListAsync(ct)).ToHashSet();
        // A stamped goal has no box until its world is built, and no row until then, so the goals an intent
        // states count as well: every one of them is an objective, since an intent states no phantoms.
        foreach (var (mapId, intent) in await new MapArtifactStore(db).AllJsonAsync<MapIntent>(ArtifactKind.MapIntentJson, ct))
        {
            if (intent.Destroyables is { Count: > 0 }) withDestroyables.Add(mapId);
            if (intent.Cores is { Count: > 0 }) withCores.Add(mapId);
        }
        // A hidden control point still tags its map, which is PGM's own rule and not the carve-out
        // destroyables get (PgmStudio.Vocabulary.Gamemodes).
        var withPoints = (await db.ControlPoints.Where(p => p.Element == "control-points").Select(p => p.MapId).Distinct().ToListAsync(ct)).ToHashSet();
        var withKing = (await db.ControlPoints.Where(p => p.Element == "king").Select(p => p.MapId).Distinct().ToListAsync(ct)).ToHashSet();
        // Only a score that pays for kills or deaths is a deathmatch; a bare limit is how a capture map ends.
        var withFlags = (await db.Flags.Select(f => f.MapId).Distinct().ToListAsync(ct)).ToHashSet();
        var withKillScore = (await db.Scores.Where(s => (s.Kills ?? 0) != 0 || (s.Deaths ?? 0) != 0).Select(s => s.MapId).Distinct().ToListAsync(ct)).ToHashSet();
        // Blitz and rage are auxiliary: they join a map's gamemodes and make one of a map with no other.
        var withBlitz = new HashSet<long>();
        var withRage = new HashSet<long>();
        foreach (var row in await db.MatchRules.ToListAsync(ct))
        {
            var rules = new MapXml();
            Deserializer.DecodeMatchRules((Dictionary<string, object?>)JsonTree.FromJson(row.SpecJson)!, rules);
            if (rules.Blitz is not null) withBlitz.Add(row.MapId);
            if (rules.Rage) withRage.Add(row.MapId);
        }

        var result = new Dictionary<long, IReadOnlyList<string>>();
        foreach (var id in withWools.Union(withDestroyables).Union(withCores).Union(withPoints).Union(withKing).Union(withFlags)
                     .Union(withKillScore).Union(withBlitz).Union(withRage))
            result[id] = PgmStudio.Vocabulary.Gamemodes.From(
                hasWools: withWools.Contains(id),
                hasRealDestroyable: withDestroyables.Contains(id),
                hasCores: withCores.Contains(id),
                hasControlPoints: withPoints.Contains(id),
                hasKing: withKing.Contains(id),
                hasFlags: withFlags.Contains(id),
                scoresKillsOrDeaths: withKillScore.Contains(id),
                hasBlitz: withBlitz.Contains(id),
                hasRage: withRage.Contains(id));
        return result;
    }

    /// <summary>How many maps the account owns.</summary>
    public Task<int> CountOwnedAsync(string uuid, CancellationToken ct = default)
        => db.Maps.CountAsync(m => m.OwnerUuid == uuid, ct);

    /// <summary>Mark a map as made by an agent, or not, which decides who may see it.</summary>
    public Task<int> SetAgentMadeAsync(long mapId, bool agentMade, CancellationToken ct = default)
        => db.Maps.Where(m => m.Id == mapId).Set(m => m.AgentMade, agentMade).UpdateAsync(ct);

    /// <summary>Advance (or set) a map's lifecycle progress.</summary>
    public Task<int> SetProgressAsync(long mapId, string progress, CancellationToken ct = default)
        => db.Maps.Where(m => m.Id == mapId)
            .Set(m => m.Progress, progress).Set(m => m.UpdatedAt, DateTime.UtcNow).UpdateAsync(ct);

    public Task<List<TeamRow>> TeamsForMapAsync(long mapId, CancellationToken ct = default)
        => db.Teams.Where(t => t.MapId == mapId).OrderBy(t => t.Id).ToListAsync(ct);

    public Task<List<RegionRow>> RegionsForMapAsync(long mapId, CancellationToken ct = default)
        => db.Regions.Where(r => r.MapId == mapId).OrderBy(r => r.Id).ToListAsync(ct);

    public Task<List<WoolRow>> WoolsForMapAsync(long mapId, CancellationToken ct = default)
        => db.Wools.Where(w => w.MapId == mapId).OrderBy(w => w.Id).ToListAsync(ct);

    public Task<List<MonumentRow>> MonumentsForWoolAsync(long woolId, CancellationToken ct = default)
        => db.Monuments.Where(m => m.WoolId == woolId).OrderBy(m => m.Id).ToListAsync(ct);

    /// <summary>Delete a map's row; FK cascade removes all child rows. What is keyed by slug — its notes and
    /// the changes to its documents — stays, which is what a reload over the slug wants and a deletion does not
    /// (<see cref="RemoveAsync"/>).</summary>
    public Task<int> DeleteMapAsync(long mapId, CancellationToken ct = default)
        => db.Maps.Where(m => m.Id == mapId).DeleteAsync(ct);

    /// <summary>Remove a map outright: its row with everything under it, its notes, and the changes to its
    /// documents, in one write.</summary>
    public Task RemoveAsync(MapRow map, CancellationToken ct = default) => db.InOneWriteAsync(async () =>
    {
        await DeleteMapAsync(map.Id, ct);
        await new MapNoteStore(db).DeleteMapAsync(map.Slug, ct);
        await new MapChangeLog(db).ForgetAsync(map.Slug, ct);
    }, ct);
}
