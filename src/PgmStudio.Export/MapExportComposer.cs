using System.Text;
using PgmStudio.Analysis.Scan;
using PgmStudio.Analysis.Playability;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Stamping;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Plan;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>The outcome of composing a map for export: either a refusal — the status it is answered under, the
/// gate's short label and the findings themselves — or the composed <c>map.xml</c>. For a sketch-originated map
/// <see cref="World"/> also carries the synthesised voxel world so the caller can bundle its region files.
/// <para>A refusal is handed over as findings rather than as a rendered body: this composer sits below
/// <c>Api</c>, and the layer that answers HTTP is the one that renders the envelope, so a caller cannot tell how
/// deep the refusal was raised.</para>
/// <para><b>Doc</b> — The composed map document, on success — what the XML was written from, and what a
/// post-export read (the coverage measure, a headless driver's own analysis) consumes without re-parsing the XML
/// it just wrote.</para>
/// <para><b>Remarks</b> — What the playability gate said that stops nothing (<c>OB26</c>–<c>OB28</c>), on
/// success, for the route to carry on the response beside the build's own declines.</para></summary>
public sealed record ExportComposition(
    Refusal? Refusal, string? Xml, BuiltWorld? World, Dict? Doc = null, IReadOnlyList<Finding>? Remarks = null);

/// <summary>
/// The shared pipeline behind <c>GET /map/{slug}/xml</c> and <c>GET /map/{slug}/export</c>: the
/// traversability gate, sketch-intent resolution, and XML composition — so the two routes can't drift, and
/// the reviewed XML is exactly what ships. For a sketch map it builds the world and re-projects the resolved
/// intent (snapped spawns + auto-derived monument locations) so the XML agrees with the world; the build +
/// compose run under one guard, surfacing any failure as a structured error.
///
/// <para>Pure — no DB, no IO. Everything the store would otherwise supply (whether the map is intent-authored,
/// the traversability segments, the stored authoring intent for a sketch map, the cached surface palette and
/// spawn-ore renewables for everything else) is loaded by the caller and handed in, which is what lets a
/// headless driver reach this without reaching a database.</para>
/// </summary>
public static class MapExportComposer
{
    /// <summary><b>isIntent</b> is whether the map was authored through the declarative intent model — gates the
    /// traversability check below (corpus maps have none and export unconditionally).
    /// <para><b>segments</b> — The map's scanned layer segments, for the traversability check. Only read when
    /// <paramref name="isIntent"/> is true; null when the map was never scanned.</para>
    /// <para><b>intent</b> — The stored authoring intent. Required (and always non-null in practice) when
    /// <paramref name="layoutBytes"/> is not null — a sketch-originated map resolves it against the world it
    /// builds; ignored otherwise.</para>
    /// <para><b>worldBlocks</b> — Every block id the scanned world holds, for a non-sketch intent map's
    /// <c>itemremove</c>. Ignored for a sketch map, which has no scanned world.</para>
    /// <para><b>resources</b> — The cached resource blocks, for a non-sketch intent map's renewables. Ignored for
    /// a sketch map, which derives its own renewable cubes from the world it just built.</para>
    /// <para><b>accounts</b> — The tree builders the layout names (<see cref="TreeBuilderCredits.Named"/>) that the
    /// caller resolved to accounts, so their credit is written by uuid. Null credits every one by name.</para>
    /// <para><b>banners</b> — The block every banner the world scan found stands in, for a non-sketch intent map's
    /// flags (<see cref="BannerlessFlags"/>). Ignored for a sketch map, whose build stands its own.</para></summary>
    public static ExportComposition Compose(
        Dict doc, byte[]? layoutBytes, bool isIntent, SegmentIndex? segments, MapIntent? intent,
        IReadOnlyCollection<int>? worldBlocks, IReadOnlyList<(string Type, int X, int Y, int Z)> resources,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null,
        IReadOnlyCollection<(int X, int Y, int Z)>? banners = null)
    {
        try
        {
            // Sketch-originated: synthesise the world, re-project the resolved intent so the XML agrees with
            // it, then compose (no scanned surface/resources for a sketch map). Every gate a sketch map is
            // held to is inside that call rather than in front of it, so a driver reaching it directly is
            // judged by the same chain this route is.
            if (layoutBytes is not null)
                return BuildAndCompose(doc, Encoding.UTF8.GetString(layoutBytes), intent!, accounts: accounts);

            // OB20 — every declared <gamemode> against PGM's own closed enum. Checked first on this leg, and
            // against every map regardless of origin or world state: it needs no ground and no built intent,
            // and an id outside PGM's enum fails the whole map to load (MapInfoImpl.parseGamemodes) however
            // clean everything else is.
            if (RefuseUnknownGamemode(doc) is { } gamemodeRefusal) return gamemodeRefusal;

            // OB36 — PGM loads a flag only where a banner stands at its starting post, and an imported world's
            // banners are the ones its scan found.
            if (isIntent && BannerlessFlags(doc, banners ?? []).ToList() is { Count: > 0 } bannerless)
                return Refuse("flag without a banner", bannerless);

            // EX1 — an intent-authored map must be traversable before it can export (§9), judged over the
            // world scanned into the store. A map that ships its own world has no authored ground to be held
            // to, so it is exempt.
            if (isIntent && RefuseUntraversable(doc, WorldWalk.Ground(doc, segments)) is { } cutOff) return cutOff;

            // EX2 — asked of an intent-authored map that is not sketch-originated, where there is a document
            // to read and no resolved intent to compare it against. A corpus map is exempt for the reason the
            // traversability gate exempts it: 281 of the 1,616 maps in the two corpora declare no team at all,
            // and an FFA map with none is not a broken map.
            var playable = isIntent ? Playable(null, doc) : null;
            if (playable is { Refuses: true })
                return Refuse("not a playable map", [.. playable.Refusals]);

            // Other maps get plain XML (they already ship a world). Intent maps additionally get the world's
            // clutter + spawn-ore renewables, both read at scan — never triggering a world scan on export.
            var xml = MapXmlComposer.Compose(doc, isIntent, worldBlocks, resources);
            return new(null, xml, null, Remarks: playable is null ? null : [.. playable.Complaints]);
        }
        catch (DressingParseException ex)
        {
            // A malformed dressing document is an authoring error, not a reason to export the map bare —
            // refused by name rather than silently read as though nothing had been placed.
            return Refuse("dressing document invalid", [ex.Finding], 422);
        }
        // Anything else is not this gate's to name, so it propagates: the API's middleware logs the trace and
        // answers RQ2, and the headless driver gets the exception it can debug. Catching it here would answer
        // the studio's own fault as the caller's, and this composer has no logger to keep the trace in.
    }

