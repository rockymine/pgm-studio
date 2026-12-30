using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>The map document the XML is written from, as the export composes it.</summary>
/// <param name="Doc">The composed map document.</param>
/// <param name="Standing">Where the pieces of its intent stand, or null.</param>
/// <param name="Authored">Whether the studio authored the map from an intent.</param>
/// <param name="Banners">The blocks a scanned world holds a banner in, or null.</param>
/// <param name="Includes">The include ids the map's XML names, or null.</param>
public sealed record ComposedMap(
    Dict Doc, Standing? Standing, bool Authored, IReadOnlyCollection<BlockPlace>? Banners = null,
    IReadOnlyList<string>? Includes = null)
{
    /// <summary>The intent the document was composed from, or null.</summary>
    public MapIntent? Intent => Standing?.Intent;
}

/// <summary>The checks of the composed <c>map.xml</c>, asked by every export and by the pre-flight of an authored
/// map.</summary>
public static class MapFileCheck
{
    /// <summary>Every finding of <paramref name="map"/>, check by check.</summary>
    public static Findings Of(ComposedMap map) => new(
    [
        .. Gamemodes(map), .. Flags(map), .. IsAMap(map), .. WoolMonuments(map),
        .. SpawnPerTeam(map), .. UnresolvedIncludes(map), .. Loads(map), .. StatesBuildCeiling(map), .. Heights(map), .. Kits(map),
    ]);

    /// <summary><b><c>OB20</c> — every declared <c>gamemode</c> is one PGM has.</b> An id outside PGM's closed enum
    /// fails the whole map to load, whatever its origin.</summary>
    public static IEnumerable<Finding> Gamemodes(ComposedMap map) => XmlFields.Gamemode.Of(map.Doc);

    /// <summary><b><c>OB36</c> — every flag starts where the scanned world stands a banner</b>, asked of an authored
    /// map that ships its own world (<see cref="BannerlessFlags"/>).</summary>
    public static IEnumerable<Finding> Flags(ComposedMap map) =>
        map is { Authored: true, Banners: { } banners } ? BannerlessFlags(map.Doc, banners) : Findings.None;

    /// <summary><b><c>EX2</c>–<c>EX4</c>, <c>OB26</c>–<c>OB28</c>, <c>SH1</c> — the document is a map, and the map
    /// its intent stated</b> (<see cref="Playable"/>), asked of an authored map.</summary>
    public static IEnumerable<Finding> IsAMap(ComposedMap map) =>
        map.Authored ? Playable(map.Intent, map.Doc, map.Includes) : Findings.None;

    /// <summary>Every wool has a monument for each team that captures it.</summary>
    public static IEnumerable<Finding> WoolMonuments(ComposedMap map) => map.Authored
        ? [.. MapValidity.Check(map.Doc), .. map.Standing is { } standing ? WoolTeams.Monuments(standing.Intent, standing) : []]
        : Findings.None;

    /// <summary>Every include the map names has a body the studio knows, asked of all but those the export wrote itself.</summary>
    public static IEnumerable<Finding> UnresolvedIncludes(ComposedMap map) =>
        XmlFields.Include.Of([.. (map.Includes ?? []).Except(map.Authored ? MapXmlFile.WrittenIncludes : [])]);

    /// <summary>PGM loads the finished file (<see cref="LoadCheck"/>), asked of every map whatever its origin.</summary>
    public static IEnumerable<Finding> Loads(ComposedMap map)
    {
        var written = Deserializer.FromDict(map.Doc);
        written.Includes = [.. map.Includes ?? []];
        return LoadCheck.Of(new FinishedMap(XmlWriter.ToXml(written)));
    }

    /// <summary><b><c>EX9</c> — every team the document declares has a spawn naming it</b>, asked of an authored map.
    /// A document with no spawn at all is <c>EX2</c>'s and is not asked again here.</summary>
    public static IEnumerable<Finding> SpawnPerTeam(ComposedMap map) => map.Authored ? XmlFields.TeamSpawn.Of(map.Doc) : [];

