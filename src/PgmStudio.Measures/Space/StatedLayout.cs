using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>A rectangle of a layout.</summary>
/// <param name="Role">What it is in the layout, a <see cref="LayoutRoles"/> word.</param>
/// <param name="Rect">The columns it covers.</param>
/// <param name="AlongX">Whether its ridge runs along x.</param>
/// <param name="Name">The id of the thing it belongs to, or null.</param>
/// <param name="Foot">How far it starts over the ground or floor, in blocks.</param>
/// <param name="Top">How far it ends over the ground or floor, in blocks.</param>
/// <param name="At">Its middle, where that is no middle of whole columns, or null.</param>
/// <param name="Covers">The columns it covers, where they are no whole rectangle, or null.</param>
public sealed record StatedRect(string Role, ColumnRect Rect, bool AlongX = false, string? Name = null, double Foot = 0, double Top = 0,
    (double X, double Z)? At = null, Columns? Covers = null)
{
    /// <summary>Its middle over the plan.</summary>
    public (double X, double Z) Middle => At ?? (Rect.CenterX, Rect.CenterZ);

    /// <summary>How many columns it covers.</summary>
    public int Covered => Covers?.Count ?? Rect.Width * Rect.Depth;

    /// <summary>Its height, in blocks.</summary>
    public double Height => Top - Foot;
}

/// <summary>Rectangles laid against each other, stated by a document or read as the boxes of built pieces.</summary>
/// <param name="Rects">The rectangles, numbered in this order.</param>
public sealed record StatedLayout(IReadOnlyList<StatedRect> Rects)
{
    /// <summary>The rectangles stated as <paramref name="role"/>, as subjects.</summary>
    public IEnumerable<Subject> Named(string role) => Every.Where(subject => At(subject).Role == role);

    /// <summary>The rectangle <paramref name="subject"/> is.</summary>
    public StatedRect At(Subject subject) => Rects[subject.Number!.Value];

    /// <summary>The rectangles that are <paramref name="role"/> to <paramref name="subject"/>: halls, later ones of its role, or those of its name.</summary>
    public IEnumerable<Subject> Others(Subject subject, string role) =>
        role == LayoutRoles.Hall ? Every.Where(other => other.Number != subject.Number && IsHall(other, subject))
            : role == At(subject).Role ? Named(role).Where(other => other.Number > subject.Number)
            : Named(role).Where(other => other.Part == subject.Part);

    /// <summary>The side of <paramref name="subject"/> that <paramref name="other"/> abuts, where the whole side of one of them is shared, or null.</summary>
    public Side? WholeSide(Subject subject, Subject other)
    {
        var layout = RectLayout.Read([At(subject).Rect, At(other).Rect]);
        return layout.Joints is [var joint] && layout.Whole(joint) ? joint.Shared.Side : null;
    }

    private IEnumerable<Subject> Every => Rects.Select((rect, index) => Subject.Region(rect.Role) with { Number = index, Part = rect.Name });

    private bool IsHall(Subject hall, Subject wing) =>
        WholeSide(wing, hall) is { } side && At(hall).AlongX == side.AlongX() && At(wing).AlongX != side.AlongX();
}
