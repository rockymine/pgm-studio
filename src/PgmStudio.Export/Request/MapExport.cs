using PgmStudio.Measures;
using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Minecraft.Movement;
using System.Text;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;
using PgmStudio.World;

/// <summary>What exporting a map answers: the refusal, or the <c>map.xml</c> with its world, its document and its remarks.</summary>
public sealed record MapExportResult(
    Refusal? Refusal, string? Xml, BuiltWorld? World, Dict? Doc = null, IReadOnlyList<Finding>? Remarks = null);

/// <summary>Checks a map and writes its <c>map.xml</c>, with the world of a sketch map built and the intent resolved against it.</summary>
public static class MapExport
{
    /// <summary>The written map, or what a check station refuses.</summary>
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
    public static MapExportResult Write(
        Dict doc, byte[]? layoutBytes, bool isIntent, Findings? walkChecks, MapIntent? intent,
        IReadOnlyCollection<int>? worldBlocks, IReadOnlyList<(string Type, int X, int Y, int Z)> resources,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null,
        IReadOnlyCollection<BlockPlace>? banners = null,
        string? placesJson = null, bool overrideRefusals = false)
    {
        try
        {
            if (layoutBytes is not null)
                return BuildAndWrite(doc, Encoding.UTF8.GetString(layoutBytes), intent!, accounts: accounts,
                                       placesJson: placesJson, overrideRefusals: overrideRefusals);

            var gates = new ExportGates(CheckStation.Xml, CheckStation.Walk);
            gates.Asked(CheckStation.Xml, MapFileCheck.Of(
                new ComposedMap(doc, isIntent && intent is not null ? Standing.Stated(intent) : null, isIntent, isIntent ? banners ?? [] : null,
                    MapXmlFile.Includes(doc, isIntent, intent))));
            gates.Asked(CheckStation.Walk, walkChecks ?? Findings.None);
            return Past(gates, overrideRefusals, () =>
            {
                var xml = MapXmlFile.Write(doc, isIntent, intent, worldBlocks, resources);
                return isIntent && MapFileReadBack.Fault(xml, intent is null ? null : Standing.Stated(intent)) is { } fault ? new(fault, null, null)
                    : new(null, xml, null, Remarks: Carried(gates.Raised));
            });
        }
        catch (DressingParseException ex)
        {
            // A malformed dressing document is an authoring error, not a reason to export the map bare —
            // refused by name rather than silently read as though nothing had been placed.
            return Refuse("dressing document invalid", [ex.Finding], 422);
        }
    }

    /// <summary>Builds the world of a sketch map and writes its <c>map.xml</c>, with <paramref name="decorate"/> run before the document is judged.</summary>
    public static MapExportResult BuildAndWrite(
        Dict doc, string layoutJson, MapIntent intent, Action<Dict>? decorate = null,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null, string? placesJson = null,
        bool overrideRefusals = false)
    {
        if (TooLarge(layoutJson) is { } oversized) return new(oversized, null, null);

        var built = BuiltWorlds.Of(layoutJson, intent, placesJson: placesJson);
        if (overrideRefusals && built.Ended is not null)
            built = BuiltWorlds.Of(layoutJson, intent, placesJson: placesJson, pastRefusals: true);
        return WriteBuilt(doc, built, intent, layoutJson, decorate, accounts,
                            placesJson, overrideRefusals);
    }

    /// <summary>The export after the build: checks the world, writes the document, checks it and writes the XML.</summary>
    /// <param name="doc">The map document written into.</param>
    /// <param name="built">The world, built from any ground.</param>
    /// <param name="intent">The intent as authored, which the document checks read.</param>
    /// <param name="layoutJson">The sketch layout the world was built from, or null.</param>
    /// <param name="decorate">What a caller adds to the document before it is written.</param>
    /// <param name="accounts">The accounts of the authors named, by name.</param>
    /// <param name="placesJson">The map's places document, or null.</param>
    /// <param name="overrideRefusals">Whether a refusal rides along as a complaint and stops nothing.</param>
    public static MapExportResult WriteBuilt(
        Dict doc, BuiltWorld built, MapIntent intent, string? layoutJson = null, Action<Dict>? decorate = null,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null, string? placesJson = null,
        bool overrideRefusals = false)
    {
        var gates = Ask(doc, built, intent, layoutJson, decorate, accounts, placesJson);
        return Past(gates, overrideRefusals, () =>
        {
            var renewCubes = RoomFraming.RenewableCubeFootprints(built.Intent, built.Shells);
            var sketchXml = MapXmlFile.Write(doc, isIntent: true, built.Intent, worldBlocks: null, resources: [], renewCubes);
            return MapFileReadBack.Fault(sketchXml, built.Standing) is { } fault ? new(fault, null, null)
                : new(null, sketchXml, built, doc, Carried(gates.Raised));
        });
    }

