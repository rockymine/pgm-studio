using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Pgm.Authoring;

/// <summary>How an edit carries what a piece holds: moved, stretched or turned.</summary>
/// <param name="Corner">Where a corner of its region goes.</param>
/// <param name="Stand">Where a point standing on its ground goes.</param>
/// <param name="Rect">What a wing of its house becomes.</param>
/// <param name="Turn">How the sides its doors open on turn.</param>
internal sealed record PieceCarry(
    Func<double, double, (double X, double Z)> Corner, Func<double, double, (double X, double Z)> Stand,
    Func<Rectangle, Rectangle> Rect, Turn Turn = Turn.None)
{
    /// <summary>A move by a displacement along the ground.</summary>
    public static PieceCarry By(Vec3 step) => new(step.Moves, step.Moves, rect => rect.Shifted(step.X, step.Z));

    /// <summary>A stretch of one rectangle onto another, points kept on the half-block lattice they stood on.</summary>
    public static PieceCarry Onto(Rectangle from, Rectangle to)
    {
        return new((x, z) => from.Onto(to, x, z), Stood, rect =>
        {
            var (low, high) = (from.Onto(to, rect.MinX, rect.MinZ), from.Onto(to, rect.MaxX, rect.MaxZ));
            return Rectangle.Around([low, high]).Rounded();
        });

        (double, double) Stood(double x, double z) =>
            from.Onto(to, x, z) is var (toX, toZ) ? (OnLattice(toX, x), OnLattice(toZ, z)) : default;

        static double OnLattice(double stretched, double was)
        {
            var half = was - Math.Floor(was);
            return Math.Round(stretched - half, MidpointRounding.AwayFromZero) + half;
        }
    }

    /// <summary>Quarter turns clockwise about the middle of a rectangle, shifted back onto the block grid.</summary>
    public static PieceCarry Quarters(Rectangle around, int quarters)
    {
        var turn = Turns.Quarters(quarters);
        var (middleX, middleZ) = around.Centre;
        var turned = turn.RectAbout(around, middleX, middleZ);
        var (gridX, gridZ) = Column.Holding(turned.MinX, turned.MinZ);
        var onGrid = By(new Vec3(gridX, 0, gridZ) - new Vec3(turned.MinX, 0, turned.MinZ));
        return new(Turned, Turned, rect => onGrid.Rect(turn.RectAbout(rect, middleX, middleZ)), turn);

        (double, double) Turned(double x, double z) =>
            turn.About(x, z, middleX, middleZ) is var (toX, toZ) ? onGrid.Stand(toX, toZ) : default;
    }

    /// <summary>A point carried, at the height it was stated at.</summary>
    public Pt Of(Pt point)
    {
        var (x, z) = Stand(point.X, point.Z);
        return point with { X = x, Z = z };
    }

    /// <summary>An iron cube carried by the marker it stands for, keeping its size.</summary>
    public IronCube Of(IronCube cube)
    {
        var marker = RoomFrames.IronMarker(cube);
        var (x, z) = Stand(marker.X, marker.Z);
        var carried = RoomFrames.IronCube(x, z);
        return cube with { MinX = carried.MinX, MinZ = carried.MinZ };
    }

    /// <summary>A region's ring carried.</summary>
    public RegionRing Of(RegionRing ring) => ring.Mapped(Corner);

    /// <summary>A house carried, or null for none.</summary>
    public RoomHouse? Of(RoomHouse? house) => house?.Mapped(Rect, Turn);

    /// <summary>A room's doors carried, in their order.</summary>
    public List<StatedDoor> Of(IEnumerable<StatedDoor> doors) => [.. doors.Select(door => door.Mapped(Stand, side => side.Turned(Turn)))];

    /// <summary>A spawn carried with all it holds, its players facing as they did.</summary>
    public SpawnIntent Of(SpawnIntent spawn) => spawn with
    {
        Protection = [.. spawn.Protection.Select(Of)], X = Of(spawn.Point).X, Z = Of(spawn.Point).Z, House = Of(spawn.House),
        Doors = Of(spawn.Doors), Iron = [.. spawn.Iron.Select(Of)],
    };

    /// <summary>A wool room carried with all it holds.</summary>
    public WoolIntent Of(WoolIntent wool) => wool with
    {
        Protection = [.. wool.Protection.Select(Of)], Spawn = wool.Spawn.Moved(Of(wool.Spawn.Point)), House = Of(wool.House), Doors = Of(wool.Doors),
    };
}
