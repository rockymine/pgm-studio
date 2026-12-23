using PgmStudio.Build.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>What a wool box is filled with.</summary>
/// <param name="Family">The form.</param>
/// <param name="Placement">Where its room lies.</param>
/// <param name="Flip">Whether it is mirrored along its docked side.</param>
/// <param name="WoolAtEnd">Whether the wool lies at an end of the form.</param>
/// <param name="AttachmentWidth">The cells a donut's entry is wide, or zero for one lane.</param>
/// <param name="RingWalls">The walls of a donut, or null for one lane each.</param>
public sealed record WoolFill(
    CompoundForm Family, RoomPlacement Placement, bool Flip, bool WoolAtEnd = false, int AttachmentWidth = 0,
    RingWalls? RingWalls = null)
{
    /// <summary>A straight lane to its room.</summary>
    public static WoolFill Straight { get; } = new(CompoundForm.I, RoomPlacement.Inline, Flip: false);
}

/// <summary>What a hub box is filled with.</summary>
/// <param name="Form">The form.</param>
/// <param name="FlipV">Whether the laid form is mirrored across the middle of its depth.</param>
/// <param name="Walls">The walls of a ring, or null for one lane each.</param>
/// <param name="Arms">The stretch of each arm along the spine, or null.</param>
public sealed record HubFill(CompoundForm Form, bool FlipV = false, RingWalls? Walls = null, IReadOnlyList<Span>? Arms = null);

/// <summary>The box a piece belongs to.</summary>
/// <param name="Id">The id of the box.</param>
/// <param name="Role">What the box is, a <see cref="TeamRoles"/> word.</param>
public sealed record BoxRef(string Id, string Role)
{
    public override string ToString() => Id;
}

/// <summary>A rectangle of a team's ground with a role, in cells; the form laid in it touches its sides and need not fill it.</summary>
/// <param name="Id">Its name.</param>
/// <param name="Role">Its role, a <see cref="TeamRoles"/> word.</param>
/// <param name="Rect">The cells it covers.</param>
/// <param name="LaneWidth">How wide a lane inside it is, in cells.</param>
/// <param name="Hub">What a hub is filled with, or null.</param>
/// <param name="Wool">What a wool box is filled with, or null.</param>
public sealed record Box(
    string Id, string Role, ColumnRect Rect, int LaneWidth, HubFill? Hub = null, WoolFill? Wool = null)
{
    /// <summary>What its pieces carry of it.</summary>
    public BoxRef Ref => new(Id, Role);
}