    /// <summary>The sketch leg of the export, and the one chain every caller runs so none can drift past
    /// another's gates: refuse an unloadable gamemode, build the world,
    /// gate the goals against the ground the rasterizer actually produced, project the resolved intent, judge
    /// what the document says and whether it can be walked, compose the XML.
    /// <paramref name="decorate"/> runs after the intent is projected and before the document is judged —
    /// where a driver states identity the intent does not carry (name, version, objective, authors).
    /// Exceptions propagate; <see cref="Compose"/> is the caller that turns them into structured errors, and
    /// a headless driver keeps its own crash semantics.
    /// <para><b>Every gate a sketch map is held to is in this chain</b>, so which door a caller came through
    /// cannot change what it is judged by.</para>
    /// <para>The tree builders' credits (<see cref="TreeBuilderCredits"/>) are added last, after
    /// <paramref name="decorate"/>, so a person the driver credits is not credited twice;
    /// <paramref name="accounts"/> is <see cref="Compose"/>'s.</para></summary>
    public static ExportComposition BuildAndCompose(
        Dict doc, string layoutJson, MapIntent intent, Action<Dict>? decorate = null,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null)
    {
        // OB20 — every declared <gamemode> against PGM's own closed enum. First, because it needs no ground
        // and no built intent, and an id outside PGM's enum fails the whole map to load
        // (MapInfoImpl.parseGamemodes) however clean everything else is.
        if (RefuseUnknownGamemode(doc) is { } gamemodeRefusal) return gamemodeRefusal;

        // SK2 — a board whose extent is past what the studio will realize is refused before the build, not
        // during it: the cost is paid per column of the extent whether or not ground is drawn there. Asked in
        // the shared leg, so a headless driver is refused by the same measure the HTTP export is.
        if (SketchLayoutCheck.Check(layoutJson) is { Refuses: true } oversized)
            return Refuse("the board cannot be built as drawn", [.. oversized.Refusals], 422);

        var built = BuiltWorlds.Of(layoutJson, intent);
        var goals = built.ResolvedIntent;

        // The ground this export ships, as the build itself read it. A sketch map's stored segments are
        // whatever the last `sketch/finish` rasterized, and a subtract cut, a modifier or an edit after
        // the finish each move where ground is without re-entering that stage — so the layout in hand is the
        // only reading that describes the world about to be written, and it is the build's reading rather
        // than a second one taken beside it.
        var columns = built.Columns!;

        // OB17 — asked against the ground the rasterizer actually produced, not the plan's rectangles. A map
        // begun in Sketch never passes the compile gate at all, so this is the only place every export is
        // checked.
        if (RefuseObjectivePlacement(columns, goals, built.Shells) is { } placementRefusal) return placementRefusal;

        // OB37, OB38 — every monument and core floats over the world just built, and stands over ground at y 0.
        if (CheckGoalsFloat(built.World, goals) is { Count: > 0 } floating) return Refuse("objectives do not float", [.. floating]);

        IntentGenerator.Apply(doc, goals);
        decorate?.Invoke(doc);

        // EX1 — the map must be walkable from its spawns to everything a match needs (§9), over the world
        // this export writes — its houses, trees and lava standing where they stand — bridged where the
        // document the projection has just written grants building. It reads the spawns, wools and goals
        // the slices emit, so it cannot be asked before them.
        if (RefuseUntraversable(doc, BuiltWalk.Ground(built, doc)) is { } cutOff) return cutOff;

        // EX2/EX3 — after the ground's gates, because it reads the document the slices have just written and
        // compares it against the intent they were written from. Every gate above it quantifies over a
        // collection and so passes a board with nothing on it.
        var playable = Playable(goals, doc);
        if (playable.Refuses)
            return Refuse("not a playable map", [.. playable.Refusals]);

        // The board's play rules — its pieces, the walks a match needs over the ground and the build cells, and
        // where the pieces meet that ground — asked by the call GET /findings answers, so a refusal the sketch
        // shows is the refusal that stops its export.
        if (SketchPlayCheck.Check(layoutJson, intent) is { Refuses: true } unplayable)
            return Refuse("the board is not playable as drawn", [.. unplayable.Refusals]);

        // Every check of the built world (Checks, CheckStation.World), asked once here. A check raises a complaint
        // first; one its rule's policy makes a refusal stops the export like any gate.
        var worldChecks = Checks.Run(CheckStation.World, built);
        if (worldChecks.Refuses) return Refuse("the built world fails a check", [.. worldChecks.Where(f => f.Refuses)]);

        TreeBuilderCredits.Apply(doc, built.Dressing.TreeBuilders, accounts);
        var renewCubes = WorldBuilder.RenewableCubeFootprints(goals, built.Shells);
        var sketchXml = MapXmlComposer.Compose(doc, isIntent: true, worldBlocks: null, resources: [], renewCubes);
        return new(null, sketchXml, built, doc, [.. playable.Complaints, .. worldChecks]);
    }

