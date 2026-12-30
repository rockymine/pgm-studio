using PgmStudio.Import;
using System.Text;
using System.Text.Json;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Services;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Storing an intent on a map: persist the <c>map_intent_json</c> artifact, then project it into the PGM
/// document (<see cref="TeamsGenerator"/>) and save through the normal codec path. Idempotent — the
/// generator clears its own prior output and the save path is entity-replace, so re-storing a corrected
/// intent rewrites the spawn structure cleanly.
/// <para>Both routes below go through here, so an author's edit and a rebuild from the plan cannot
/// regenerate a map differently; they differ only in what reaches this point.</para>
/// </summary>
public static class IntentWrite
{
    /// <summary>Store the intent and project it into the map document. The <c>If-Match</c> guards the
    /// <b>intent</b>, which is the document the caller read and posted; the projection that follows rewrites
    /// the map from it, so guarding both would refuse a write against a map the caller never claimed to have
    /// read.</summary>
    public static async Task<EditApplied> StoreAndProjectAsync(
        MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features,
        PlayerLookup players, string slug, long mapId, string body, long? expected, CancellationToken ct)
    {
        if (StatedIntent.Unreadable(body) is { } unreadable)
            return new(new Refusal(400, "unreadable document", [unreadable]));
        var intent = StatedIntent.Read(body) ?? new MapIntent();
        if (StatedIntent.Refused(intent) is { } refused) return new(refused);
        intent = PlayIds.Assign(intent);

        if (await ProjectionRefusalAsync(reader, slug, intent, ct) is { } unprojectable) return new(unprojectable);
        if (await FloatingPlacesAsync(artifacts, mapId, intent, ct) is { } floating) return new(floating);
        if (await UnseatedMonumentsAsync(features, artifacts, mapId, intent, ct) is { } unseated) return new(unseated);

        var (layout, copied) = await RecipeCopiesAsync(artifacts, mapId, intent, ct);
        intent = copied;

        var stored = await WithMapPeopleAsync(reader, slug, intent, ct);
        var written = await DocumentWrite.StoreAsync(artifacts, mapId, ArtifactKind.MapIntentJson, "intent",
            JsonSerializer.SerializeToUtf8Bytes(stored, MapArtifactStore.Json), expected, ct);
        if (written.Refusal is { } refusal) return new(refusal);
        if (layout is not null)
            await artifacts.SaveAsync(mapId, ArtifactKind.SketchLayoutJson, Encoding.UTF8.GetBytes(layout), ct);

        // A stated name is looked up here (async, outside the pure generator) so an account gets its uuid.
        var authors = await ResolveAuthorsAsync(players, intent, ct);
        var applied = await MapEdit.RunAsync(repo, reader, writer, slug,
            doc => { IntentGenerator.Apply(doc, intent); if (authors is not null) doc["authors"] = authors; return new Dict(); },
            expected: null, ct);

        // The caller guarded the intent, and the intent is what it now holds a revision of; the map's own
        // number is a different one and answering it would arm the caller's next write against the wrong
        // document.
        return applied with { Revision = written.Revision };
    }

    private static async Task<(string? Layout, MapIntent Intent)> RecipeCopiesAsync(
        MapArtifactStore artifacts, long mapId, MapIntent intent, CancellationToken ct)
    {
        if (intent.Destroyables is not { Count: > 0 }
            || await artifacts.LoadAsync(mapId, ArtifactKind.SketchLayoutJson, ct) is not { } layout) return (null, intent);
        var before = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(mapId, ArtifactKind.MapIntentJson, ct);
        return GoalRecipes.Copied(Encoding.UTF8.GetString(layout), intent, before);
    }

    /// <summary>The refusal the projection answers for <paramref name="intent"/> over the map's document as it
    /// stands, or null where it applies. Asked before the intent is stored, because a refused projection leaves
    /// the document as it was: an intent stored over a document it never reached is a map whose export says
    /// less than its intent does.</summary>
    private static async Task<Refusal?> ProjectionRefusalAsync(
        MapReader reader, string slug, MapIntent intent, CancellationToken ct)
    {
        if (await reader.ReadDocAsync(slug, ct) is not { } doc) return null;
        return Unprojectable(doc, intent);
    }

    /// <summary>What keeps an intent from being written into a map document, or null.</summary>
    /// <param name="doc">The document, which is written into.</param>
    /// <param name="intent">The intent, every piece with an id.</param>
    public static Refusal? Unprojectable(Dict doc, MapIntent intent)
    {
        var impossible = IntentCheck.Check(intent).Where(finding => finding.Rule is ExportRules.StartsWithTeams or ExportRules.TeamGoalWithoutTeams).ToList();
        if (impossible.Count > 0) return new Refusal(422, "a map with starting points takes no team", impossible);
        try { IntentGenerator.Apply(doc, intent); return null; }
        catch (EditException fault) { return new Refusal(fault.Status, fault.Error, [fault.Finding]); }
    }

