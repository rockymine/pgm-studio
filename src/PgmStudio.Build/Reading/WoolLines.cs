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
    /// <summary>The lines of every wool room with a region, no line stated in or beside it, and the switch on.</summary>
    public static IEnumerable<WoolLine> Of(ReadMap map)
    {
        var land = new Lazy<Columns>(() => map.Ground.Land);
        var open = new Lazy<Columns>(() => WoolDoors.Ground(land.Value, map.Intent));
        var stated = Columns.Of((map.Intent.Structures?.RedstoneLines ?? [])
            .Select(line => ColumnRect.Around([(line.X1, line.Z1), (line.X2, line.Z2)])).ToList());
        foreach (var wool in map.Intent.Wools ?? [])
        {
            var region = wool.Protection.Ground();
            if (!StampSwitches.On(wool.StampsOff, StampSwitches.Line) || region.Grown(1).Overlaps(stated)) continue;
            var authored = map.CarryTo(wool.Stamp.Image);
            var hall = map.Ground.HallOf(wool.Layer);
            var rows = Along(region, (hall ?? land.Value).Except(HouseOf(map, wool)), hall ?? open.Value)
                .OrderBy(row => authored.ToLocal(row).MinZ).ThenBy(row => authored.ToLocal(row).MinX).ThenBy(row => authored.ToLocal(row).Width);
            foreach (var (at, row) in rows.Index())
                yield return new WoolLine(new PieceId(PieceKinds.RedstoneLine, $"{wool.Stamp.Unit}:{at}", wool.Stamp.Image), wool, row);
        }
    }

    /// <summary>The edge blocks of every wool room's region that have ground beside them outside.</summary>
    public static Columns Edge(MapIntent intent, BuildGround ground)
    {
        var open = new Lazy<Columns>(() => WoolDoors.Ground(ground.Land, intent));
        return Columns.Of((intent.Wools ?? []).SelectMany(wool => wool.Protection.Ground() is var region ? Along(region, region, ground.HallOf(wool.Layer) ?? open.Value) : []).ToList());
    }

    /// <summary>The rows of edge blocks of <paramref name="region"/> that lie on <paramref name="floor"/>, with
    /// <paramref name="ground"/> beside them outside.</summary>
    public static IEnumerable<ColumnRect> Along(Columns region, Columns floor, Columns ground) =>
        EdgeRun.Of(BlockEdge.Leaving(region.Intersect(floor), region.Contains).Where(edge => ground.Contains(edge.Outside))).Select(run => run.Inside);

    private static Columns HouseOf(ReadMap map, WoolIntent wool)
    {
        var frame = ReaderTable.FrameOf(map, wool);
        if (frame.Wall == 0) return Columns.Empty;
        return Columns.Of([frame.Footprint, .. RoomHouses.Of(wool.House, frame, wool.Protection, wool.Id).Wings.Select(wing => wing.Rect)]);
    }
}