    // ── OB20 — every declared <gamemode> must resolve against PGM's own closed enum ────────────────────────

    /// <summary>The rule ids the export gate owns itself. The rest it enforces for another document and cites
    /// that document's own id — <see cref="ObjectiveRules"/> for a goal, a gamemode or a prop in a clearance,
    /// and <see cref="DressingRules.UnreadableField"/> for a dressing document that will not parse.</summary>
    internal static class ExportRules
    {
        /// <summary>A waypoint has no route to the rest of the waypoints.</summary>
        /// <remarks>Either add a build region to <c>zones</c> between the waypoint and the rest, or move the
        /// waypoint the finding names onto ground the other waypoints reach.</remarks>
        [Rule(RuleCategory.Unplayable, RuleConcern.World, RuleConcern.Terrain)]
        public const string NotTraversable = "EX1";

        /// <summary>A map has no spawn.</summary>
        /// <remarks>Add a spawn to the <c>spawns</c> of the game settings.</remarks>
        [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Spawn)]
        public const string NoSpawn = "EX2";

        /// <summary>The studio failed to write any spawn, team, wool, monument or core of a kind the game settings
        /// state.</summary>
        /// <remarks>Report the error with the <c>error</c> and <c>message</c> of the response.</remarks>
        [Rule(RuleCategory.Internal, RuleConcern.Intent, RuleConcern.World, RuleConcern.Studio)]
        public const string NotCarried = "EX3";

