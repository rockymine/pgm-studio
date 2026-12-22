using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>One flat shape as it is drawn on one half of a layer, before another shape covers it.</summary>
/// <param name="Layer">The layer it is drawn on.</param>
/// <param name="Half">The half it is drawn on, the only one it cuts.</param>
/// <param name="Piece">The piece it is.</param>
/// <param name="Cuts">Whether it takes ground away.</param>
/// <param name="Courses">Per column, the courses it draws.</param>
public sealed record DrawnShape(string Layer, int Half, PieceId Piece, bool Cuts, IReadOnlyDictionary<(int X, int Z), CourseSet> Courses);
