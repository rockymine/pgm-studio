using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>Finds the room an object stands for, on every side of the symmetry.</summary>
public static class RoomObjects
{
    private sealed record Room(string Id, string Use, Pt Marker, IReadOnlyList<RegionRing> Ground, PieceId House, Func<Piece> Built);

    /// <summary>The house one copy of an object stands for, refused where there is none.</summary>
    /// <param name="map">The map as read so far.</param>
    /// <param name="named">The id of a spawn or wool.</param>
    /// <param name="copy">One copy of the object.</param>
    public static PieceId HouseOf(ReadMap map, string named, Piece copy)
    {
        var rooms = RoomsOf(map);
        var room = rooms.FirstOrDefault(room => room.Id == named)
            ?? throw Refused(copy, $"names '{named}', which no spawn or wool is called; {Known(rooms)}");
        var at = room.Marker.Image(map.Fold, copy.Id.Image);
        var alike = rooms.Where(other => other.Use == room.Use).ToList();
        var image = alike.FirstOrDefault(other => Fold.SamePlace((other.Marker.X, other.Marker.Z), (at.X, at.Z)))
            ?? alike.FirstOrDefault(other => other.Ground.Ground().Contains(Column.Holding(at.X, at.Z)))
            ?? throw Refused(copy, $"names '{named}', and no {room.Use} stands at its image ({at.X}, {at.Z}); state `mirrors: false` for an object of one side");
        if (image.Built().Settings is RoomSettings { House: not null })
            throw Refused(copy, $"names '{named}', and '{image.Id}' still builds its own house; state `house.style` null on '{image.Id}'");
        return image.House;
    }

    private static List<Room> RoomsOf(ReadMap map) =>
    [
        .. map.Intent.Spawns.Select(spawn => new Room(spawn.Id, PieceKinds.Spawn, spawn.Point, spawn.Protection, spawn.Stamp.For(PieceKinds.House), () => RoomPieces.Of(map, spawn))),
        .. (map.Intent.Wools ?? []).Select(wool => new Room(wool.Id, PieceKinds.WoolRoom, wool.Spawn, wool.Protection, wool.Stamp.For(PieceKinds.House), () => RoomPieces.Of(map, wool))),
    ];

    private static string Known(List<Room> rooms) => rooms.Count == 0 ? "the map has none" : $"there are {string.Join(", ", rooms.Select(room => $"'{room.Id}'"))}";

    private static DressingParseException Refused(Piece copy, string detail) => new($"prop '{copy.Id.Unit}'", "room", detail);
}