        /// <summary>A map with a wool, a monument or a core has no team.</summary>
        /// <remarks>Add a team to the <c>teams</c> of the game settings.</remarks>
        [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective)]
        public const string NoTeam = "EX4";

        /// <summary>The observer platform, 6 by 6 blocks, overlaps a block the map builds at or above its stated
        /// height.</summary>
        /// <remarks>Set the <c>globals.observerY</c> of the plan to a height above the highest block the map builds
        /// under the platform.</remarks>
        [Rule(RuleCategory.Unsatisfiable, RuleConcern.Intent, RuleConcern.World)]
        public const string ObserverSeated = "EX5";

        /// <summary>A map has no author.</summary>
        /// <remarks>Add an author with a <c>name</c> to the <c>meta.authors</c> of the game settings.</remarks>
        [Rule(RuleCategory.Unsatisfiable, RuleConcern.Intent, RuleConcern.World)]
        public const string NoAuthor = "EX6";
    }

    // ── EX2 · EX3 · EX4 — is this a map, and is it the map its author stated? ──────────────────────────────

    /// <summary> Whether the document about to be written is a map at all, and whether it is the map the intent
    /// stated. <para><b>Every other gate here quantifies over a collection, so a board with nothing on it
    /// satisfies all of them.</b> <c>OB17</c> asks whether a goal stands in void, <c>OB19</c> whether a prop
    /// crowds one, and the traversability check whether spawn and wool points reach each other — over empty
    /// lists, each is vacuously true. Two authoring-trial boards exported clean on exactly that: a ten-line
    /// <c>map.xml</c> with a name, a gamemode, an empty objective and a hunger rule, and every stage answered
    /// 200.</para>
    /// <para><b>The second question is the one those boards actually needed.</b> Their plan carried two spawns
    /// and two destroyables. The author did state them; they were lost somewhere between the plan and the export,
    /// which is a harder failure than an author writing nothing and is invisible to any gate reading one side
    /// alone. This is the last point that sees both, so it is where the two are compared.</para>
    /// <para><b>Almost nothing here is a judgement about how a map plays.</b> A map with no spawn cannot be
    /// entered, which is mechanical; a count that went in and did not come out is arithmetic. The one ruling is
    /// the author's and is stated as such: the three gamemodes the studio authors — CTW, DTM, DTC — are played by
    /// teams, so a map that states an objective must state who contests it.</para>
    /// <para>Whether a map needs an objective <em>at all</em> is still not asked here. <c>PL3</c> already says a
    /// plan with no goal has nothing to win, as a complaint because which goal a map carries is the author's, and
    /// a second copy of one rule under an export id is the duplication the shared vocabulary exists to prevent.
    /// The complaints this gate does raise ride the export's <see cref="ExportComposition.Remarks"/>.</para>
    /// <para><b>intent</b> — The resolved intent, where one is in hand. Null on a path that has only the
    /// document, which leaves the carried-through comparison unasked rather than guessed at.</para></summary>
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

    /// <summary>One refusal, for the layer above to answer in the one envelope every gate in the studio
    /// refuses in. 409 is this composer's usual status — a document that is well-formed and conflicts with
    /// what the map is — and the two that are not say so.</summary>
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

    private static ExportComposition Refuse(string error, IReadOnlyList<Finding> findings, int status = 409) =>
        new(new Refusal(status, error, findings), null, null);

    private static ExportComposition? RefuseUnknownGamemode(Dict doc)
    {
        var declared = (doc.GetValueOrDefault("gamemode") as List<object?> ?? [])
            .Select(g => g as string ?? "").Where(g => g.Length > 0).ToList();
        var unknown = declared.Where(id => !Gamemodes.IsKnownId(id)).ToList();
        if (unknown.Count == 0) return null;

        return Refuse("unknown gamemode",
        [
            new Finding(ObjectiveRules.UnknownGamemode,
                $"the map's `gamemode` names {Wording.Ids(unknown)}, "
                + "which PGM does not have",
                Field: "gamemode", Subjects: unknown),
        ]);
    }

    // ── EX1 — can the map be walked? ──────────────────────────────────────────────────────────────────────

    /// <summary>The traversability judgement, in the one shape both legs answer it in: the ground a walk runs
    /// over, against the spawns, wools and goals the document declares. Null when everything a match needs
    /// can reach everything else.</summary>
    private static ExportComposition? RefuseUntraversable(Dict doc, WalkGround ground)
    {
        var walk = Traversability.Check(doc, ground);
        if (walk.Connected) return null;

        return Refuse("not traversable",
        [
            new Finding(ExportRules.NotTraversable, walk.Message,
                Subjects: [.. walk.Isolated.Select(isolated => isolated.For is { } team
                    ? $"{isolated.Kind} {isolated.Name} (for {team})"
                    : $"{isolated.Kind} {isolated.Name}")]),
        ]);
    }

    // ── OB17 — objective placement, over the ground the rasterizer actually produced ──────────────────────

    private static ExportComposition? RefuseObjectivePlacement(
        IReadOnlyList<ColumnSegment> columns, MapIntent goals, RoomShells shells)
    {
        var findings = CheckGoalPlacement(columns, goals, shells);
        return findings.Count == 0 ? null : Refuse("objective placement", [.. findings]);
    }

    /// <summary> <b><c>WX11</c> — every stamped structure the ground beside it falls away from.</b> A
    /// foundation seals the column under the whole footprint and levels it at the footprint's own highest, so
    /// where the cell beside a building sits well below the floor it stands on, what the building shows the
    /// world is a sheer face of bedrock: a wall nobody drew, at a height nobody chose.
    /// <para><b>Ground the board drew, and only that.</b> A neighbour that is void is the edge of the map
    /// rather than a face, and a structure at the rim is where the board stops — the same line <c>DR-DRY</c>
    /// draws for water meeting the void. Measuring against it reported the floor's own height above y=0 as
    /// though it were a step, so every structure at the rim raised one and the number it carried was its
    /// altitude.</para>
    /// <para><b>And only what lays a foundation is asked</b> (<see cref="StructureStamper.FoundationKinds"/>),
    /// from the floor <see cref="StructureStamper.FoundationLevel"/> levels it to — the stamp's own reading,
    /// which is the height of every cell in the footprint because the stamp levelled them to it. A placed
    /// building lays none: it seats on its lowest column and digs the rest out. A bedrock wall, a redstone
    /// line and a goal's buried plate level nothing either, so against a footprint that spans a step — a wall sitting on the seam between two pieces —
    /// the maximum belongs to one row and the neighbour that wins is beside the other, and the drop reported
    /// is between two cells that never meet.</para>
    /// <para>Read off the provenance rather than the intent, so it covers every stamping of such a thing by
    /// the identity each already recorded. A complaint: a building on a ledge is a real thing to draw, and
    /// the world builds either way.</para>
    /// <para><b>surface</b> — The <b>terrain's</b> tops, cell by cell — <see cref="BuiltWorld.Surface"/>. Not the
    /// board's highest: what stands over a cell is not what a building beside it steps down to, and a balloon
    /// flying over a field would read as a fifty-block plinth under the room beside it.</para></summary>
    /// <para>Each finding states the edit that settles it: a Level modifier at the structure's own floor over
    /// a ring two cells past its footprint on every side.</para>
    public static Findings CheckStructureSites(
        IReadOnlyDictionary<(int X, int Z), int> surface, WorldProvenance provenance)
    {
        var byOwner = new Dictionary<string, List<(int X, int Z)>>();
        foreach (var (cell, pass, owner) in provenance.Claims)
        {
            if (pass != ProvenancePass.Structure || owner is not { } stamp) continue;
            // Only what lays a foundation. The fault here is a foundation's own face, measured from the
            // floor the foundation levels to. See StructureStamper.FoundationKinds.
            if (!StructureStamper.FoundationKinds.Contains(stamp.Kind)) continue;
            var identity = $"{stamp.Kind}:{stamp.Unit}:{stamp.Image}";
            if (!byOwner.TryGetValue(identity, out var cells)) byOwner[identity] = cells = [];
            cells.Add(cell);
        }

        var findings = new List<Finding>();
        foreach (var (identity, cells) in byOwner.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var footprint = cells.ToHashSet();
            var floor = StructureStamper.FoundationLevel(surface, cells);
            int worst = 0, atX = 0, atZ = 0;
            foreach (var (x, z) in cells)
                foreach (var (nx, nz) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                {
                    if (footprint.Contains((nx, nz))) continue;
                    // Only ground the board drew is measured against. A neighbour with no ground is where the
                    // board stops, not a face the structure presents to it: there is nothing to bring up to
                    // the building and nothing for a player to fail to climb. Comparing against it also has
                    // no drop to state — the fall would be the floor's own height above y=0, which is the
                    // structure's altitude wearing the name of a step.
                    if (!surface.TryGetValue((nx, nz), out var beside)) continue;
                    var drop = floor - beside;
                    if (drop > worst) (worst, atX, atZ) = (drop, nx, nz);
                }

            if (worst <= 1) continue;
            findings.Add(new Finding(RoomFrameRules.StructureOnAPlinth,
                $"{identity.Replace(":", " ")} stands {worst} blocks above the ground beside it at "
                + $"({atX}, {atZ}), more than 1 block",
                Severity.Complaint, Subjects: [identity], Edit: BenchEdit(identity, cells, floor)));
        }
        return findings;
    }

    /// <summary>The change that meets a structure on falling ground: a Level modifier at the structure's own
    /// floor over a ring two cells past its footprint, so the ground beside it is level with it rather than
    /// under it. It does not fan under the symmetry: every image of a structure states its own.</summary>
    private static DocumentEdit BenchEdit(string identity, List<(int X, int Z)> cells, int floor)
    {
        int minX = cells.Min(cell => cell.X) - 2, maxX = cells.Max(cell => cell.X) + 2;
        int minZ = cells.Min(cell => cell.Z) - 2, maxZ = cells.Max(cell => cell.Z) + 2;
        var unit = identity.Split(':') is { Length: 3 } parts ? $"{parts[1]}-{parts[2]}" : identity;
        return DocumentEdit.Of(MapDocuments.Layout, "modifiers", DocumentEdit.Add,
            new
            {
                id = $"bench-{unit}", op = ModifierOps.Level, top = floor,
                mask = new
                {
                    areas = new[]
                    {
                        new
                        {
                            kind = MaskKinds.Polygon,
                            points = new[] { new[] { minX, minZ }, new[] { maxX, minZ }, new[] { maxX, maxZ }, new[] { minX, maxZ } },
                        },
                    },
                    mirror = false,
                },
            },
            $"add a Level modifier at {floor} over x between {minX} and {maxX}, z between {minZ} and {maxZ} "
            + "to `modifiers`");
    }

    /// <summary>
    /// <b><c>OB17</c> — every goal that stands where a goal may not: over the void, inside a spawn room, or
    /// inside a wool room.</b> Asked against the ground the rasterizer actually produced rather than the
    /// plan's rectangles, so it reads the world about to be written; a map begun in Sketch never passes the
    /// compile gate at all, which is what makes this the only reading every map gets.
    ///
    /// <para>Public because the export is not the only place worth asking it. It refuses here, where a map in
    /// that state cannot be shipped; <c>POST …/sketch/columns</c> asks the same question of the same build and
    /// carries the answer as complaints, so an author hears it while drawing rather than at the door.</para>
    /// </summary>
    public static Findings CheckGoalPlacement(
        IReadOnlyList<ColumnSegment> columns, MapIntent goals, RoomShells shells)
    {
        var groundColumns = columns.Select(column => (column.X, column.Z)).ToHashSet();
        bool IsLand(int x, int z) => groundColumns.Contains((x, z));
        var findings = ObjectivePlacement.Check(PlacedGoals(goals), IsLand, KeepOuts(goals, shells)).ToList();

        // A wool monument over the void the same way: it is not a PlacedGoal — its room is its own keep-out,
        // which the footprint check would misread as the goal reaching into it — but a monument with no
        // column under it can be neither reached nor won, and only this gate sees the resolved location.
        foreach (var wool in goals.Wools ?? [])
            foreach (var monument in wool.Monuments)
                if (!IsLand((int)Math.Floor(monument.Location.X), (int)Math.Floor(monument.Location.Z)))
                    findings.Add(new Finding(ObjectiveRules.WoolMonumentOverVoid,
                        $"wool monument of '{monument.Team}' on the wool of '{wool.Owner}' has void under it at "
                        + $"({(int)Math.Floor(monument.Location.X)}, {(int)Math.Floor(monument.Location.Z)})",
                        Subjects: [wool.Owner]));

        findings.AddRange(GoalsSharingGround(goals));
        return findings;
    }

    /// <summary><b><c>OB37</c>, <c>OB38</c> — every monument and core floats over the ground under it.</b> A goal on
    /// the floor is trivially covered and a core on it cannot leak, so under each column of its structure there is at
    /// least its <c>float</c> of air before whatever stands below; and every one of those columns has a block at y 0,
    /// or PGM's void rule refuses breaking the goal's block and placing the lava it lets out. Asked of the world as
    /// built, so a tree, a house or a wall standing under a goal is seen, and skipped for a goal switching its
    /// <c>floatCheck</c> off. The defence chest the build stands on the ground under every goal is the goal's own
    /// supply, reached through the gap, so it counts as the gap.</summary>
    public static Findings CheckGoalsFloat(VoxelWorld world, MapIntent goals)
    {
        var findings = new List<Finding>();
        void Ask(string kind, string name, BlockBox? structure, int floats, string[]? off)
        {
            if (structure is not { } box || !StampSwitches.On(off, StampSwitches.FloatCheck)) return;
            var shortest = int.MaxValue;
            var bare = new List<(int X, int Z)>();
            for (var x = box.MinX; x <= box.MaxX; x++)
            for (var z = box.MinZ; z <= box.MaxZ; z++)
            {
                var lowest = Enumerable.Range(box.MinY, box.MaxY - box.MinY + 1)
                    .Where(y => world.GetBlock(x, y, z).Id != Blocks.Air).DefaultIfEmpty(-1).Min();
                if (lowest < 0) continue;
                var air = 0;
                for (var y = lowest - 1; y > 0 && Clear(world.GetBlock(x, y, z).Id); y--) air++;
                shortest = Math.Min(shortest, air);
                if (world.GetBlock(x, 0, z).Id == Blocks.Air) bare.Add((x, z));
            }
            if (shortest < floats)
                findings.Add(new Finding(ObjectiveRules.FloatShort,
                    $"{kind} '{name}' at ({box.MinX}, {box.MinY}, {box.MinZ}) has {shortest} blocks of air under it, "
                    + $"less than its float of {floats}", Subjects: [name], Measured: new Measurement(shortest, Low: floats)));
            if (bare.Count > 0)
                findings.Add(new Finding(ObjectiveRules.VoidUnderGoal,
                    $"{kind} '{name}' has {bare.Count} of its columns with nothing at y 0, first at ({bare[0].X}, 0, {bare[0].Z})",
                    Subjects: [name]));
        }
        static bool Clear(int block) => block is Blocks.Air or Blocks.Chest;
        foreach (var goal in goals.Destroyables ?? [])
            Ask("monument", goal.Id.Length > 0 ? goal.Id : goal.Name, goal.Box, goal.Float, goal.StampsOff);
        foreach (var core in goals.Cores ?? [])
            Ask("core", core.Id.Length > 0 ? core.Id : core.Name, core.Box, core.Float, core.StampsOff);
        return findings;
    }

    /// <summary><b><c>OB24</c> — two goals built into the same blocks.</b> Asked over the resolved boxes,
    /// which is the only reading that knows how big each structure came out: a plan states a marker and a
    /// style, and the volume around it is settled by the stamper.
    ///
    /// <para>The cause is nearly always the orbit rather than the author's hand. A goal occupies its own
    /// position <em>and every image of it</em>, so a second goal drawn where the symmetry maps the first
    /// lands inside it — and the plan, which reads the two as distinct placements at distinct coordinates,
    /// has nothing to object to. The boxes are what disagree, and they only exist here.</para></summary>
    private static IEnumerable<Finding> GoalsSharingGround(MapIntent goals)
    {
        var placed = PlacedBoxes(goals).ToList();
        for (var i = 0; i < placed.Count; i++)
            for (var j = i + 1; j < placed.Count; j++)
            {
                if (!placed[i].Box.Intersects(placed[j].Box)) continue;
                yield return new Finding(ObjectiveRules.GoalsShareGround,
                    $"the {placed[i].Kind} '{placed[i].Name}' {Span(placed[i].Box)} and "
                    + $"the {placed[j].Kind} '{placed[j].Name}' {Span(placed[j].Box)} overlap",
                    Subjects: [placed[i].Name, placed[j].Name]);
            }
    }

    /// <summary>A box as a reader checks it in-game: the two corners, nothing else. The record's own
    /// <c>ToString</c> prints its derived widths too, which is three numbers of noise per corner in a
    /// sentence whose whole job is a coordinate.</summary>
    private static string Span(BlockBox box) =>
        $"from ({box.MinX}, {box.MinY}, {box.MinZ}) to ({box.MaxX}, {box.MaxY}, {box.MaxZ})";

    /// <summary>Every destroyable and core as the volume it was stamped into, named as a player meets it.</summary>
    private static IEnumerable<(string Kind, string Name, BlockBox Box)> PlacedBoxes(MapIntent goals)
    {
        foreach (var destroyable in goals.Destroyables ?? [])
            if (destroyable.Box is { } box)
                yield return ("monument", GoalName(destroyable.Name, destroyable.Owner), box);
        foreach (var core in goals.Cores ?? [])
            if (core.Box is { } box)
                yield return ("core", GoalName(core.Name, core.Owner), box);
    }

    // Every destroyable/core as ground rather than as a marker, from the resolved intent's own stamped box —
    // the ground kept open is then the ground the structure occupies by construction (OB8), the same reason
    // the compile-time reading resolves the footprint from the piece rather than trusting the marker.
    private static IEnumerable<PlacedGoal> PlacedGoals(MapIntent goals)
    {
        foreach (var destroyable in goals.Destroyables ?? [])
            if (destroyable.Box is { } box)
                yield return new PlacedGoal("monument", GoalName(destroyable.Name, destroyable.Owner), Rect(box));
        foreach (var core in goals.Cores ?? [])
            if (core.Box is { } box)
                yield return new PlacedGoal("core", GoalName(core.Name, core.Owner), Rect(box));
    }

    // The stamped rooms a goal may not reach into: every spawn's and every wool's resolved frame, read
    // through the same public frame resolution WorldBuilder itself stamps by, so the export gate can
    // never disagree with the world it just built.
    private static List<GoalKeepOut> KeepOuts(MapIntent goals, RoomShells shells)
    {
        var keepOuts = new List<GoalKeepOut>();
        foreach (var spawn in goals.Spawns)
        {
            var frame = WorldBuilder.SpawnRoom(spawn, shells.Spawn).Frame;
            keepOuts.Add(new GoalKeepOut("spawn", spawn.Team, new BlockRect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)));
        }
        foreach (var wool in goals.Wools ?? [])
        {
            var frame = WorldBuilder.WoolFrame(wool, shells.Wool);
            keepOuts.Add(new GoalKeepOut("wool room", wool.Owner, new BlockRect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)));
        }
        return keepOuts;
    }

    private static string GoalName(string name, string owner) => name.Length > 0 ? name : owner;

    // ObjectiveFootprint/ObjectivePlacement speak the stamper's inclusive block box; BlockRect's max is
    // exclusive (the same conversion PlanValidator's compile-time reading makes).
    private static BlockRect Rect(BlockBox box) => new(box.MinX, box.MinZ, box.MaxX + 1, box.MaxZ + 1);

}
