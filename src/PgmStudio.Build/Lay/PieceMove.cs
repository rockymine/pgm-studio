using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>What one piece lays and takes away in one move of the ground.</summary>
/// <param name="Turn">Its place among the moves of every piece, from 0.</param>
/// <param name="Piece">The piece its blocks belong to.</param>
/// <param name="Part">The part of that piece, or null.</param>
/// <param name="Of">The move it is part of, its columns left out, or null.</param>
public sealed record PieceMove(int Turn, PieceId Piece, string? Part, GroundMove? Of)
{
    /// <summary>Per column, the courses it lays.</summary>
    public IReadOnlyDictionary<Column, CourseSet> Courses { get; init; } = new Dictionary<Column, CourseSet>();

    /// <summary>Per column, the courses it takes away, none of which it lays.</summary>
    public IReadOnlyDictionary<Column, CourseSet> Removed { get; init; } = new Dictionary<Column, CourseSet>();

    /// <summary>The flat shape it lays as drawn, or null.</summary>
    public DrawnShape? Drawn { get; init; }
}

/// <summary>What a piece of the ground states: the moves it lays.</summary>
/// <param name="Moves">Its moves, in order.</param>
public sealed record GroundSettings(IReadOnlyList<PieceMove> Moves) : ILaysGround;

/// <summary>The statement of a piece that lays ground.</summary>
public interface ILaysGround
{
    /// <summary>The moves of the ground the piece lays, in order.</summary>
    IReadOnlyList<PieceMove> Moves { get; }
}
