using PgmStudio.Domain;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>What the <see cref="CheckStation.Xml"/> station reads: the map document the <c>map.xml</c> is written
/// from, as the export composes it.</summary>
/// <param name="Doc">The composed map document.</param>
/// <param name="Intent">The intent the document was composed from, or null where none is in hand.</param>
/// <param name="Authored">Whether the studio authored the map from an intent. A map that ships its own world is
/// asked only what PGM refuses it at load for.</param>
/// <param name="Banners">The blocks a scanned world holds a banner in, for a map that ships its own world; null
/// where the studio builds the world and stands its own banners.</param>
/// <param name="Includes">The <c>&lt;include&gt;</c> ids the map's XML names (<see cref="MapXmlComposer.Includes"/>);
/// null where none is in hand.</param>
public sealed record ComposedMap(
    Dict Doc, MapIntent? Intent, bool Authored, IReadOnlyCollection<(int X, int Y, int Z)>? Banners = null,
    IReadOnlyList<string>? Includes = null);

/// <summary>The checks of the composed <c>map.xml</c> document, asked by the export of every map and by the
/// pre-flight of an authored one. The first gate that refuses names the export's refusal.</summary>
public static class XmlChecks
{
    /// <summary><b><c>OB20</c> — every declared <c>gamemode</c> is one PGM has.</b> An id outside PGM's closed enum
    /// fails the whole map to load, whatever its origin.</summary>
    [Check(CheckStation.Xml, Gate = "unknown gamemode", Order = 0)]
    public static IEnumerable<Finding> Gamemodes(ComposedMap map)
    {
        var unknown = (map.Doc.GetValueOrDefault("gamemode") as List<object?> ?? [])
            .Select(gamemode => gamemode as string ?? "").Where(id => id.Length > 0 && !PgmStudio.Domain.Gamemodes.IsKnownId(id))
            .ToList();
        if (unknown.Count == 0) return Findings.None;
        return Findings.Of(new Finding(ObjectiveRules.UnknownGamemode,
            $"the map's `gamemode` names {Wording.Ids(unknown)}, which PGM does not have",
            Field: "gamemode", Subjects: unknown));
    }

    /// <summary><b><c>OB36</c> — every flag starts where the scanned world stands a banner</b>, asked of an authored
    /// map that ships its own world (<see cref="BannerlessFlags"/>).</summary>
    [Check(CheckStation.Xml, Gate = "flag without a banner", Order = 1)]
    public static IEnumerable<Finding> Flags(ComposedMap map) =>
        map is { Authored: true, Banners: { } banners } ? BannerlessFlags(map.Doc, banners) : Findings.None;

    /// <summary><b><c>EX2</c>–<c>EX4</c>, <c>OB26</c>–<c>OB28</c>, <c>SH1</c> — the document is a map, and the map
    /// its intent stated</b> (<see cref="Playable"/>), asked of an authored map.</summary>
    [Check(CheckStation.Xml, Gate = "not a playable map", Order = 2)]
    public static IEnumerable<Finding> IsAMap(ComposedMap map) =>
        map.Authored ? Playable(map.Intent, map.Doc) : Findings.None;

    /// <summary><b><c>EX7</c> — the map file reads back as the document it was written from</b>, asked of an
    /// authored map: serialize to <c>map.xml</c>, re-parse it, and require the codec to be idempotent on that
    /// form. A codec exception or a drift is the studio's fault.</summary>
    [Check(CheckStation.Xml, Gate = "the map file does not read back", Order = 4)]
    public static IEnumerable<Finding> ReadsBack(ComposedMap map)
    {
        if (!map.Authored) return Findings.None;
        try
        {
            var xml = XmlWriter.ToXml(Deserializer.FromDict(map.Doc));
            var parsed = Serializer.ToDict(MapParser.ParseXmlString(xml));
            var reSerialized = Serializer.ToDict(Deserializer.FromDict(parsed));
            var read = JsonTree.Canonical(parsed);
            var reread = JsonTree.Canonical(reSerialized);
            if (JsonTree.DeepEquals(read, reread)) return Findings.None;
            return Findings.Of(new Finding(ExportRules.RoundTrip,
                $"some settings change when the map file is written: {string.Join(", ", JsonTree.DiffKeys(read, reread).Take(6))}"));
        }
        catch (Exception ex)
        {
            return Findings.Of(new Finding(ExportRules.RoundTrip, $"the map file can't be written: '{ex.Message}'"));
        }
    }