    private static async Task<Refusal?> FloatingPlacesAsync(MapArtifactStore artifacts, long mapId, MapIntent intent, CancellationToken ct)
    {
        var findings = (intent.Spawners ?? []).Select((spawner, at) => (spawner.Height, Field: $"spawners[{at}].height"))
            .Concat((intent.Shops ?? []).Select((shop, at) => (shop.Keeper, at)).Where(shop => shop.Keeper?.X is not null)
                .Select(shop => (shop.Keeper!.Height, Field: $"shops[{shop.at}].keeper.height")))
            .Concat((intent.Wools ?? []).SelectMany((wool, at) => wool.Monuments
                .Select((monument, of) => (monument.Height, monument.Placed, Field: $"wools[{at}].monuments[{of}].height"))
                .Where(monument => monument.Placed).Select(monument => (monument.Height, monument.Field))
                .Prepend((wool.Spawn.Height, Field: $"wools[{at}].spawn.height"))))
            .Where(place => place.Height is not Height.Absolute)
            .Select(place => new Finding(RequestRules.Unreadable,
                $"`{place.Field}` states no `at`, and the map has no drawn ground to stand it on", Field: place.Field))
            .ToList();
        if (findings.Count == 0 || await artifacts.HasAsync(mapId, ArtifactKind.SketchLayoutJson, ct)) return null;
        return new Refusal(422, "a place with no ground", findings);
    }

    /// <summary>The refusal for a wool monument nothing can be put into (<c>OB33</c>): its block is solid in the
    /// scanned world, or no block touches it. Asked only of a map read from a world: a sketch map's monuments
    /// are where its build puts them, and a column the scan never read has nothing to answer.</summary>
    private static async Task<Refusal?> UnseatedMonumentsAsync(
        FeatureData features, MapArtifactStore artifacts, long mapId, MapIntent intent, CancellationToken ct)
    {
        if (intent.Wools is not { Count: > 0 } wools
            || await artifacts.HasAsync(mapId, ArtifactKind.SketchLayoutJson, ct)) return null;

        var findings = new List<Finding>();
        foreach (var wool in wools)
            foreach (var monument in wool.Monuments)
            {
                var (x, y, z) = Geom.Column.BlockHolding(monument.Location.X, monument.Location.Y, monument.Location.Z);
                var seat = await BlockSeats.ReadAsync(features, mapId, x, y, z, ct);
                if (!seat.Scanned || (seat.Clear && seat.Support)) continue;
                findings.Add(new Finding(ObjectiveRules.MonumentNotSeated,
                    $"the {wool.Color} wool's monument for team '{monument.Team}' at ({x}, {y}, {z}) "
                    + (seat.Clear ? "touches no block" : "is a solid block"),
                    Field: "wools", Subjects: [wool.Color, monument.Team]));
            }
        return findings.Count == 0 ? null : new Refusal(422, "a monument no wool can be put into", findings);
    }

    /// <summary>The intent to store: as stated where it names anyone, and otherwise carrying the people the map
    /// already credits — the map's rows are its record of who made it, and the export reads the stored intent,
    /// so an intent naming nobody would leave a credited map telling its players it names nobody (<c>EX6</c>).
    /// The map's rows are left alone either way.</summary>
    private static async Task<MapIntent> WithMapPeopleAsync(
        MapReader reader, string slug, MapIntent intent, CancellationToken ct)
    {
        if (intent.Meta is { } stated && (stated.Authors.Count > 0 || stated.Contributors.Count > 0)) return intent;
        if (await reader.ReadDocAsync(slug, ct) is not { } doc
            || doc.GetValueOrDefault("authors") is not IEnumerable<object?> entries)
            return intent;

        var people = entries.Select(MapAuthors.Read).OfType<MapAuthors.Person>()
            .Where(person => person.Name.Length > 0).ToList();
        if (people.Count == 0) return intent;

        List<AuthorIntent> Named(bool contributors) =>
        [
            .. people.Where(person => person.Contributor == contributors)
                .Select(person => new AuthorIntent { Name = person.Name, Contribution = person.Contribution }),
        ];
        return intent with
        {
            Meta = (intent.Meta ?? new MetaIntent()) with { Authors = Named(false), Contributors = Named(true) },
        };
    }

    // Turn each stated author/contributor into {uuid, name, role, contribution}. PGM takes a person as an
    // account — a `uuid` it resolves to a player — or a pseudonym, the element's own text, and either alone
    // is a whole author, so a name Mojang does not know is kept as a pseudonym rather than dropped: the
    // intent already models one (`AuthorIntentJson` reads a bare string into `Name`) and the codec already
    // writes one (`XmlWriter.WriteAuthors` emits `<author>Name</author>` when the uuid is empty).
    //
    // Null is what an intent naming nobody answers, and the caller leaves the map's own people alone for it.
    // The intent owns the map's structure and not its credits: those are stated through PATCH …/metadata and
    // live in the map's rows, so a projection that wrote an empty list here would clear an answer it was
    // never given — which is what a compiled intent does, since it carries a `meta` naming the map and no
    // people in it. Clearing the authors is the metadata route's, where a stated empty list means exactly
    // that.
    private static async Task<List<object?>?> ResolveAuthorsAsync(PlayerLookup players, MapIntent intent, CancellationToken ct)
    {
        if (intent.Meta is not { } m) return null;
        var resolved = new List<object?>();
        async Task Add(IEnumerable<AuthorIntent> people, string role)
        {
            foreach (var person in people.Where(p => p.Name.Trim().Length > 0))
            {
                var stated = person.Name.Trim();
                // Null is "no account is called that" — the stated name stands on its own as a pseudonym,
                // which is a whole author in PGM's model. A name that could not be stored at all was
                // refused before the intent was written (Unnamable), so every name reaching here is one.
                var (uuid, name) = await players.ResolveAsync(stated, ct) ?? ("", stated);
                resolved.Add(new Dict
                {
                    ["uuid"] = uuid, ["name"] = name, ["role"] = role,
                    ["contribution"] = person.Contribution,
                });
            }
        }
        await Add(m.Authors, "author");
        await Add(m.Contributors, "contributor");
        return resolved.Count > 0 ? resolved : null;
    }
}
