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

            // An authored map is also walked; one that ships its own world is asked only the checks of its document.
            var gates = new Gates(overrideRefusals);
            gates.Asked(Checks.Each(CheckStation.Xml,
                new ComposedMap(doc, isIntent && intent is not null ? Standing.Stated(intent) : null, isIntent, isIntent ? banners ?? [] : null,
                    MapXmlComposer.Includes(doc, isIntent, intent))));
            gates.Asked(walkChecks ?? []);
            if (gates.Stopped is { } stopped) return stopped;

            // Other maps get plain XML (they already ship a world). Intent maps additionally get the world's
            // clutter + spawn-ore renewables, both read at scan — never triggering a world scan on export.
            return gates.Past(() => new(null, MapXmlComposer.Compose(doc, isIntent, intent, worldBlocks, resources), null,
                Remarks: Carried(gates.Raised)));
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
        var gates = new Gates(overrideRefusals);
        // A build that ended early has no finished world to ask, so only the stored documents are asked beside it.
        if (built.Ended is { } ended)
            return Refuse([(MapCriteria.CannotBePlayed, new Findings(ended.Findings)),
                           .. Drawn(intent, layoutJson, placesJson).Where(asked => asked.Gate == DocumentChecks.PlayGate)]);

        gates.Asked(Checks.Each(CheckStation.World, built));
        return gates.Past(() => ComposeChecked(doc, built, intent, layoutJson, decorate, accounts, placesJson, gates));
    }

    // ComposeBuilt past its world checks: write the document, ask the rest of the stations, compose the XML.
    private static ExportComposition ComposeChecked(
        Dict doc, BuiltWorld built, MapIntent intent, string? layoutJson, Action<Dict>? decorate,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts, string? placesJson, Gates gates)
    {
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        decorate?.Invoke(doc);
        BuilderCredits.Apply(doc, built.Dressing.TreeBuilders, built.Dressing.SchematicBuilders, accounts);

        // The board's play rules refuse here; every other document check rides on the export as a complaint, the way a
        // rule is raised first. They read the stored documents, so they are asked before a check that may not get
        // through a map an earlier gate refused.
        gates.Asked([.. Drawn(intent, layoutJson, placesJson)
            .Select(asked => asked.Gate == DocumentChecks.PlayGate ? asked : (asked.Gate, asked.Findings.AsComplaints()))]);

        // Every check of the document the slices have just written (CheckStation.Xml), then every check of the walk
        // over the world this export writes, bridged where that document grants building (CheckStation.Walk). Both
        // read the spawns, wools and goals the slices emit, so neither can be asked before them.
        gates.Asked(Checks.Each(CheckStation.Xml, new ComposedMap(doc, built.Standing, Authored: true,
            Includes: MapXmlComposer.Includes(doc, isIntent: true, built.Intent))));
        gates.Asked(Checks.Each(CheckStation.Walk, MapWalk.Built(built, doc)));
        if (gates.Stopped is { } stopped) return stopped;

        var renewCubes = RoomFraming.RenewableCubeFootprints(built.Intent, built.Shells);
        var sketchXml = MapXmlComposer.Compose(doc, isIntent: true, built.Intent, worldBlocks: null, resources: [], renewCubes);
        return new(null, sketchXml, built, doc, Carried(gates.Raised));
    }

    /// <summary>Every check of the stored documents, the ones <c>GET /findings</c> answers, so a refusal the sketch
    /// shows is the refusal that stops its export.</summary>
    private static IReadOnlyList<(string Gate, Findings Findings)> Drawn(MapIntent intent, string? layoutJson, string? placesJson) =>
        Checks.Each(CheckStation.Document, new MapDocuments(intent, layoutJson, placesJson));

    /// <summary>What an export that went ahead carries: every finding the stations raised, each refusal among
    /// them as a complaint, and ahead of them one <see cref="ExportRules.RefusalsOverridden"/> naming the rules that
    /// refused, where any did. A refusal reaches here only from an export asked to override them.</summary>
    private static IReadOnlyList<Finding> Carried(IReadOnlyList<Finding> raised)
    {
        var refused = raised.Where(finding => finding.Refuses).Select(finding => finding.Key).Distinct().ToList();
        if (refused.Count == 0) return raised;
        var overridden = new Finding(ExportRules.RefusalsOverridden,
            $"exported though {string.Join(", ", refused)} refuse{(refused.Count == 1 ? "s" : "")} the map", Severity.Complaint);
        return [overridden, .. raised.Select(finding => finding.AsComplaint())];
    }

    /// <summary>What the gates of one export answered. All of them are asked before one stops it, so a refusal names
    /// every gate that refuses.</summary>
    private sealed class Gates(bool overrideRefusals)
    {
        private readonly List<(string Gate, Findings Findings)> asked = [];

        /// <summary>Every finding the gates raised, in the order they were asked.</summary>
        public IReadOnlyList<Finding> Raised => [.. asked.SelectMany(entry => entry.Findings)];

        /// <summary>The refusal of the gates asked so far, or null where none refuses or the export overrides them.</summary>
        public ExportComposition? Stopped => overrideRefusals ? null : Refused;

        private ExportComposition? Refused => Checks.Refused(asked) is { } refusal ? new(refusal, null, null) : null;

        public void Asked(IReadOnlyList<(string Gate, Findings Findings)> answered) => asked.AddRange(answered);

        /// <summary>What <paramref name="rest"/> composes, or the refusal so far where it breaks on what a gate
        /// refused.</summary>
        public ExportComposition Past(Func<ExportComposition> rest)
        {
            try { return rest(); }
            catch (Exception fault) when (Refused is not null && fault is not DressingParseException) { return Refused!; }
        }
    }

    private static ExportComposition Refuse(string error, IReadOnlyList<Finding> findings, int status) =>
        new(new Refusal(status, error, findings), null, null);

    private static ExportComposition Refuse(IReadOnlyList<(string Gate, Findings Findings)> refusing) =>
        new(Checks.Refused(refusing), null, null);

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
