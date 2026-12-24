using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>The kind of piece a standing shape is, as a <see cref="GroundKinds"/> word.</summary>
public static class GroundLaying
{
    /// <summary>The kind of a standing shape that is not a mesh: an override, a loft, a polyline as its sides make
    /// it a cliff, a road or a crest, and any other a place.</summary>
    public static string Of(SketchShape shape) =>
        shape.Override ? GroundKinds.Override
        : ShapeLoft.Is(shape) ? GroundKinds.Loft
        : shape.Type != ShapeKinds.Polyline ? GroundKinds.Place
        : shape.Sides is not { } sides ? GroundKinds.Crest
        : sides.Left?.Dramatic == true || sides.Right?.Dramatic == true ? GroundKinds.Cliff
        : GroundKinds.Road;
}