    /// <summary>A height an authored map is missing, or states to no effect.</summary>
    public static IEnumerable<Finding> Heights(ComposedMap map)
    {
        if (!map.Authored || map.Standing is not { } standing) return Findings.None;
        var intent = standing.Intent;
        var spawns = intent.Spawns.Select((spawn, at) => (Spawn: spawn, Field: $"spawns[{at}].height"))
            .Where(entry => IntentCheck.Authored(entry.Spawn.Stamp)).ToList();
        var posts = (intent.Flags ?? []).SelectMany((flag, at) => flag.Posts
            .Select((post, index) => (Post: post, Field: $"flags[{at}].posts[{index}].height")))
            .Where(entry => IntentCheck.Authored(entry.Post.Stamp)).ToList();
        if (!standing.Unbuilt)
            return
            [
                .. standing.StandsOverNothing ? [Missing("observer.height")] : Array.Empty<Finding>(),
                .. spawns.Where(entry => entry.Spawn.Height is not null && standing.Seats(entry.Spawn)).Select(entry => Unused(entry.Field)),
                .. posts.Where(entry => entry.Post.Height is not null && standing.BannerOf(entry.Post) is not null).Select(entry => Unused(entry.Field)),
            ];
        return
        [
            .. intent.Observer is { Height: null } ? [Missing("observer.height")] : Array.Empty<Finding>(),
            .. spawns.Where(entry => entry.Spawn.Height is null).Select(entry => Missing(entry.Field)),
            .. (intent.Starts ?? []).Select((start, at) => (start, at)).Where(entry => entry.start.Height is null)
                .Select(entry => Missing($"starts[{entry.at}].height")),
            .. posts.Where(entry => entry.Post.Height is null).Select(entry => Missing(entry.Field)),
        ];

        static Finding Missing(string field) => new(ExportRules.HeightMissing,
            $"`{field}` is not stated, and there is no ground to stand it on", Severity.Complaint, Field: field);
        static Finding Unused(string field) => new(ExportRules.HeightUnused,
            $"`{field}` is stated, and the ground it is built on sets its height", Severity.Complaint, Field: field);
    }

