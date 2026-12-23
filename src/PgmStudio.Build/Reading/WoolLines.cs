using PgmStudio.Build.Sketch;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>One redstone line a wool room is given.</summary>
/// <param name="Id">Its piece, numbered alike on every image of the room.</param>
/// <param name="Wool">The wool whose room it belongs to.</param>
/// <param name="Row">The blocks it lies on, one wide.</param>
public sealed record WoolLine(PieceId Id, WoolIntent Wool, ColumnRect Row);

/// <summary>The redstone lines that mark where the region of a wool room begins.</summary>
public static class WoolLines
{
    /// <summary>The lines of every wool room that states a region and no line in or beside it, and has them switched on.</summary>
    public static IEnumerable<WoolLine> Of(ReadMap map)
    {
        var open = new Lazy<Columns>(() => WoolDoors.Ground(map.Ground.Land, map.Intent));
        var stated = Columns.Of((map.Intent.Structures?.RedstoneLines ?? [])
            .Select(line => ColumnRect.Around([(line.X1, line.Z1), (line.X2, line.Z2)])).ToList());
        foreach (var wool in map.Intent.Wools ?? [])
        {
            var region = wool.Protection.Ground();
            if (!StampSwitches.On(wool.StampsOff, StampSwitches.Line) || region.Grown(1).Overlaps(stated)) continue;
            var authored = map.CarryTo(wool.Stamp.Image);
            var rows = Along(region, HouseOf(map, wool), map.Ground.HallOf(wool.Layer) ?? open.Value)
                .OrderBy(row => authored.ToLocal(row).MinZ).ThenBy(row => authored.ToLocal(row).MinX).ThenBy(row => authored.ToLocal(row).Width);
            foreach (var (at, row) in rows.Index())
                yield return new WoolLine(new PieceId(PieceKinds.RedstoneLine, $"{wool.Stamp.Unit}:{at}", wool.Stamp.Image), wool, row);
        }
    }

    /// <summary>The straight rows of the edge blocks of <paramref name="region"/> that have <paramref name="ground"/>
    /// beside them outside it, without the blocks of <paramref name="house"/>.</summary>
    public static IEnumerable<ColumnRect> Along(Columns region, Columns house, Columns ground) =>
        EdgeRun.Of(BlockEdge.Leaving(region.Except(house), region.Contains).Where(edge => ground.Contains(edge.Outside))).Select(run => run.Inside);

    private static Columns HouseOf(ReadMap map, WoolIntent wool)
    {
        var frame = ReaderTable.FrameOf(map, wool);
        if (frame.Wall == 0) return Columns.Empty;
        return Columns.Of([frame.Footprint, .. RoomHouses.Of(wool.House, frame, wool.Protection, wool.Id).Wings.Select(wing => wing.Rect)]);
    }
}
