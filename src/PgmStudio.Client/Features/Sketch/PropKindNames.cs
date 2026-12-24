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
        (PieceKinds.Stroke, new("spline", "Stroke", "Paths and paint", "Drag along the canvas to lay this.")),
        (PieceKinds.Fluid, new("waves", "Fluid", "Channels", "Drag along the canvas to dig this.")),
        (PieceKinds.House, new("home", "Building", "Buildings", "Drag a rectangle on the canvas for its footprint.")),
        (PieceKinds.Tree, new("trees", "Tree", "Trees", "The next click on the canvas places this.")),
        (PieceKinds.Boulder, new("mountain", "Boulder", "Boulders", "The next click on the canvas places this.")),
        (PieceKinds.Flora, new("flower", "Ground cover", "Ground cover", "Drag a ring on the canvas where this grows.")),
        (PieceKinds.Chest, new("box", "Chest", "Chests", "The next click on the canvas places this.")),
        (PieceKinds.Cloud, new("ellipse", "Cloud", "Clouds", "Stated in the decoration document; drag it to move it.")),
        (PieceKinds.Object, new("blocks", "Object", "Objects", "Stated in the document; drag it to move it.")),
    ];

    private static readonly Names Unknown = new("shapes", "Decoration", "Other", "Place this on the canvas.");

    /// <summary>What a placement of <paramref name="kind"/> is listed as: the label of the recipe it names where it is a stated one.</summary>
    public static string PieceOf(string kind, string? label) => kind == StatedRecipes.Kind ? label ?? PieceKinds.Object : kind;

    public static Names Of(string kind) => All.FirstOrDefault(entry => entry.Kind == kind).Names ?? Unknown;
}