    /// <summary><b><c>OB34</c> — every wool has a monument for each team that captures it</b>, asked of an authored
    /// map: a wool the document carries with no monument at all (<see cref="MapValidity"/>), and, against the
    /// intent the document was composed from, a capturing team without one or a monument for a team that does not
    /// capture the wool (<see cref="WoolTeams.Monuments"/>). On a board the studio builds that intent is the
    /// resolved one, so a capturing team whose spawn room seated no monument is heard.</summary>
    [Check(CheckStation.Xml, Gate = "wool monuments", Order = 3)]
    public static IEnumerable<Finding> WoolMonuments(ComposedMap map) => map.Authored
        ? [.. MapValidity.Check(map.Doc), .. map.Intent is { } intent ? WoolTeams.Monuments(intent) : []]
        : Findings.None;

    /// <summary><b><c>ED5</c> — every include the map names has a body the studio holds.</b> PGM reads a fragment
    /// out of the server's includes directory, which ships with neither the map nor the studio, so each distinct id
    /// the map names is one the studio reads the map without. A complaint, never a refusal: PGM loads the map and
    /// the studio reads it incompletely (<c>docs/pgm/include-resolution.md</c>).</summary>
    [Check(CheckStation.Xml, Gate = "unresolved include", Order = 7)]
    public static IEnumerable<Finding> UnresolvedIncludes(ComposedMap map) =>
        (map.Includes ?? []).Distinct(StringComparer.Ordinal).Select(id => new Finding(EditRules.UnresolvedInclude,
            $"the include '{id}' is referenced and its body is not in the studio", Severity.Complaint, Subjects: [id]));