    /// <summary>The refusal of a board whose extent is past what the studio builds, or null; no override lifts it.</summary>
    /// <param name="layoutJson">The sketch layout.</param>
    public static Refusal? TooLarge(string layoutJson) => SketchLayoutCheck.Check(layoutJson) is { Refuses: true } oversized
        ? new Refusal(422, "the board cannot be built as drawn", [.. oversized.Refusals]) : null;

    /// <summary>Writes the intent of a built map into its document and asks every gate an export of it asks.</summary>
    /// <param name="doc">The map document written into.</param>
    /// <param name="built">The world, built from any ground.</param>
    /// <param name="intent">The intent as authored, which the document checks read.</param>
    /// <param name="layoutJson">The sketch layout the world was built from, or null.</param>
    /// <param name="decorate">What a caller adds to the document before it is judged.</param>
    /// <param name="accounts">The accounts of the authors named, by name.</param>
    /// <param name="placesJson">The map's places document, or null.</param>
    public static ExportGates Ask(
        Dict doc, BuiltWorld built, MapIntent intent, string? layoutJson = null, Action<Dict>? decorate = null,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null, string? placesJson = null)
    {
        var gates = new ExportGates(CheckStation.Document, CheckStation.Xml, CheckStation.Walk) { Build = built.Declined ?? [] };
        var documents = new MapDocuments(intent, layoutJson, placesJson);
        if (built.Ended is { } ended)
        {
            gates.Asked(CheckStation.Document, [.. ended.Findings.GroupBy(finding => finding.Name).Select(rule => (rule.Key, new Findings([.. rule]))), Played(documents)]);
            return gates;
        }

        try { AskFinished(gates, doc, built, documents, decorate, accounts); }
        catch (Exception fault) when (gates.Refusal is not null && fault is not DressingParseException) { }
        return gates;
    }

    private static void AskFinished(
        ExportGates gates, Dict doc, BuiltWorld built, MapDocuments documents, Action<Dict>? decorate,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts)
    {
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        decorate?.Invoke(doc);
        BuilderCredits.Apply(doc, built.Dressing.TreeBuilders, built.Dressing.ObjectBuilders, accounts);

        gates.Asked(CheckStation.Document, KeptAnswers.Documents(built, documents, () => [Played(documents),
            (ExportGates.Documents, DocumentCheck.Statements(documents).AsComplaints())]));
        gates.Asked(CheckStation.Xml, MapFileCheck.Of(new ComposedMap(doc, built.Standing, Authored: true,
            Includes: MapXmlFile.Includes(doc, isIntent: true, built.Intent))));
        (gates.Walk, var answers) = KeptAnswers.Walk(built, doc, documents);
        gates.Walked(answers);
    }

    private static (string Gate, Findings Findings) Played(MapDocuments documents)
    {
        var play = DocumentCheck.Play(documents);
        return (ExportGates.Play, documents.LayoutJson is null ? play.AsComplaints() : play);
    }

    private static MapExportResult Past(ExportGates gates, bool overrideRefusals, Func<MapExportResult> rest)
    {
        if (gates.Refusal is not { } refusal) return rest();
        if (!overrideRefusals || gates.NotAsked is not null) return new(refusal, null, null);
        try { return rest(); }
        catch (Exception fault) when (fault is not DressingParseException) { return new(refusal, null, null); }
    }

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

    private static MapExportResult Refuse(string error, IReadOnlyList<Finding> findings, int status) =>
        new(new Refusal(status, error, findings), null, null);
}
