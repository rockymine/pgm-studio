using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors;

/// <summary>How an outline is redrawn as a coast, or a line with bends.</summary>
/// <param name="Wander">How far it may stray from what was drawn, in blocks.</param>
/// <param name="Step">The blocks between cuts, or in one bend of a line.</param>
/// <param name="Seed">Which of the possible bends it is.</param>
/// <param name="Tension">The length of the curve handles as a share of their edge.</param>
/// <param name="Side">Which way the edges of an outline move; out where absent.</param>
/// <param name="Edges">The edges to bend, by their first vertex; absent, all.</param>
/// <param name="Fan">False bends an outline on the axis without its own images.</param>
public sealed record ShapeBend(
    double Wander, double Step, uint Seed, double? Tension = null, BendSide? Side = null, IReadOnlyList<int>? Edges = null,
    bool? Fan = null)
{
    /// <summary>The tension of a bend that states none.</summary>
    public const double DefaultTension = 0.22;

    /// <summary>The layout with this bend made to the shape or piece of an id.</summary>
    /// <param name="layoutJson">The stored layout.</param>
    /// <param name="shapeId">The id of the shape, paint rule, fluid, ground cover or modifier.</param>
    /// <param name="held">How many cut points found no room on the side asked for.</param>
    public GeometryEdit ApplyTo(string? layoutJson, string shapeId, out int held)
    {
        held = 0;
        if (Wander <= 0 || Step <= 0)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"the bend of '{shapeId}' has a `wander` of {Wander} blocks and a `step` of {Step} blocks, "
                + "not both more than 0", Field: "wander", Subjects: [shapeId]));
        return SketchGeometryEdit.Bend(layoutJson, shapeId, this, out held);
    }
}