    /// <summary><b><c>EX8</c> — every region the intent classifies reads back as that part</b>, asked of an authored
    /// map with its intent: spawn protection as <c>spawn/protection</c>, a wool room as <c>wool/room</c> and the build
    /// areas as <c>build</c>. A classification the intent does not use is not demanded.</summary>
    [Check(CheckStation.Xml, Gate = "regions read back", Order = 5)]
    public static IEnumerable<Finding> RegionsReadBack(ComposedMap map)
    {
        if (map is not { Authored: true, Intent: { } intent }) return Findings.None;
        var facets = RegionCategorizer.DeriveFacets(map.Doc).Values.ToList();
        bool HasFacet(string category, string? subtype) =>
            facets.Any(facet => facet.Category == category && (subtype is null || facet.Subtype == subtype));

        var missing = new List<string>();
        if (intent.Spawns.Any(spawn => spawn.Protection.Count > 0) && !HasFacet("spawn", "protection")) missing.Add("spawn protection");
        if ((intent.Wools ?? []).Any(wool => wool.Protection.Count > 0) && !HasFacet("wool", "room")) missing.Add("wool rooms");
        if (intent.Build is { Areas.Count: > 0 } && !HasFacet("build", null)) missing.Add("build areas");

        return missing.Count == 0 ? Findings.None
            : Findings.Of(new Finding(ExportRules.RegionsReadBack,
                $"not written as the game settings set them: {Listed(missing)}", Severity.Complaint));

        static string Listed(List<string> parts) =>
            parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts[..^1])} and {parts[^1]}";
    }

    /// <summary><b><c>EX9</c> — every team the document declares has a spawn naming it</b>, asked of an authored map.
    /// A document with no spawn at all is <c>EX2</c>'s and is not asked again here.</summary>
    [Check(CheckStation.Xml, Gate = "a spawn per team", Order = 6)]
    public static IEnumerable<Finding> SpawnPerTeam(ComposedMap map)
    {
        if (!map.Authored) yield break;
        var spawns = Entries(map.Doc, "spawns");
        if (spawns.Count == 0) yield break;
        var spawned = spawns.OfType<Dict>().Select(spawn => spawn.GetValueOrDefault("team") as string ?? "").ToHashSet();
        foreach (var team in Entries(map.Doc, "teams").OfType<Dict>())
        {
            var id = team.GetValueOrDefault("id") as string ?? "";
            if (id.Length == 0 || spawned.Contains(id)) continue;
            yield return new Finding(ExportRules.TeamWithoutSpawn,
                $"team '{id}' has no spawn",
                Severity.Complaint, Field: "spawns", Subjects: [id]);
        }
    }

    /// <summary>Whether the document about to be written is a map at all, and whether it is the map the intent
    /// stated: a spawn (<c>EX2</c>), a team where there is an objective (<c>EX4</c>), every kind of piece the
    /// intent states carried into the document (<c>EX3</c>), and the document-only faults of its objectives and
    /// shops (<c>OB26</c>–<c>OB28</c>, <c>SH1</c>). The three gamemodes the studio authors are played by teams,
    /// which is the author's ruling <c>EX4</c> states.
    /// <para><b>intent</b> — The intent the document was composed from, where one is in hand. Null leaves the
    /// carried-through comparison unasked rather than guessed at.</para></summary>
    public static Findings Playable(MapIntent? intent, Dict doc)
    {
        var findings = new List<Finding>();

        if (Entries(doc, "spawns").Count == 0)
            findings.Add(new Finding(ExportRules.NoSpawn,
                "the map has no spawn", Field: "spawns"));

        // EX4 — the author's rule: the three gamemodes the studio authors are played by teams, so a map that
        // states something to win must state who is contesting it. Asked of the objectives rather than of the
        // <gamemode> element, because that element is derived from exactly these three lists and PGM does not
        // read it to decide which modules run (OB7) — the objectives are what make it a CTW, DTM or DTC map.
        // A board with no objective at all is not asked: it is unfinished rather than wrong, which is PL3's to
        // say, and an FFA map is a shape the studio does not author.
        var goals = Entries(doc, "wools").Count + Entries(doc, "destroyables").Count + Entries(doc, "cores").Count;
        if (goals > 0 && Entries(doc, "teams").Count == 0)
            findings.Add(new Finding(ExportRules.NoTeam,
                $"the map declares {goals} objective{(goals == 1 ? "" : "s")} and no team",
                Field: "teams"));

        if (intent is not null)
            foreach (var (field, stated, written) in new[]
                     {
                         ("spawns", intent.Spawns.Count, Entries(doc, "spawns").Count),
                         ("teams", intent.Teams?.Count ?? 0, Entries(doc, "teams").Count),
                         ("wools", intent.Wools?.Count ?? 0, Entries(doc, "wools").Count),
                         ("destroyables", intent.Destroyables?.Count ?? 0, Entries(doc, "destroyables").Count),
                         ("cores", intent.Cores?.Count ?? 0, Entries(doc, "cores").Count),
                     })
            {
                if (stated > 0 && written == 0)
                    findings.Add(new Finding(ExportRules.NotCarried,
                        $"the game settings state {stated} entries in `{field}` and the document carries none",
                        Field: field));
            }

        findings.AddRange(ModeLadder(doc));
        findings.AddRange(CapturePoints(doc));
        findings.AddRange(ShopReferences(doc));
        return findings;
    }

    /// <summary><b><c>SH1</c> — a shop reference the document does not define.</b> PGM resolves three of them
    /// at load and refuses the whole map on any that fails: a keeper's <c>shop</c> throws <i>"No shop with id
    /// '…' could be found"</i> by name, and a keeper's <c>region</c> and an icon's <c>action</c> are feature
    /// references whose <c>resolve()</c> throws when nothing answers. A map that will not load is not a map,
    /// which is why this refuses beside <c>EX2</c> rather than complaining beside <c>OB27</c>.
    ///
    /// <para>Asked only of an intent-authored board, which is the whole of this gate's reach: such a board's
    /// menus are exactly what its intent stated, so a reference outside that set resolves to nothing. An
    /// imported map may take its menus from an <c>&lt;include&gt;</c> the parser reads without splicing —
    /// fifteen corpus boards do, all under <c>other/bedwars/</c> — and never reaches here.</para>
    ///
    /// <para>The action half is the one an author can trip. The studio writes no <c>&lt;actions&gt;</c> block,
    /// so any id on a shop icon names something no studio-built document holds.</para></summary>
    private static IEnumerable<Finding> ShopReferences(Dict doc)
    {
        var shops = Entries(doc, "shops").OfType<Dict>().ToList();
        var keepers = Entries(doc, "shopkeepers").OfType<Dict>().ToList();
        if (shops.Count == 0 && keepers.Count == 0) yield break;

        var menus = shops.Select(shop => shop.GetValueOrDefault("id") as string ?? "").ToHashSet();
        var regions = (doc.GetValueOrDefault("regions") as Dict)?.Keys.ToHashSet() ?? [];

        foreach (var missing in Named(keepers, "shop").Where(id => !menus.Contains(id)).Distinct())
            yield return Dangling("a shopkeeper", "shop", missing);

        foreach (var missing in Named(keepers, "region").Where(id => !regions.Contains(id)).Distinct())
            yield return Dangling("a shopkeeper", "region", missing);

        var actions = shops
            .SelectMany(shop => Entries(shop, "categories").OfType<Dict>())
            .SelectMany(category => Entries(category, "icons").OfType<Dict>())
            .ToList();
        foreach (var missing in Named(actions, "action").Distinct())
            yield return Dangling("a shop icon", "action", missing);

        static IEnumerable<string> Named(IEnumerable<Dict> entries, string key) =>
            entries.Select(entry => (entry.GetValueOrDefault(key) as string ?? "").Trim())
                   .Where(id => id.Length > 0);

        static Finding Dangling(string subject, string field, string id) =>
            new(ShopRules.ReferenceNotDefined,
                $"{subject} names {field} '{id}', which the map does not have",
                Field: "shops", Subjects: [id]);
    }

    /// <summary><b><c>OB27</c> and <c>OB28</c> — the two ways a capture board does not play as written.</b>
    /// Both are read off the document alone, because both are facts about what PGM will do with it rather
    /// than about any ground.
    ///
    /// <para>A point that leaves <c>required</c> off is a goal PGM requires, at every proto this studio reads,
    /// and a competitor holding all of its required goals ends the match — so a one-hill map finishes on the
    /// first capture. A point PGM never registers is outside it: <c>show="false"</c> clears the <c>stats</c>
    /// option and <c>GoalMatchModule.addGoal</c> returns early without that, so a hidden point ends
    /// nothing.</para>
    ///
    /// <para>A point that pays and has no <c>&lt;score&gt;</c> beside it pays nothing, because PGM builds the
    /// score module only for a document carrying that element. Asked of the points that <em>pay</em>: a point
    /// at <c>points="0"</c> is a payload's shape and scoring is not what it is for.</para>
    ///
    /// <para>Complaints on <c>OB26</c>'s precedent: the map compiles, builds and loads, and every point the
    /// studio authors already carries both — so the only way to reach either is an imported map or a hand
    /// edit.</para></summary>
    private static IEnumerable<Finding> CapturePoints(Dict doc)
    {
        var points = Entries(doc, "control_points").OfType<Dict>()
            .Where(point => point.GetValueOrDefault("show") is not false).ToList();
        if (points.Count == 0) yield break;

        var ends = points.Count(point => point.GetValueOrDefault("required") is null);
        if (ends > 0)
            yield return new Finding(ObjectiveRules.PointEndsTheMatch,
                $"{ends} of the map's {points.Count} capture point{(points.Count == 1 ? "" : "s")} "
                + $"{(ends == 1 ? "has" : "have")} no `required`",
                Severity.Complaint, Field: "control_points");

        var pays = points.Count(point => Num(point.GetValueOrDefault("points")) > 0
                                      || Num(point.GetValueOrDefault("owner_points")) > 0);
        if (pays > 0 && doc.GetValueOrDefault("score") is null)
            yield return new Finding(ObjectiveRules.PointScoresIntoNothing,
                $"{pays} of the map's capture points {(pays == 1 ? "pays its" : "pay their")} owner "
                + "and the map declares no `score`",
                Severity.Complaint, Field: "score");
    }

    private static double Num(object? value) => value switch
    {
        double number => number,
        long number => number,
        int number => number,
        _ => 0,
    };

    /// <summary><b><c>OB26</c> — a destroy map with no way to end.</b> A monument or a core is obsidian
    /// because obsidian reads as a goal, and that same slowness is what lets the defending team hold one for
    /// the whole match. The map's own answer is the mode ladder, and it takes two halves: a
    /// <c>&lt;modes&gt;</c> block, and each objective saying it takes them. Either half alone is the same map
    /// as neither, so both are asked here — off the finished document, which is the only reading that sees
    /// what was actually written rather than what an intent meant.
    ///
    /// <para>Asked of destroyables and cores alone. A wool is <em>carried</em> rather than broken, so a mode
    /// has nothing to do to it and a CTW map needs no ladder however long it runs.</para>
    ///
    /// <para>A <b>complaint</b>, on <c>PL3</c>'s precedent: the map compiles, builds and loads, and how long a
    /// match may run is the author's. The generator writes the ladder on every destroy map it makes, so the
    /// only way to reach this is to have said no on purpose or by hand — and a refusal there would block an
    /// author who meant it.</para></summary>
    private static IEnumerable<Finding> ModeLadder(Dict doc)
    {
        var goals = Entries(doc, "destroyables").Concat(Entries(doc, "cores")).ToList();
        if (goals.Count == 0) yield break;

        if (Entries(doc, "modes").Count == 0)
        {
            yield return new Finding(ObjectiveRules.NoModeLadder,
                $"the map has {goals.Count} destroy objective{(goals.Count == 1 ? "" : "s")} and no `modes`",
                Severity.Complaint, Field: "modes");
            yield break;
        }

        var deaf = goals.Count(goal => goal is Dict d
                                    && d.GetValueOrDefault("mode_changes") is not true
                                    && d.GetValueOrDefault("modes") is null);
        if (deaf > 0)
            yield return new Finding(ObjectiveRules.NoModeLadder,
                $"{deaf} of the map's {goals.Count} destroy objective{(goals.Count == 1 ? "" : "s")} "
                + $"{(deaf == 1 ? "has" : "have")} no `mode_changes` and no `modes`",
                Severity.Complaint, Field: "modes");
    }

    /// <summary>One of the document's top-level lists, or an empty one. A key that is absent and a key holding
    /// an empty list are the same answer to every question above, so they are not distinguished.</summary>
    private static List<object?> Entries(Dict doc, string key) =>
        doc.GetValueOrDefault(key) as List<object?> ?? [];

    /// <summary><b><c>OB36</c> — every flag whose starting post has no banner in <paramref name="banners"/>.</b>
    /// PGM looks for a banner in the block each place of the flag's default post is in, the composite's
    /// <c>fallback</c> or its first post, and refuses the map without one (<c>docs/pgm/flags.md</c> §2). A place
    /// stated as a point or a block is asked; a place stated as a wider region is not, since which of its blocks
    /// holds the banner is the world's to say.</summary>
    public static IEnumerable<Finding> BannerlessFlags(Dict doc, IReadOnlyCollection<(int X, int Y, int Z)> banners)
    {
        if (doc.GetValueOrDefault("flags") is not List<object?> { Count: > 0 }) yield break;
        var map = Deserializer.FromDict(doc);
        var standing = banners.ToHashSet();

        foreach (var flag in map.Flags)
        {
            var start = StartingPost(flag.Post ?? map.FlagPosts.FirstOrDefault(post => post.Id == flag.PostId));
            if (start is null) continue;
            var places = Blocks(start, map.Regions).ToList();
            if (places.Count == 0 || places.Any(standing.Contains)) continue;

            var (x, y, z) = places[0];
            yield return new Finding(ObjectiveRules.FlagWithoutBanner,
                $"flag '{flag.Id}' starts at {x}, {y}, {z}, and the scanned world has no banner there",
                Field: "flags", Subjects: [flag.Id]);
        }

        static FlagPost? StartingPost(FlagPost? post) => post is { IsComposite: true }
            ? StartingPost(post.Posts.FirstOrDefault(child => post.Fallback.Length > 0 && child.Id == post.Fallback)
                           ?? post.Posts[0])
            : post;

        static IEnumerable<(int X, int Y, int Z)> Blocks(FlagPost post, Dictionary<string, Region> regions)
        {
            if (post.Point is { } point) yield return Floored(point.X, point.Y, point.Z);
            foreach (var id in post.RegionIds)
                if (regions.GetValueOrDefault(id) is { Type: "block" or "point", PosX: { } x, PosY: { } y, PosZ: { } z })
                    yield return Floored(x, y, z);
        }

        static (int, int, int) Floored(double x, double y, double z) =>
            ((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
    }
}
