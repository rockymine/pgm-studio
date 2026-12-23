using System.Text;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm;
using PgmStudio.Import;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;
using PgmStudio.Analysis.Playability;
using PgmStudio.Analysis.Scan;
using PgmStudio.Geom;
using PgmStudio.Contracts;
using PgmStudio.Measures;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Export;

namespace PgmStudio.Api.Services;

using Dict = Dictionary<string, object?>;

/// <summary>The Configure Export phase's checks over a stored map — the checks <c>GET /map/{slug}/preflight</c>
/// answers and the report reads, and the export verdict they come to.</summary>
public static class Preflights
{
    /// <summary>The pre-flight of <paramref name="map"/>: what every gate of its export found, which checks did not
    /// answer, and what the passing ones say. A map with no intent has nothing to pre-flight.</summary>
    public static async Task<PreflightDto> OfAsync(
        MapRow map, MapReader reader, FeatureData feature, MapArtifactStore artifacts, CancellationToken ct)
    {
        var doc = await reader.ReadDocAsync(map, ct);

        if (!await artifacts.HasAsync(map.Id, ArtifactKind.MapIntentJson, ct))
            return new PreflightDto(false, false, [], [], ["this map was not authored from intent, so nothing is checked"], null);
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);

        ExportGates gates;
        WalkGround? ground;
        if (await artifacts.LoadLayoutAsync(map.Id, ct) is { } layout)
        {
            var layoutJson = Encoding.UTF8.GetString(layout);
            if (MapExportComposer.TooLarge(layoutJson) is { } oversized) return Unbuilt(oversized);
            BuiltWorld built;
            try { built = (await feature.BuiltAsync(map.Id, ct))!.Value.World; }
            catch (DressingParseException fault) { return Unbuilt(new Refusal(422, "dressing document invalid", [fault.Finding])); }

            gates = MapExportComposer.Ask(doc, built, intent, layoutJson, placesJson: await artifacts.LoadPlacesAsync(map.Id, ct));
            if (built.Ended is not null) IntentGenerator.Apply(doc, built.Intent, built.Standing);
            ground = (gates.Walk ?? (built.Ended is null ? null : MapWalk.Built(built, doc)))?.Ground;
        }
        else
        {
            gates = new ExportGates(CheckStation.Xml, CheckStation.Walk);
            ground = (await feature.WalkAsync(map.Id, doc, ct: ct)).Ground;
            var (sealing, scanned) = await feature.ZonesAsync(map.Id, doc, ct);
            gates.Asked(CheckStation.Xml, Checks.Each(CheckStation.Xml, new ComposedMap(doc, Standing.Stated(intent), Authored: true,
                await feature.BannersAsync(map.Id, ct), MapXmlComposer.Includes(doc, isIntent: true, intent))));
            gates.Asked(CheckStation.Walk, ImportedWalk.Checks(doc, ground, scanned is null ? null : sealing.SealedCells(),
                scanned is null ? Findings.None : GoalEdits.Check(doc, sealing), DeclaredGoals.Of(doc, intent)));
        }

        var log = new List<string> { Written(doc, intent) };
        if (gates.Each.Where(entry => entry.Findings.Count == 0).Select(entry => entry.Gate).ToList() is { Count: > 0 } passed)
            log.Add($"Nothing found by: {string.Join(", ", passed)}.");

        var (zones, segments) = await feature.ZonesAsync(map.Id, doc, ct);
        var unasked = gates.NotAsked is { } stations ? new List<Finding> { stations } : [];
        var overVoid = OverTheVoid(zones, intent, log, unasked);
        var (reach, buildZone) = BuildZoneReach(zones, segments?.OccupiedColumns() ?? [], intent, log, unasked);
        IReadOnlyList<Finding> found = [.. gates.Each.SelectMany(entry => entry.Findings.Select(finding =>
            finding.Refuses ? finding with { Gate = entry.Gate } : finding)), .. overVoid, .. reach];

