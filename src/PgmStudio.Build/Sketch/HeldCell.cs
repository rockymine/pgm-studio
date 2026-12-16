using PgmStudio.World;

namespace PgmStudio.Build.Sketch;

/// <summary>One cell of the held ground (<see cref="SketchRasterizer.HeldGround"/>): what holds it, a place or a
/// structure, and the top course it is held at in its layer's own y, or null where it is held at the top the drawn
/// shapes give it.</summary>
public sealed record HeldCell(GroundHold Hold, int? TopCourse);
