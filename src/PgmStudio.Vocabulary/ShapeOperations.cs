namespace PgmStudio.Vocabulary;

/// <summary>
/// What a sketch shape does to its layer. The rasterizer that lays the ground, the gate that reads a layout and
/// the canvas that draws one all spell them, so they are one set. A word none of them knows reads as
/// <see cref="Add"/>.
/// </summary>
public static class ShapeOperations
{
    /// <summary>The shape builds ground over its outline.</summary>
    public const string Add = "add";

    /// <summary>The shape cuts ground away: it empties the columns of its outline on its own layer.</summary>
    public const string Subtract = "subtract";

    /// <summary>The shape is the floor of an underground section: ground over its outline, with the air over
    /// it, the surround and the roof derived from it.</summary>
    public const string Enclose = "enclose";

    /// <summary>The words a shape may state.</summary>
    public static readonly string[] All = [Add, Subtract, Enclose];
}
