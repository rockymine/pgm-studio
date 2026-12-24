using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>Builds the ground.</summary>
public static class GroundOperations
{
    /// <summary>Lays the ground of every piece the map lists.</summary>
    public static void Ground(BuildSite site) =>
        Lay(site.Terrain, site.Map.Pieces.Select(piece => piece.Settings).OfType<ILaysGround>().SelectMany(piece => piece.Moves));

    /// <summary>Lays <paramref name="moves"/> by turn into <paramref name="terrain"/>, one step each.</summary>
    public static void Lay(BuiltTerrain terrain, IEnumerable<PieceMove> moves)
    {
        foreach (var move in moves.OrderBy(move => move.Turn))
            if (move.Courses.Count > 0 || move.Removed.Count > 0)
                Commit.Write(terrain.World, terrain.Record, OperationOf(move.Of?.Kind), move.Piece, [(move.Part, [.. BlocksOf(move)])]);
    }

    private static string OperationOf(string? kind) => kind switch
    {
        GroundKinds.Mesh or GroundKinds.Fix => BuildOperations.Solve,
        GroundKinds.Modifier => BuildOperations.Change,
        _ => BuildOperations.Lay,
    };

    private static IEnumerable<LaidBlock> BlocksOf(PieceMove move) =>
        move.Removed.SelectMany(column => column.Value.Courses().Select(y => new LaidBlock(column.Key.X, y, column.Key.Z, Blocks.Air, 0)))
            .Concat(move.Courses.SelectMany(column => column.Value.Courses()
                .Select(y => new LaidBlock(column.Key.X, y, column.Key.Z, y == 0 ? Blocks.Bedrock : Blocks.Stone, 0))));
}
