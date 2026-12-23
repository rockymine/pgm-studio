using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Shapes;

/// <summary>A rectangle of cells and the part it plays in its compound (<see cref="CompoundParts"/>).</summary>
public sealed record FormRect(ColumnRect Rect, string Part);

/// <summary>A shape made of rectangles, and the bays, holes and notches they leave.</summary>
/// <param name="Rects">The pieces, each with its part; a room comes last.</param>
/// <param name="Vacancies">The empty space the pieces leave inside their box.</param>
/// <param name="Marker">Where the spawn or wool stands, in the box's cells, or null.</param>
public sealed record Compound(
    IReadOnlyList<FormRect> Rects, IReadOnlyList<ShapeVacancy> Vacancies, (double X, double Z)? Marker = null)
{
    /// <summary>The piece the compound ends in, or null for a compound with no room.</summary>
    public FormRect? Room => Rects.FirstOrDefault(piece => piece.Part == CompoundParts.Room);

    /// <summary>The same compound without its room and marker: the ground that leads to the room.</summary>
    public Compound WithoutRoom() =>
        new([.. Rects.Where(piece => piece.Part != CompoundParts.Room)], Vacancies);

    /// <summary>The compound, its pieces, vacancies, mouths and marker, turned onto its own box.</summary>
    public Compound Turned(Turn turn, int width, int height) => turn == Turn.None ? this : new(
        [.. Rects.Select(piece => piece with { Rect = turn.Rect(piece.Rect, width, height) })],
        [.. Vacancies.Select(vacancy => vacancy with
        {
            Rect = turn.Rect(vacancy.Rect, width, height),
            Mouth = vacancy.Mouth?.Turned(turn),
        })],
        Marker is { } marker ? turn.Point(marker.X, marker.Z, width, height) : null);
}

/// <summary>
/// The per-side widths of a ring's four walls, in cells — the widening knob every ring-bodied form shares
/// (the Ring, the P's loop, the G's ring, the Double-hole's, and the donut's).
///
/// <para>A ring built at one lane width has four equal walls; a ring built at four is the same shape with
/// one side wider than the rest, which is how an author says more play flows through that side. Every emitter
/// takes a single <c>laneWidth</c> today, so <see cref="Uniform"/> is what they all pass and the widened cases are the
/// reason this type exists at all.</para>
/// </summary>
public readonly record struct RingWalls(int Top, int Right, int Bottom, int Left)
{
    /// <summary>All four walls at one lane width — the single-<c>laneWidth</c> ring every form builds today.</summary>
    public static RingWalls Uniform(int laneWidth) => new(laneWidth, laneWidth, laneWidth, laneWidth);

    /// <summary>The narrowest wall — what a corridor-minimum check reads.</summary>
    public int Min => Math.Min(Math.Min(Top, Right), Math.Min(Bottom, Left));

    /// <summary>The widest wall — the numerator of the spread ratio.</summary>
    public int Max => Math.Max(Math.Max(Top, Right), Math.Max(Bottom, Left));
}
