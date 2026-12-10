using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Sketch;

/// <summary>The kind of thing each stage of a sketch ground's history is, as a <see cref="GroundLayings"/> word.</summary>
public static class GroundLaying
{
    /// <summary>The kind of a standing shape that is not a mesh: an override, a loft, a polyline as its sides make
    /// it a cliff, a road or a crest, and any other a place.</summary>
    public static string Of(SketchShape shape) =>
        shape.Override ? GroundLayings.Override
        : ShapeLoft.Is(shape) ? GroundLayings.Loft
        : shape.Type != ShapeKinds.Polyline ? GroundLayings.Place
        : shape.Sides is not { } sides ? GroundLayings.Crest
        : sides.Left?.Dramatic == true || sides.Right?.Dramatic == true ? GroundLayings.Cliff
        : GroundLayings.Road;

    /// <summary>The kind of one stage of the history: what its <see cref="GroundStageKind"/> says, and for a
    /// standing shape the kind of <paramref name="standing"/>.</summary>
    public static string Of(GroundStageKind kind, SketchShape? standing) => kind switch
    {
        GroundStageKind.Drawn => GroundLayings.Shapes,
        GroundStageKind.Mesh => GroundLayings.Mesh,
        GroundStageKind.Standing when standing is not null => Of(standing),
        GroundStageKind.Standing => GroundLayings.Place,
        GroundStageKind.Modifier => GroundLayings.Modifier,
        GroundStageKind.Fix => GroundLayings.Fix,
        GroundStageKind.Rooms => GroundLayings.Room,
        _ => GroundLayings.Enclosure,
    };
}
