using PgmStudio.Geom;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

/// <summary>A defence wall.</summary>
/// <param name="Outer">The piece on the attack's side of it.</param>
/// <param name="Inner">The piece on the wool's side of it.</param>
public sealed record ComposedWall(string Outer, string Inner);

/// <summary>Stands the bedrock walls on the way to each wool: one across a plain way, and two across a way that goes round a hole.</summary>
public static class WallPlacer
{
    /// <summary>The id suffix of the piece cut off a lane on the wool's side of its wall.</summary>
    public const string InnerSuffix = "-inner";

    /// <summary>The shortest straight lane a wall has room on, in cells of <paramref name="cell"/> blocks.</summary>
    public static int LaneCells(int cell) => (ApproachWall.StandoffMinBlocks + cell - 1) / cell + 1;

    /// <summary>The unit with a wall before each wool that has room for one, its lane cut in two.</summary>
    public static (TeamUnit Unit, IReadOnlyList<ComposedWall> Walls) Place(TeamUnit unit, int cell)
    {
        var laid = new WalledPieces(unit.Pieces, []);
        foreach (var wool in unit.Wools)
            if (laid.Pieces.FirstOrDefault(piece => piece.Id == wool.Piece) is { } room && Before(room, laid.Pieces, cell) is { } walled)
                laid = new(walled.Pieces, [.. laid.Walls, .. walled.Walls]);
        return (unit with { Pieces = laid.Pieces }, laid.Walls);
    }

    private static WalledPieces? Before(UnitPiece room, IReadOnlyList<UnitPiece> pieces, int cell)
    {
        var front = Columns.Of([.. pieces.Where(piece => piece.Box.Role == TeamRoles.FrontLine).Select(piece => piece.Rect)]);
        if (front.IsEmpty) return null;
        var approach = new WoolApproach(pieces, room, cell);
        return approach.Pairs().Select(pair => approach.Wall(pieces, pair)).FirstOrDefault(walled => walled is not null)
            ?? (approach.Across(front) is { } place ? approach.Wall(pieces, [place]) : null);
    }
}
