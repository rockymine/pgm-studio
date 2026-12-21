using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export;

/// <summary>What the <see cref="CheckStation.Document"/> station reads: a map's stored documents before anything is
/// built. Either may be missing: a map authored in Configure has an intent and no layout, and a board still being
/// drawn has a layout and no intent.</summary>
/// <param name="Intent">The game settings, or null where the map has none.</param>
/// <param name="LayoutJson">The sketch layout as stored, or null where the map has none.</param>
/// <param name="PlacesJson">The places document as stored, or null where the map has none.</param>
public sealed record MapDocuments(MapIntent? Intent, string? LayoutJson, string? PlacesJson = null);

/// <summary>The checks of a map's stored documents, asked by the findings read and by the export, in the order the
/// findings read has always listed them: the pieces, the board's play rules, the rooms, the measures, the materials
/// and the finish.</summary>
public static class DocumentChecks
{
    /// <summary>The gate the export refuses on: the board's play rules. The other document checks ride on the export
    /// as complaints, the way a rule is raised first.</summary>
    public const string PlayGate = "the board is not playable as drawn";

    /// <summary>The play pieces of a map with no board, read off its intent alone.</summary>
    [Check(CheckStation.Document, Gate = "the pieces", Order = 0)]
    public static IEnumerable<Finding> Pieces(MapDocuments documents) =>
        documents is { Intent: { } intent, LayoutJson: null } ? IntentCheck.Check(intent) : Findings.None;

    /// <summary>The board's play rules: its pieces, the walks a match needs over the ground and the build cells,
    /// and where the pieces meet that ground (<see cref="SketchPlayCheck"/>).</summary>
    [Check(CheckStation.Document, Gate = PlayGate, Order = 1)]
    public static IEnumerable<Finding> BoardPlay(MapDocuments documents) =>
        documents is { Intent: { } intent, LayoutJson: { } layout } ? SketchPlayCheck.Check(layout, intent) : Findings.None;

    /// <summary>The rooms, in the shells the map finishes them with and with their wool doors settled where a board
    /// states them (<see cref="RoomCheck"/>).</summary>
    [Check(CheckStation.Document, Gate = "the rooms", Order = 2)]
    public static IEnumerable<Finding> Rooms(MapDocuments documents) => documents switch
    {
        { Intent: { } intent, LayoutJson: null } => RoomCheck.Check(intent, RoomStyleScope.StylesOf((SketchLayout?)null)),
        { Intent: { } intent, LayoutJson: { } layout } =>
            RoomCheck.Check(WoolDoors.Settled(intent, layout), RoomStyleScope.StylesOf(SketchLayout.Parse(layout))),
        _ => Findings.None,
    };

    /// <summary>The board's measures against its settled intent (<see cref="SketchMeasures"/>).</summary>
    [Check(CheckStation.Document, Gate = "the measures", Order = 3)]
    public static IEnumerable<Finding> Measures(MapDocuments documents) =>
        documents is { Intent: { } intent, LayoutJson: { } layout }
            ? SketchMeasures.Check(layout, WoolDoors.Settled(intent, layout), SketchLayout.Parse(layout)?.Setup?.Board)
            : Findings.None;

    /// <summary>The materials every style the layout names is made of (<see cref="SketchMaterialGate"/>).</summary>
    [Check(CheckStation.Document, Gate = "the materials", Order = 4)]
    public static IEnumerable<Finding> Materials(MapDocuments documents) =>
        documents.LayoutJson is { } layout ? SketchMaterialGate.Check(layout) : Findings.None;

    /// <summary>The drawing as a finished board is judged (<see cref="SketchLayoutCheck.Judge"/>).</summary>
    [Check(CheckStation.Document, Gate = "the finish", Order = 5)]
    public static IEnumerable<Finding> Finish(MapDocuments documents) =>
        documents.LayoutJson is { } layout ? SketchLayoutCheck.Judge(layout) : Findings.None;
}
