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
        (PieceKinds.Paint, new("spline", "Painted path", "Paths and paint", "Drag along the canvas to paint this.")),
        (PieceKinds.Fluid, new("waves", "Fluid", "Channels", "Drag along the canvas to dig this.")),
        (PieceKinds.House, new("home", "Building", "Buildings", "Drag a rectangle on the canvas for its footprint.")),
        (PieceKinds.Tree, new("trees", "Tree", "Trees", "The next click on the canvas places this.")),
        (PieceKinds.Boulder, new("mountain", "Boulder", "Boulders", "The next click on the canvas places this.")),
        (PieceKinds.Flora, new("flower", "Ground cover", "Ground cover", "Drag a ring on the canvas for a meadow. Its rule says what grows and where.")),
        (PieceKinds.Chest, new("box", "Chest", "Chests", "The next click on the canvas places this.")),
        (PieceKinds.Cloud, new("ellipse", "Cloud", "Clouds", "Stated in the decoration document; drag it to move it.")),
        (PieceKinds.Object, new("blocks", "Object", "Objects", "Stated in the document; drag it to move it.")),
    ];

    private static readonly Names Unknown = new("shapes", "Decoration", "Other", "Place this on the canvas.");

    /// <summary>The piece a placement is listed as: its kind, or the label of the stated recipe it names.</summary>
    public static string PieceOf(string kind, string? label) => kind == StatedRecipes.Kind ? StatedRecipes.KindOf(label ?? PieceKinds.Object) : kind;

    public static Names Of(string kind) => All.FirstOrDefault(entry => entry.Kind == kind).Names ?? Unknown;
}
