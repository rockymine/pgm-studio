using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Sketch;

/// <summary>What the Decoration phase calls each prop kind: its glyph, its name for one, the heading its placements
/// are listed under, and the gesture that places one. The list and the inspector read the same row, so a prop is
/// named the same wherever it is shown.</summary>
public static class PropKindNames
{
    public sealed record Names(string Icon, string One, string Many, string Gesture);

    /// <summary>Every kind, in the order the Placed list shows them.</summary>
    public static readonly IReadOnlyList<(string Kind, Names Names)> All =
    [
        (ThingKinds.Stroke, new("spline", "Stroke", "Paths and paint", "Drag along the canvas to lay this.")),
        (ThingKinds.Fluid, new("waves", "Fluid", "Channels", "Drag along the canvas to dig this.")),
        (ThingKinds.House, new("home", "Building", "Buildings", "Drag a rectangle on the canvas for its footprint.")),
        (ThingKinds.Tree, new("trees", "Tree", "Trees", "The next click on the canvas places this.")),
        (ThingKinds.Boulder, new("mountain", "Boulder", "Boulders", "The next click on the canvas places this.")),
        (ThingKinds.Flora, new("flower", "Ground cover", "Ground cover", "Drag a ring on the canvas where this grows.")),
        (ThingKinds.Chest, new("box", "Chest", "Chests", "The next click on the canvas places this.")),
        (ThingKinds.Cloud, new("ellipse", "Cloud", "Clouds", "Stated in the decoration document; drag it to move it.")),
        (ThingKinds.Schematic, new("blocks", "Schematic", "Schematics", "Stated in the document; drag it to move it.")),
    ];

    private static readonly Names Unknown = new("shapes", "Decoration", "Other", "Place this on the canvas.");

    public static Names Of(string kind) => All.FirstOrDefault(entry => entry.Kind == kind).Names ?? Unknown;
}
