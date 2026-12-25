using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Intent;

namespace PgmStudio.Pgm.Authoring;

/// <summary>Sets a room's house whole, by the room's id, on every image of it unless <c>alone</c>.</summary>
public static class PlayPieceHouse
{
    /// <summary>Gives the room <paramref name="id"/> the stated <paramref name="house"/>.</summary>
    public static PieceEdit Apply(
        MapIntent intent, string id, RoomHouse house, bool alone = false)
    {
        var symmetry = intent.Symmetry ?? Fold.None;
        if (intent.Spawns.FindIndex(spawn => spawn.Id == id) is var spawnAt and >= 0)
        {
            var spawn = intent.Spawns[spawnAt];
            if (Refused(house, spawn.Protection, spawn.Point, id, spawn: true) is { } refused) return (null, refused);
            return (intent with
            {
                Spawns = PlayPieceMove.Images(intent.Spawns, spawnAt, entry => entry.Stamp, symmetry, alone,
                    (entry, step) => entry with { House = house.Image(symmetry, step) }),
            }, Findings.None);
        }
        var wools = intent.Wools ?? [];
        if (wools.FindIndex(wool => wool.Id == id) is var woolAt and >= 0)
        {
            var wool = wools[woolAt];
            if (Refused(house, wool.Protection, wool.Spawn, id, spawn: false) is { } refused) return (null, refused);
            return (intent with
            {
                Wools = PlayPieceMove.Images(wools, woolAt, entry => entry.Stamp, symmetry, alone,
                    (entry, step) => entry with { House = house.Image(symmetry, step) }),
            }, Findings.None);
        }
        return (null, Findings.Of(new Finding(RequestRules.NoSuchSubject,
            $"the map has no spawn or wool room with the id '{id}'", Field: "id", Subjects: [id])));
    }

    private static Findings? Refused(RoomHouse house, IReadOnlyList<RegionRing> region, Pt point, string id, bool spawn)
    {
        var (unused, unusedField) = spawn ? (house.Chests, "chests") : (house.Monuments, "monuments");
        if (unused is not null)
            return Findings.Of(new Finding(RequestRules.Unreadable,
                $"the house of '{id}' states `{unusedField}`, which a {(spawn ? "spawn" : "wool")} room does not hold",
                Field: $"house.{unusedField}", Subjects: [id]));
        foreach (var (cells, field) in new[] { (house.Chests, "chests"), (house.Monuments, "monuments") })
            for (var at = 0; at < (cells?.Count ?? 0); at++)
                if (cells![at] is not { Length: 2 })
                    return Findings.Of(new Finding(RequestRules.Unreadable,
                        $"cell {at} of the house's `{field}` is not an x and a z", Field: $"house.{field}[{at}]"));
        if (house.Wings.Count == 0)
            return Findings.Of(new Finding(RequestRules.Unreadable, "the house holds no wing", Field: "house.wings"));
        for (var at = 0; at < house.Wings.Count; at++)
        {
            if (house.Wings[at].Corners is not { Count: 2 } corners || corners.Any(corner => corner.Length != 2))
                return Findings.Of(new Finding(RequestRules.Unreadable,
                    $"wing {at} is not two corners with an x and a z each", Field: $"house.wings[{at}]"));
            var cells = RoomHouse.RectOf(house.Wings[at]);
            if (RegionSpan.Blocks(cells).ShortSide < RoomFrames.LeastWing)
                return Findings.Of(new Finding(RequestRules.Unreadable,
                    $"wing {at} is {cells.Width:0} by {cells.Depth:0} blocks, less than "
                    + $"{RoomFrames.LeastWing} blocks across its shorter side, and has no inside", Field: $"house.wings[{at}]", Subjects: [id]));
            if (region.Count > 0 && !region.HoldsAll(RegionSpan.Blocks(cells)))
                return Findings.Of(new Finding(RoomFrameRules.FootprintOffPiece,
                    $"wing {at} of the house of '{id}' would reach outside the region of its room",
                    Field: $"house.wings[{at}]", Subjects: [id]));
        }
        var room = house.Room!.Value;
        var (x, z) = Column.Holding(point.X, point.Z);
        if (!RegionSpan.Contains(room, new Column(x, z)))
            return Findings.Of(new Finding(RequestRules.Unreadable,
                $"the marker of '{id}' would stand outside its room's wing", Field: "house.wings[0]",
                Subjects: [PlayIds.Marker(id)]));
        return null;
    }
}
