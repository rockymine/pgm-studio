using PgmStudio.Domain;
using PgmStudio.Vocabulary;
using PgmStudio.Analysis.Playability;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Pgm.Authoring;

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

        // Each check answers what it found wrong, and a line for the log saying what it looked at; a check that
        // cannot run says why in the log, since missing data is not a fault of the map.
        var roundTrip = Preflight.RoundTrip(doc);
        log.Add(roundTrip.Count == 0 ? "Map file: written and read back unchanged." : "Map file: does not read back.");
        var mirror = Preflight.Mirror(doc, intent);
        log.Add(mirror.Count == 0 ? "Regions: written as the game settings set them." : "Regions: not written as set.");

        var (zones, _) = await feature.ZonesAsync(map.Id, doc, ct);
        var overVoid = OverTheVoid(zones, intent, log);
        // A map read from a world states its ground in the world itself, so all of it is ground a build zone was
        // meant to reach; a drawn map's build areas are held to the ground it draws by the sketch's own BZ9.
        var drawn = await artifacts.HasAsync(map.Id, ArtifactKind.SketchLayoutJson, ct);
        var reach = BuildZoneReach(zones, intent, drawn, log);

        var trav = Traversability.Check(doc, await feature.WalkGroundAsync(map.Id, doc, ct: ct), DeclaredGoals.Of(doc, intent));
        var unreached = Unreached(trav, intent, log);
        var woolTeams = WoolTeamsOf(intent, await IslandTeamLookup.OfAsync(feature, map.Id, intent, ct), log);

        Findings found = new([.. roundTrip, .. mirror, .. overVoid, .. reach, .. unreached, .. woolTeams]);
        foreach (var finding in found) log.Add($"{finding.Rule}: {finding.Message}");

        // The two refusals close the export, the map file not reading back and a place nobody reaches on foot;
        // the rest are complaints it exports with.
        var exportReady = !found.Refuses;
        log.Add(exportReady ? "Export is open."
            : roundTrip.Count > 0 ? "Export is blocked: the map file can't be written."
            : "Export is blocked: something can't be reached on foot.");

        var travDto = new TraversabilityDto(
            trav.Connected, trav.ComponentCount, trav.Severity, trav.Message, trav.HaveLayers,
            trav.Points.Select(p => new NavPointDto(p.Point.Kind, p.Point.Name, p.Point.X, p.Point.Z, p.Component)).ToList(),
            trav.Isolated.Select(i => new IsolatedPointDto(i.Kind, i.Name, i.For)).ToList());

        return new PreflightDto(true, exportReady, [.. found], log, travDto);
    }

    // Each wool is defended by its owner and captured by every other team at a monument of its own, on the
    // islands of those teams (OB34, OB35). It does not gate the export: the map plays, just not as intended.
    private static IReadOnlyList<Finding> WoolTeamsOf(
        MapIntent intent, Func<double, double, string?>? islandTeamAt, List<string> log)
    {
        if (intent.Wools is not { Count: > 0 }) return [];
        var findings = WoolTeams.Check(intent, islandTeamAt);
        if (findings.Count == 0)
            log.Add("Wool teams: every team but a wool's defender captures it"
                    + (islandTeamAt is null ? "." : ", at a monument on its own side."));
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

    // Every coast the plan put against a build zone must still reach it: void between the two that nobody may
    // build across is a crossing in sight and out of reach (EZ2). A complaint, so the check fails without
    // closing the export gate.
    private static HashSet<(int X, int Z)> EveryColumn(Editability.Result zones) =>
        [.. Enumerable.Range(0, zones.Height).SelectMany(iz => Enumerable.Range(0, zones.Width)
            .Select(ix => (zones.MinX + ix, zones.MinZ + iz)))];

    private static IReadOnlyList<Finding> BuildZoneReach(Editability.Result zones, MapIntent intent, bool drawn, List<string> log)
    {
        if ((intent.Build ?? new BuildIntent()).ModeFor(intent) != BuildModes.Void) return [];
        if (!zones.HasY0)
        {
            log.Add("Build areas: can't be checked, the world has no scan of its lowest layer.");
            return [];
        }
        if (drawn)
        {
            log.Add("Build areas: this map is drawn, so its build areas are checked against the sketch.");
            return [];
        }
        var gaps = BuildZoneGap.Check(zones, EveryColumn(zones));
        if (gaps.Count == 0) log.Add("Build areas: every build area reaches the ground it was drawn to.");
        return gaps;
    }

    // On a map built on over the void a cut-off place is reached by bridging to it; on one where nobody builds,
    // the place itself has to move, or the world has to join it.
    private static IReadOnlyList<Finding> Unreached(Traversability.Result trav, MapIntent intent, List<string> log)
    {
        if (trav.Connected)
        {
            log.Add(trav.HaveLayers ? "Reachability: every spawn and objective can be reached on foot."
                                    : "Reachability: every spawn and objective is connected (region centres).");
            return [];
        }
        var isolated = string.Join(", ", trav.Isolated.Select(i => i.For is { } team ? $"{Named(i)} (for {team})" : Named(i)).Take(6));
        var builds = (intent.Build ?? new BuildIntent()).ModeFor(intent) == BuildModes.Void;
        return [new Finding(ExportRules.NotTraversable,
            isolated.Length == 0 ? trav.Message
            : $"can't be reached on foot: {isolated}; " + (builds ? "add a bridge in Build" : "move it, or join it in the world and scan again"))];

        static string Named(Traversability.IsolatedPoint point) => point.Kind switch
        {
            "spawn" => $"{point.Name} spawn",
            "wool" => $"{point.Name} wool",
            "flag" => $"{point.Name} post",
            _ => point.Name,
        };
    }

    private static int ListCount(Dict doc, string key) => (doc.GetValueOrDefault(key) as List<object?>)?.Count ?? 0;
    private static int DictCount(Dict doc, string key) => (doc.GetValueOrDefault(key) as Dict)?.Count ?? 0;
}
