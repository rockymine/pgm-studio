using PgmStudio.Domain;
using PgmStudio.Vocabulary;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Export;

namespace PgmStudio.Api.Services;

using Dict = Dictionary<string, object?>;

/// <summary>The Configure Export phase's checks over a stored map — the checks <c>GET /map/{slug}/preflight</c>
/// answers and the report reads, and the export verdict they come to.</summary>
public static class Preflights
{
    /// <summary>The pre-flight of <paramref name="map"/>: what each check found, the log a reader scans, and
    /// whether the export gate is open. A map not authored from intent has nothing to pre-flight and says
    /// so.</summary>
    public static async Task<PreflightDto> OfAsync(
        MapRow map, MapReader reader, FeatureData feature, MapArtifactStore artifacts, CancellationToken ct)
    {
        var slug = map.Slug;
        var doc = await reader.ReadDocAsync(map, ct);

        if (!await artifacts.HasAsync(map.Id, ArtifactKind.MapIntentJson, ct))
        {
            return new PreflightDto(false, false, [], ["this map was not authored from intent — nothing to pre-flight"], null);
        }
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);

        // A board the studio builds is judged by the document the export composes: the intent the build resolved,
        // projected onto the stored document.
        var built = await feature.BuiltAsync(map.Id, ct);
        var composedFrom = intent;
        if (built is ({ } world, _))
        {
            IntentGenerator.Apply(doc, world.ResolvedIntent);
            composedFrom = world.ResolvedIntent;
        }

        // The objectives the map carries, whichever they are, and nothing it does not.
        var objectives = new (int Count, string Noun)[]
        {
            (intent.Wools?.Count ?? 0, "wool"), (intent.Destroyables?.Count ?? 0, "monument"), (intent.Cores?.Count ?? 0, "core"),
            (intent.ControlPoints?.Count ?? 0, "capture point"), (intent.Flags?.Count ?? 0, "flag"),
            (intent.ScoreBoxes?.Count ?? 0, "score box"),
        }.Where(entry => entry.Count > 0).Select(entry => Wording.Count(entry.Count, entry.Noun, entry.Noun == "score box" ? "score boxes" : null));
        var log = new List<string>
        {
            $"Written: {string.Join(" · ", [Wording.Count(ListCount(doc, "teams"), "team"), .. objectives])}"
                + (intent.KillPoints > 0 ? " · kills score" : "")
                + $" · {DictCount(doc, "regions")} regions · {DictCount(doc, "filters")} filters · {ListCount(doc, "apply_rules")} apply-rules",
        };

        // The Xml and Walk stations the export asks, over the document as stored and the walk the export takes;
        // a gate that raises nothing says so in the log. The checks of the scan beside them say why when they
        // cannot run, since missing data is not a fault of the map.
        var drawn = built is not null;
        var declared = DeclaredGoals.Of(doc, intent);
        var walk = await feature.WalkAsync(map.Id, doc, declared, ct: ct);
        var asked = new List<(string Gate, Findings Findings)>([
            .. Checks.Each(CheckStation.Xml,
                new ComposedMap(doc, composedFrom, Authored: true, drawn ? null : await feature.BannersAsync(map.Id, ct),
                    MapXmlComposer.Includes(doc, isIntent: true))),
            .. Checks.Each(CheckStation.Walk, walk)]);
        if (asked.Where(entry => entry.Findings.Count == 0).Select(entry => entry.Gate).ToList() is { Count: > 0 } passed)
            log.Add($"Nothing found by: {string.Join(", ", passed)}.");

        var (zones, segments) = await feature.ZonesAsync(map.Id, doc, ct);
        var overVoid = OverTheVoid(zones, intent, log);
        var (reach, buildZone) = BuildZoneReach(zones, segments?.OccupiedColumns() ?? [], intent, log);
        var woolIslands = WoolIslandsOf(intent, await IslandTeamLookup.OfAsync(feature, map.Id, intent, ct), log);

        Findings found = new([.. asked.SelectMany(entry => entry.Findings), .. overVoid, .. reach, .. woolIslands]);
        foreach (var finding in found) log.Add($"{finding.Rule}: {finding.Message}");

