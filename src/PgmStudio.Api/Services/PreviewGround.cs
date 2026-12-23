using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Services;

/// <summary>The made-up ground a preview stands its subject on.</summary>
internal static class PreviewGround
{
    private static readonly PieceId Ground = new(PieceKinds.Ground, "preview", 0);

    /// <summary>Lays <paramref name="blockAt"/>'s block at every course of <paramref name="tops"/> from <paramref name="floor"/> to under its top.</summary>
    public static void Lay(VoxelWorld world, WorldProvenance record, IReadOnlyDictionary<Column, int> tops,
                           Func<int, int> blockAt, int floor = 0) =>
        Commit.Write(world, record, BuildOperations.Lay, Ground, [(null, [.. tops.SelectMany(column =>
            Enumerable.Range(floor, column.Value - floor).Select(y => new LaidBlock(column.Key.X, y, column.Key.Z, blockAt(y), 0)))])]);
}
