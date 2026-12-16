using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>The kind of thing a standing shape is, as a <see cref="BuildStepKinds"/> word.</summary>
public static class GroundLaying
{
    /// <summary>The kind of a standing shape that is not a mesh: an override, a loft, a polyline as its sides make
    /// it a cliff, a road or a crest, and any other a place.</summary>
    public static string Of(SketchShape shape) =>
        shape.Override ? BuildStepKinds.Override
        : ShapeLoft.Is(shape) ? BuildStepKinds.Loft
        : shape.Type != ShapeKinds.Polyline ? BuildStepKinds.Place
        : shape.Sides is not { } sides ? BuildStepKinds.Crest
        : sides.Left?.Dramatic == true || sides.Right?.Dramatic == true ? BuildStepKinds.Cliff
        : BuildStepKinds.Road;
}
