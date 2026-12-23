using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>A rectangle of a layout.</summary>
/// <param name="Role">What it is in the layout, a <see cref="LayoutRoles"/> word.</param>
/// <param name="Rect">The columns it covers.</param>
/// <param name="AlongX">Whether its ridge runs along x.</param>
public sealed record StatedRect(string Role, ColumnRect Rect, bool AlongX);

/// <summary>Rectangles laid against each other, stated by a document or read as the boxes of built pieces.</summary>
/// <param name="Rects">The rectangles, numbered in this order.</param>
public sealed record StatedLayout(IReadOnlyList<StatedRect> Rects)
{
    /// <summary>The rectangles stated as <paramref name="role"/>, as subjects.</summary>
    public IEnumerable<Subject> Named(string role) => Every.Where(subject => At(subject).Role == role);

    /// <summary>The rectangle <paramref name="subject"/> is.</summary>
    public StatedRect At(Subject subject) => Rects[subject.Number!.Value];

    /// <summary>The rectangles that are <paramref name="role"/> to <paramref name="subject"/>: its halls, or each later one stated so.</summary>
    public IEnumerable<Subject> Others(Subject subject, string role) =>
        role == LayoutRoles.Hall ? Every.Where(other => other.Number != subject.Number && IsHall(other, subject))
            : Named(role).Where(other => other.Number > subject.Number);

    /// <summary>The side of <paramref name="subject"/> that <paramref name="other"/> abuts, where the whole side of one of them is shared, or null.</summary>
    public Side? WholeSide(Subject subject, Subject other)
    {
        var layout = RectLayout.Read([At(subject).Rect, At(other).Rect]);
        return layout.Joints is [var joint] && layout.Whole(joint) ? joint.Shared.Side : null;
    }

    private IEnumerable<Subject> Every => Rects.Select((rect, index) => Subject.Region(rect.Role) with { Number = index });

    private bool IsHall(Subject hall, Subject wing) =>
        WholeSide(wing, hall) is { } side && At(hall).AlongX == side.AlongX() && At(wing).AlongX != side.AlongX();
}