        return new PreflightDto(true, gates.Refusal is null, found, unasked, log,
            ground is null ? null : Connected(doc, ground, DeclaredGoals.Of(doc, intent)), buildZone is null ? null : Dto(buildZone));
    }

    /// <summary>The pre-flight as text: the log, the checks not asked, the findings, and whether the export is open.</summary>
    public static string Text(PreflightDto preflight)
    {
        List<string> lines = [.. preflight.Log, .. preflight.Unasked.Concat(preflight.Findings).Select(finding => finding.Line)];
        if (preflight.IntentMap)
            lines.Add(preflight.ExportReady ? "Export is open."
                : $"Export is blocked: {string.Join("; ", preflight.Findings.Where(finding => finding.Refuses).Select(finding => finding.Gate).Distinct())}.");
        return string.Join('\n', lines) + "\n";
    }

    // The pre-flight of a layout no world is built from.
    private static PreflightDto Unbuilt(Refusal refusal) =>
        new(true, false, [.. refusal.Findings.Select(finding => finding with { Gate = refusal.Error })],
            [new ExportGates(CheckStation.World, CheckStation.Document, CheckStation.Xml, CheckStation.Walk).NotAsked!], [], null);

    // What the map writes: its teams, its objectives and the counts of its document.
    private static string Written(Dict doc, MapIntent intent)
    {
        var objectives = new (int Count, string Noun)[]
        {
            (intent.Wools?.Count ?? 0, "wool"), (intent.Destroyables?.Count ?? 0, "monument"), (intent.Cores?.Count ?? 0, "core"),
            (intent.ControlPoints?.Count ?? 0, "capture point"), (intent.Flags?.Count ?? 0, "flag"),
            (intent.ScoreBoxes?.Count ?? 0, "score box"),
        }.Where(entry => entry.Count > 0).Select(entry => Wording.Count(entry.Count, entry.Noun, entry.Noun == "score box" ? "score boxes" : null));
        return $"Written: {string.Join(" · ", [Wording.Count(ListCount(doc, "teams"), "team"), .. objectives])}"
            + (intent.KillPoints > 0 ? " · kills score" : "")
            + $" · {DictCount(doc, "regions")} regions · {DictCount(doc, "filters")} filters · {ListCount(doc, "apply_rules")} apply-rules";
    }

    private static TraversabilityDto Connected(Dict doc, WalkGround ground, IReadOnlyList<NavPoint> declared)
    {
        var walked = Traversability.Check(doc, ground, declared);
        return new TraversabilityDto(
            walked.Connected, walked.ComponentCount, [.. walked.Findings], walked.HaveLayers,
            walked.Points.Select(p => new NavPointDto(p.Point.Kind, p.Point.Name, p.Point.X, p.Point.Z, p.Component)).ToList(),
            walked.Isolated.Select(i => new IsolatedPointDto(i.Kind, i.Name, i.For)).ToList());
    }

    // Every authored placement (spawn / wool source / monument) must sit over solid ground, not open void.
    // Asks the Y=0 read directly — the same question PGM's own <void/> filter asks — rather than reading it
    // off an edit zone, which answers why a column is editable and not whether anything is under it. Skips
    // when there's no Y=0 layer: void can't be told from solid without it (xml-only / un-scanned map). Asked
    // only of a map built on over the void: on one where nobody builds, the void rule never fires, and a map
    // floating above y=0 stands every spawn "over the void" while every one of them is on solid floor.
    private static IReadOnlyList<Finding> OverTheVoid(Editability.Result res, MapIntent intent, List<string> log, List<Finding> unasked)
    {
        if ((intent.Build ?? new BuildIntent()).ModeFor(intent) != BuildModes.Void)
            return [];
        if (!res.HasY0)
        {
            unasked.Add(Finding.NotAsked("whether every spawn, wool and monument stands over solid ground is not asked, because the world has no scan of its lowest layer", "solid ground"));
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
    private static (IReadOnlyList<Finding> Findings, ZoneFront.Reading? Reading) BuildZoneReach(
        Editability.Result zones, IReadOnlySet<Column> occupied, MapIntent intent, List<string> log, List<Finding> unasked)
    {
        if ((intent.Build ?? new BuildIntent()).ModeFor(intent) != BuildModes.Void) return ([], null);
        if (!zones.HasY0)
        {
            unasked.Add(Finding.NotAsked("whether the build areas reach their coasts is not asked, because the world has no scan of its lowest layer", "build areas"));
            return ([], null);
        }
        var gaps = BuildZoneGap.Check(zones.Front, occupied);
        if (gaps.Count == 0) log.Add("Build areas: every build area reaches the coast beside it.");
        var (fit, reading) = BuildZoneFitOf(zones, intent);
        if (fit.Count == 0) log.Add("Build areas: the middle build area closes the front between the teams.");
        if (reading is not null) log.Add(Line(reading));
        return ([.. gaps, .. fit], reading);
    }

    // The middle zone's measures in one line, every span as its first and last block.
    private static string Line(ZoneFront.Reading reading)
    {
        static string Blocks(Span span) => $"{span.Min} to {span.Max - 1}";
        static string Ends(Alignment ends) => $"{ends.Low} and {ends.High}";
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

    private static BuildZoneReadDto Dto(ZoneFront.Reading reading)
    {
        static BlockSpanDto SpanOf(Span span) => new(span.Min, span.Max);
        static AlignmentDto Ends(Alignment ends) => new(ends.Low, ends.High);
        return new BuildZoneReadDto(reading.Axis, SpanOf(reading.Front), SpanOf(reading.Zone), reading.Share,
            Ends(reading.Ends), reading.Island is { } island ? SpanOf(island) : null,
            reading.IslandEnds is { } islandEnds ? Ends(islandEnds) : null,
            reading.LowHalf is { } low ? SpanOf(low) : null, reading.HighHalf is { } high ? SpanOf(high) : null,
            reading.Halves is { } halves ? Ends(halves) : null, reading.Diagonal, reading.Joined);
    }

    // The middle build zone against the front the two teams' coasts offer (EZ8, EZ9). Each team stands where its
    // own things stand: its spawns, the wools it defends and the destroyables and cores it owns, read over the
    // expanded intent so a symmetric map's copies count on the side they land.
    private static (Findings Findings, ZoneFront.Reading? Reading) BuildZoneFitOf(Editability.Result zones, MapIntent intent)
    {
        var (first, second) = ZoneStatements.Teams(Standing.Stated(intent));
        return (BuildZoneFit.Check(zones.Front, first, second), BuildZoneFit.Read(zones.Front, first, second));
    }

    private static int ListCount(Dict doc, string key) => (doc.GetValueOrDefault(key) as List<object?>)?.Count ?? 0;
    private static int DictCount(Dict doc, string key) => (doc.GetValueOrDefault(key) as Dict)?.Count ?? 0;
}