        // The first gate that refuses closes the export, as it does the export itself; the rest are complaints
        // it exports with.
        var refusing = Checks.FirstRefusing(asked);
        log.Add(refusing is { } closed ? $"Export is blocked: {closed.Gate}." : "Export is open.");

        var trav = Traversability.Check(doc, walk.Ground, declared);
        var travDto = new TraversabilityDto(
            trav.Connected, trav.ComponentCount, [.. trav.Findings], trav.HaveLayers,
            trav.Points.Select(p => new NavPointDto(p.Point.Kind, p.Point.Name, p.Point.X, p.Point.Z, p.Component)).ToList(),
            trav.Isolated.Select(i => new IsolatedPointDto(i.Kind, i.Name, i.For)).ToList());

        return new PreflightDto(true, refusing is null, [.. found], log, travDto, buildZone is null ? null : Dto(buildZone));
    }

    // Each wool and each of its monuments stands on the island of its team (OB35), where the scan answers whose
    // island a column is. It does not gate the export: the map plays, just not as intended.
    private static IReadOnlyList<Finding> WoolIslandsOf(
        MapIntent intent, Func<double, double, string?>? islandTeamAt, List<string> log)
    {
        if (intent.Wools is not { Count: > 0 } || islandTeamAt is null) return [];
        var findings = WoolTeams.Islands(intent, islandTeamAt).ToList();
        if (findings.Count == 0) log.Add("Wool islands: every wool and monument stands on its own team's island.");
        return findings;
    }

    // Every authored placement (spawn / wool source / monument) must sit over solid ground, not open void.
    // Asks the Y=0 read directly — the same question PGM's own <void/> filter asks — rather than reading it
    // off an edit zone, which answers why a column is editable and not whether anything is under it. Skips
    // when there's no Y=0 layer: void can't be told from solid without it (xml-only / un-scanned map). Asked
    // only of a map built on over the void: on one where nobody builds, the void rule never fires, and a map
    // floating above y=0 stands every spawn "over the void" while every one of them is on solid floor.
    private static IReadOnlyList<Finding> OverTheVoid(Editability.Result res, MapIntent intent, List<string> log)
    {
        if ((intent.Build ?? new BuildIntent()).ModeFor(intent) != BuildModes.Void)
            return [];
        if (!res.HasY0)
        {
            log.Add("Solid ground: can't be checked, the world has no scan of its lowest layer.");
            return [];
        }

        var placements = new List<(string Label, double X, double Z)>();
        foreach (var s in intent.Spawns) placements.Add(($"{Team(s.Team)} spawn", s.Point.X, s.Point.Z));
        foreach (var w in intent.Wools ?? [])
        {
            placements.Add(($"{WoolName(w)} wool", w.Spawn.X, w.Spawn.Z));
            foreach (var m in w.Monuments) placements.Add(($"{WoolName(w)} monument", m.Location.X, m.Location.Z));
        }

        // Only an explicit void verdict fails (off-grid placements are outside the analysed box — left to
        // the connectivity check rather than flagged here, to avoid edge-rounding false positives).
        var overVoid = placements.Where(p => res.VoidAt(p.X, p.Z) == true).Select(p => p.Label).ToList();
        if (overVoid.Count == 0)
        {
            log.Add("Solid ground: every spawn, wool and monument stands over solid ground.");
            return [];
        }
        return [new Finding(EditZoneRules.OverTheVoid,
            $"over the void: {string.Join(", ", overVoid.Take(6))}", Severity.Complaint, Subjects: [.. overVoid])];

        static string Team(string id) => string.IsNullOrWhiteSpace(id) ? "team" : id;
        static string WoolName(WoolIntent w) => string.IsNullOrWhiteSpace(w.Color) ? w.Owner : w.Color;
    }

    // Every coast must reach the build zone beside it: void between the two that nobody may build across is a
    // crossing in sight and out of reach (EZ2). The ground is the scan the zones were read from, which on a drawn
    // map is its layout rasterized. A complaint, so the check fails without closing the export gate.
    private static (IReadOnlyList<Finding> Findings, BuildZoneFit.Reading? Reading) BuildZoneReach(
        Editability.Result zones, IReadOnlySet<(int X, int Z)> occupied, MapIntent intent, List<string> log)
    {
        if ((intent.Build ?? new BuildIntent()).ModeFor(intent) != BuildModes.Void) return ([], null);
        if (!zones.HasY0)
        {
            log.Add("Build areas: can't be checked, the world has no scan of its lowest layer.");
            return ([], null);
        }
        var gaps = BuildZoneGap.Check(zones, occupied);
        if (gaps.Count == 0) log.Add("Build areas: every build area reaches the coast beside it.");
        var (fit, reading) = BuildZoneFitOf(zones, intent);
        if (fit.Count == 0) log.Add("Build areas: the middle build area closes the front between the teams.");
        if (reading is not null) log.Add(Line(reading));
        return ([.. gaps, .. fit], reading);
    }

    // The middle zone's measures in one line, every span as its first and last block.
    private static string Line(BuildZoneFit.Reading reading)
    {
        static string Blocks((int Min, int Max) span) => $"{span.Min} to {span.Max - 1}";
        static string Ends(EdgeAlignment ends) => $"{ends.Low} and {ends.High}";
        var parts = new List<string>
        {
            $"front at {reading.Axis} {Blocks(reading.Front)}", $"zone {Blocks(reading.Zone)}",
            $"covering {reading.Share:P0} of the front", $"ends inset {Ends(reading.Ends)}",
        };
        if (reading.Island is { } island && reading.IslandEnds is { } islandEnds)
            parts.Add($"mid island {Blocks(island)}, ends inset {Ends(islandEnds)} from its edges");
        if (reading.Halves is { } halves) parts.Add($"halves shifted {Ends(halves)}");
        if (reading.Diagonal) parts.Add("teams diagonally apart");
        if (reading.Joined) parts.Add("halves joined by ground");
        return $"Middle build area: {string.Join(", ", parts)}.";
    }

    private static BuildZoneReadDto Dto(BuildZoneFit.Reading reading)
    {
        static BlockSpanDto Span((int Min, int Max) span) => new(span.Min, span.Max);
        static AlignmentDto Ends(EdgeAlignment ends) => new(ends.Low, ends.High);
        return new BuildZoneReadDto(reading.Axis, Span(reading.Front), Span(reading.Zone), reading.Share,
            Ends(reading.Ends), reading.Island is { } island ? Span(island) : null,
            reading.IslandEnds is { } islandEnds ? Ends(islandEnds) : null,
            reading.LowHalf is { } low ? Span(low) : null, reading.HighHalf is { } high ? Span(high) : null,
            reading.Halves is { } halves ? Ends(halves) : null, reading.Diagonal, reading.Joined);
    }

    // The middle build zone against the front the two teams' coasts offer (EZ8, EZ9). Each team stands where its
    // own things stand: its spawns, the wools it defends and the destroyables and cores it owns, read over the
    // expanded intent so a symmetric map's copies count on the side they land.
    private static (Findings Findings, BuildZoneFit.Reading? Reading) BuildZoneFitOf(Editability.Result zones, MapIntent intent)
    {
        var expanded = SymmetryExpander.Expand(intent);
        var teams = (expanded.Teams ?? []).Select(team => team.Id).ToList();
        if (teams.Count != 2) return (Findings.None, null);
        List<(double X, double Z)> Things(string team) =>
        [
            .. expanded.Spawns.Where(spawn => Same(spawn.Team, team)).Select(spawn => (spawn.Point.X, spawn.Point.Z)),
            .. (expanded.Wools ?? []).Where(wool => Same(wool.Owner, team)).Select(wool => (wool.Spawn.X, wool.Spawn.Z)),
            .. (expanded.Destroyables ?? []).Where(goal => Same(goal.Owner, team)).Select(goal => (goal.Anchor.X, goal.Anchor.Z)),
            .. (expanded.Cores ?? []).Where(goal => Same(goal.Owner, team)).Select(goal => (goal.Anchor.X, goal.Anchor.Z)),
        ];
        var (first, second) = (Things(teams[0]), Things(teams[1]));
        return (BuildZoneFit.Check(zones, first, second), BuildZoneFit.Read(zones, first, second));

        static bool Same(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static int ListCount(Dict doc, string key) => (doc.GetValueOrDefault(key) as List<object?>)?.Count ?? 0;
    private static int DictCount(Dict doc, string key) => (doc.GetValueOrDefault(key) as Dict)?.Count ?? 0;
}