    /// <summary>What a stated kit of an authored map leaves without effect or without what the long match needs.</summary>
    public static IEnumerable<Finding> Kits(ComposedMap map)
    {
        if (!map.Authored || map.Intent is not { Kits: { Count: > 0 } kits } intent) yield break;

        foreach (var (kit, at) in kits.Select((kit, at) => (kit, at)))
            foreach (var (piece, name) in new[]
                     {
                         (kit.Helmet, "helmet"), (kit.Chestplate, "chestplate"), (kit.Leggings, "leggings"), (kit.Boots, "boots"),
                     })
                if (piece is { TeamColor: true } && !piece.Material.Trim().StartsWith("leather", StringComparison.OrdinalIgnoreCase))
                    yield return new Finding(KitRules.ColourWithoutEffect,
                        $"kit '{kit.Id}' states `teamColor` on {piece.Material}, and only leather takes a colour",
                        Severity.Complaint, Field: $"kits[{at}].{name}.teamColor", Subjects: [kit.Id]);

        if (SpawnKit.Of(intent) is not { } spawn) yield break;

        if ((intent.Rage ?? map.Doc.GetValueOrDefault("rage") is true) && !spawn.Items.Any(KillsAtOnce))
            yield return new Finding(KitRules.RageWithoutWeapon,
                "the map has rage, and no weapon of the spawn kit has sharpness, and no bow has power",
                Severity.Complaint, Field: "kits", Subjects: [spawn.Id]);

        var goals = (intent.Destroyables?.Count ?? 0) + (intent.Cores?.Count ?? 0);
        if (DestroyKitPairing.PickaxeOf(spawn) is null && goals > 0 && intent.LongMatch == LongMatchEndings.EfficiencyVariables)
            yield return new Finding(KitRules.LongMatchWithoutPickaxe,
                $"the spawn kit has no pickaxe for the long match of `{LongMatchEndings.EfficiencyVariables}`",
                Severity.Complaint, Field: "longMatch", Subjects: [spawn.Id]);

        static bool KillsAtOnce(KitItemIntent item) =>
            item.Enchantments.Select(one => Enchantments.IdOf(one.Name)).Any(id =>
                id == Enchantments.IdOf("sharpness")
                || (id == Enchantments.IdOf("power") && item.Material.Split(':')[0].Trim().Equals("bow", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>A map states its build ceiling (<see cref="XmlFields.BuildCeiling"/>), asked whatever its origin.</summary>
    public static IEnumerable<Finding> StatesBuildCeiling(ComposedMap map) => XmlFields.BuildCeiling.Of(map.Doc);

    /// <summary>What is missing in a document about to be written: a spawn, a team, or a piece its intent states.</summary>
    /// <param name="intent">The intent the document was composed from, or null.</param>
    /// <param name="doc">The map document.</param>
    /// <param name="includes">The include ids the map's XML names, or null for none.</param>
    public static Findings Playable(MapIntent? intent, Dict doc, IReadOnlyList<string>? includes = null)
    {
        var findings = new List<Finding>(FieldCheck.Of(XmlFields.Played, doc));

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

        findings.AddRange(ModeLadder(doc, includes ?? []));
        findings.AddRange(CapturePoints(doc));
        return findings;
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
                $"{ends} of the map's {points.Count} control point{(points.Count == 1 ? "" : "s")} "
                + $"{(ends == 1 ? "has" : "have")} no `required`",
                Severity.Complaint, Field: "control_points");

        var pays = points.Count(point => Num(point.GetValueOrDefault("points")) > 0
                                      || Num(point.GetValueOrDefault("owner_points")) > 0);
        if (pays > 0 && doc.GetValueOrDefault("score") is null)
            yield return new Finding(ObjectiveRules.PointScoresIntoNothing,
                $"{pays} of the map's control points {(pays == 1 ? "pays its" : "pay their")} owner "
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

    private static IEnumerable<Finding> ModeLadder(Dict doc, IReadOnlyList<string> includes)
    {
        var goals = Entries(doc, "destroyables").Concat(Entries(doc, "cores")).ToList();
        if (goals.Count == 0 || includes.Contains(LongMatchEndings.EfficiencyVariables)) yield break;

        if (Entries(doc, "modes").Count == 0)
        {
            yield return new Finding(ObjectiveRules.NoModeLadder,
                $"the map has {goals.Count} destroy goal{(goals.Count == 1 ? "" : "s")} and neither `modes` nor the include `{LongMatchEndings.EfficiencyVariables}`",
                Severity.Complaint, Field: "modes");
            yield break;
        }

        var deaf = goals.Count(goal => goal is Dict d
                                    && d.GetValueOrDefault("mode_changes") is not true
                                    && d.GetValueOrDefault("modes") is null);
        if (deaf > 0)
            yield return new Finding(ObjectiveRules.NoModeLadder,
                $"{deaf} of the map's {goals.Count} destroy goal{(goals.Count == 1 ? "" : "s")} "
                + $"{(deaf == 1 ? "has" : "have")} no `mode_changes` and no `modes`",
                Severity.Complaint, Field: "modes");
    }

    /// <summary>One of the document's top-level lists, or an empty one. A key that is absent and a key holding
    /// an empty list are the same answer to every question above, so they are not distinguished.</summary>
    private static List<object?> Entries(Dict doc, string key) =>
        doc.GetValueOrDefault(key) as List<object?> ?? [];

    /// <summary>Every flag whose starting post, stated as a point or a block, has no banner in
    /// <paramref name="banners"/> (<c>OB36</c>).</summary>
    public static IEnumerable<Finding> BannerlessFlags(Dict doc, IReadOnlyCollection<BlockPlace> banners)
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

        static IEnumerable<BlockPlace> Blocks(FlagPost post, Dictionary<string, Region> regions)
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
