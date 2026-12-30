using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>Builds the ground.</summary>
public static class GroundOperations
{
    /// <summary>Lays the ground of every piece the map lists and reads the surfaces it leaves.</summary>
    public static void Ground(BuildSite site)
    {
        Lay(site.World, site.Log, site.Map.Pieces.Select(piece => piece.Settings).OfType<ILaysGround>().SelectMany(piece => piece.Moves));
        site.Terrain = TerrainBuilder.Read(site.World, site.Log, site.Ground.Columns, site.Ground.PieceLayers);
        site.Standing.Ground = site.Terrain.Ground;
        site.Standing.MeasuredCeiling = Math.Min(BuildCeiling.Of(BuildCeiling.Surface(site.Terrain.Ground.Values)), VoxelWorld.MaxHeight - 1);
    }

    /// <summary>Lays <paramref name="moves"/> by turn into <paramref name="world"/>, one step of <paramref name="log"/> each.</summary>
    public static void Lay(VoxelWorld world, WorldProvenance log, IEnumerable<PieceMove> moves)
    {
        foreach (var move in moves.OrderBy(move => move.Turn))
            if (move.Courses.Count > 0 || move.Removed.Count > 0)
                Commit.Write(world, log, OperationOf(move.Of?.Kind), move.Piece, [(move.Part, [.. BlocksOf(move)])], move: move.Of?.Name);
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
