using PgmStudio.Measures;
using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Minecraft.Movement;
using System.Text;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;
using PgmStudio.World;

/// <summary>The outcome of composing a map for export: either a refusal — the status it is answered under, the
/// gate's short label and the findings themselves — or the composed <c>map.xml</c>. For a sketch-originated map
/// <see cref="World"/> also carries the synthesised voxel world so the caller can bundle its region files.
/// <para>A refusal is handed over as findings rather than as a rendered body: this composer sits below
/// <c>Api</c>, and the layer that answers HTTP is the one that renders the envelope, so a caller cannot tell how
/// deep the refusal was raised.</para>
/// <para><b>Doc</b> — The composed map document, on success — what the XML was written from, and what a
/// post-export read (the coverage measure, a headless driver's own analysis) consumes without re-parsing the XML
/// it just wrote.</para>
/// <para><b>Remarks</b> — What the stations asked said that stops nothing, on success, for the route to carry on
/// the response beside the build's own declines.</para></summary>
public sealed record ExportComposition(
    Refusal? Refusal, string? Xml, BuiltWorld? World, Dict? Doc = null, IReadOnlyList<Finding>? Remarks = null);

/// <summary>Checks a map and writes its <c>map.xml</c>, with the world of a sketch map built and the intent resolved against it.</summary>
public static class MapExportComposer
{
    /// <summary>The composed map, or what a check station refuses.</summary>
    /// <param name="doc">The map document.</param>
    /// <param name="layoutBytes">The sketch layout, or null for a map with its own world.</param>
    /// <param name="isIntent">Whether the map was authored in the studio.</param>
    /// <param name="walkChecks">What the walk checks of the scanned world raised, or null.</param>
    /// <param name="intent">The stored intent, required with a layout.</param>
    /// <param name="worldBlocks">Every block id the scanned world holds.</param>
    /// <param name="resources">The scanned resource blocks the renewables are read from.</param>
    /// <param name="accounts">The layout's builders resolved to accounts.</param>
    /// <param name="banners">The block each scanned banner stands in.</param>
    /// <param name="placesJson">The map's places document.</param>
    /// <param name="overrideRefusals">Exports despite what the stations refuse.</param>
    public static ExportComposition Compose(
        Dict doc, byte[]? layoutBytes, bool isIntent, IReadOnlyList<(string Gate, Findings Findings)>? walkChecks, MapIntent? intent,
        IReadOnlyCollection<int>? worldBlocks, IReadOnlyList<(string Type, int X, int Y, int Z)> resources,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null,
        IReadOnlyCollection<(int X, int Y, int Z)>? banners = null,
        string? placesJson = null, bool overrideRefusals = false)
    {
        try
        {
            if (layoutBytes is not null)
                return BuildAndCompose(doc, Encoding.UTF8.GetString(layoutBytes), intent!, accounts: accounts,
                                       placesJson: placesJson, overrideRefusals: overrideRefusals);

            // An authored map is also walked; one that ships its own world answers only what PGM refuses at load.
            var stops = new Stops(overrideRefusals);
            var xmlChecks = Checks.Each(CheckStation.Xml,
                new ComposedMap(doc, isIntent && intent is not null ? Standing.Stated(intent) : null, isIntent, isIntent ? banners ?? [] : null,
                    MapXmlComposer.Includes(doc, isIntent, intent)));
            if (stops.At(Refused(xmlChecks)) is { } unloadable) return unloadable;

            try
            {
                if (stops.At(Refused(walkChecks ?? [])) is { } cutOff) return cutOff;

                // Other maps get plain XML (they already ship a world). Intent maps additionally get the world's
                // clutter + spawn-ore renewables, both read at scan — never triggering a world scan on export.
                var xml = MapXmlComposer.Compose(doc, isIntent, intent, worldBlocks, resources);
                IReadOnlyList<Finding> asked = [.. xmlChecks.SelectMany(asked => asked.Findings), .. (walkChecks ?? []).SelectMany(asked => asked.Findings)];
                return new(null, xml, null, Remarks: isIntent || overrideRefusals ? Carried(asked) : null);
            }
            catch (Exception ex) when (stops.Overridden is { } overridden && ex is not DressingParseException)
            {
                return overridden;
            }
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
    /// another's gates: refuse a board too large to build, build the world, then <see cref="ComposeBuilt"/>.
    /// <paramref name="decorate"/> runs after the intent is projected and before the document is judged —
    /// where a driver states identity the intent does not carry (name, version, objective, authors).
    /// Exceptions propagate; <see cref="Compose"/> is the caller that turns them into structured errors, and
    /// a headless driver keeps its own crash semantics.
    /// <para><b>Every gate a sketch map is held to is in this chain</b>, so which door a caller came through
    /// cannot change what it is judged by.</para>
    /// <para>The builders' credits (<see cref="BuilderCredits"/>) are added after
    /// <paramref name="decorate"/>, so a person the driver credits is not credited twice;
    /// <paramref name="accounts"/> is <see cref="Compose"/>'s.</para></summary>
    public static ExportComposition BuildAndCompose(
        Dict doc, string layoutJson, MapIntent intent, Action<Dict>? decorate = null,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null, string? placesJson = null,
        bool overrideRefusals = false)
    {
        // SK2 — a board whose extent is past what the studio will realize is refused before the build, not
        // during it: the cost is paid per column of the extent whether or not ground is drawn there. Asked in
        // the shared leg, so a headless driver is refused by the same measure the HTTP export is, and asked even
        // of an export that overrides refusals, because it guards the machine rather than the map.
        if (SketchLayoutCheck.Check(layoutJson) is { Refuses: true } oversized)
            return Refuse("the board cannot be built as drawn", [.. oversized.Refusals], 422);

        var built = BuiltWorlds.Of(layoutJson, intent, placesJson: placesJson);
        if (overrideRefusals && built.Ended is not null)
            built = BuiltWorlds.Of(layoutJson, intent, placesJson: placesJson, pastRefusals: true);
        return ComposeBuilt(doc, built, intent, layoutJson, decorate, accounts,
                            placesJson, overrideRefusals);
    }

    /// <summary>The export after the build: checks the world, writes the document, checks it and composes the XML.</summary>
    /// <param name="doc">The map document written into.</param>
    /// <param name="built">The world, built from any ground.</param>
    /// <param name="intent">The intent as authored, which the document checks read.</param>
    /// <param name="layoutJson">The sketch layout the world was built from, or null.</param>
    /// <param name="decorate">What a caller adds to the document before it is composed.</param>
    /// <param name="accounts">The accounts of the authors named, by name.</param>
    /// <param name="placesJson">The map's places document, or null.</param>
    /// <param name="overrideRefusals">Whether a refusal rides along as a complaint and stops nothing.</param>
    public static ExportComposition ComposeBuilt(
        Dict doc, BuiltWorld built, MapIntent intent, string? layoutJson = null, Action<Dict>? decorate = null,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null, string? placesJson = null,
        bool overrideRefusals = false)
    {
        if (built.Ended is { } ended) return Refuse(MapCriteria.CannotBePlayed, ended.Findings);

        var stops = new Stops(overrideRefusals);
        var worldChecks = Checks.Each(CheckStation.World, built);
        if (stops.At(Refused(worldChecks)) is { } unbuildable) return unbuildable;

        try
        {
            return ComposeChecked(doc, built, intent, layoutJson, decorate, accounts, placesJson, worldChecks, stops);
        }
        catch (Exception ex) when (stops.Overridden is { } overridden && ex is not DressingParseException)
        {
            return overridden;
        }
    }

    // ComposeBuilt past its world checks: write the document, ask the rest of the stations, compose the XML.
    private static ExportComposition ComposeChecked(
        Dict doc, BuiltWorld built, MapIntent intent, string? layoutJson, Action<Dict>? decorate,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts, string? placesJson,
        IReadOnlyList<(string Gate, Findings Findings)> worldChecks, Stops stops)
    {
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        decorate?.Invoke(doc);
        BuilderCredits.Apply(doc, built.Dressing.TreeBuilders, built.Dressing.SchematicBuilders, accounts);

        // Every check of the document the slices have just written (CheckStation.Xml), then every check of the walk
        // over the world this export writes, bridged where that document grants building (CheckStation.Walk). Both
        // read the spawns, wools and goals the slices emit, so neither can be asked before them.
        var xmlChecks = Checks.Each(CheckStation.Xml, new ComposedMap(doc, built.Standing, Authored: true,
            Includes: MapXmlComposer.Includes(doc, isIntent: true, built.Intent)));
        if (stops.At(Refused(xmlChecks)) is { } unloadable) return unloadable;
        var walkChecks = Checks.Each(CheckStation.Walk, MapWalk.Built(built, doc));
        if (stops.At(Refused(walkChecks)) is { } cutOff) return cutOff;

        // Every check of the stored documents (Checks, CheckStation.Document), the ones GET /findings answers, so a
        // refusal the sketch shows is the refusal that stops its export. The board's play rules refuse here as they
        // always have; every other document check rides on the export as a complaint, the way a rule is raised first.
        var documentChecks = Checks.Each(CheckStation.Document, new MapDocuments(intent, layoutJson, placesJson));
        var play = documentChecks.FirstOrDefault(asked => asked.Gate == DocumentChecks.PlayGate);
        if (stops.At(play.Findings is { Refuses: true } ? Refuse(play.Gate, [.. play.Findings.Refusals]) : null) is { } unplayable)
            return unplayable;

        var renewCubes = RoomFraming.RenewableCubeFootprints(built.Intent, built.Shells);
        var sketchXml = MapXmlComposer.Compose(doc, isIntent: true, built.Intent, worldBlocks: null, resources: [], renewCubes);
        return new(null, sketchXml, built, doc, Carried([
            .. xmlChecks.SelectMany(asked => asked.Findings),
            .. walkChecks.SelectMany(asked => asked.Findings),
            .. documentChecks.SelectMany(asked => asked.Gate == DocumentChecks.PlayGate
                ? (IEnumerable<Finding>)asked.Findings : asked.Findings.Select(finding => finding.AsComplaint())),
            .. worldChecks.SelectMany(asked => asked.Findings)]));
    }

    /// <summary>What an export that went ahead carries: every finding the stations raised, each refusal among
    /// them as a complaint, and ahead of them one <see cref="ExportRules.RefusalsOverridden"/> naming the rules that
    /// refused, where any did. A refusal reaches here only from an export asked to override them.</summary>
    private static IReadOnlyList<Finding> Carried(IReadOnlyList<Finding> raised)
    {
        var refused = raised.Where(finding => finding.Refuses).Select(finding => finding.Rule).Distinct().ToList();
        if (refused.Count == 0) return raised;
        var overridden = new Finding(ExportRules.RefusalsOverridden,
            $"exported though {string.Join(", ", refused)} refuse{(refused.Count == 1 ? "s" : "")} the map", Severity.Complaint);
        return [overridden, .. raised.Select(finding => finding.AsComplaint())];
    }

    /// <summary>Which refusal stops an export. Without an override the first one does; with one none does, and the
    /// first is kept as <see cref="Overridden"/>, which answers in place of an export that cannot be written past
    /// what that refusal found.</summary>
    private sealed class Stops(bool overrideRefusals)
    {
        public ExportComposition? Overridden { get; private set; }

        public ExportComposition? At(ExportComposition? refusal)
        {
            if (refusal is null || !overrideRefusals) return refusal;
            Overridden ??= refusal;
            return null;
        }
    }

    private static ExportComposition Refuse(string error, IReadOnlyList<Finding> findings, int status = 409) =>
        new(new Refusal(status, error, findings), null, null);

    /// <summary>The refusal the first refusing gate of <paramref name="asked"/> names, or null where none
    /// refuses.</summary>
    private static ExportComposition? Refused(IReadOnlyList<(string Gate, Findings Findings)> asked) =>
        Checks.FirstRefusing(asked) is { } refusing ? Refuse(refusing.Gate, refusing.Refusals) : null;

    /// <summary>Each wool monument with void under it.</summary>
    public static Findings CheckWoolMonuments(IReadOnlyList<ColumnSegment> columns, Standing standing)
    {
        var land = Columns.Of(columns.Select(column => (column.X, column.Z)).Select(column => (Geom.Column)column));
        var findings = new List<Finding>();
        foreach (var wool in standing.Intent.Wools ?? [])
            foreach (var monument in standing.MonumentsOf(wool))
                if (Column.Holding(monument.Location.X, monument.Location.Z) is var under && !land.Contains(under))
                    findings.Add(new Finding(ObjectiveRules.WoolMonumentOverVoid,
                        $"wool monument of '{monument.Team}' on the wool of '{wool.Owner}' has void under it at "
                        + $"({under.X}, {under.Z})",
                        Subjects: [wool.Owner]));

        return findings;
    }
}
