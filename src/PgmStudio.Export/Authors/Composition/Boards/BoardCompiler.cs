using System.Globalization;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Writes the intent a composed board is played by: teams, rooms, build zones, redstone lines and walls, at every team's image.</summary>
internal static class BoardCompiler
{
    private static readonly TeamDef[] Teams =
        [.. new[] { "red", "blue", "yellow", "green" }.Select(color => new TeamDef { Id = color, Name = Wording.Capitalised(color), Color = color })];

    /// <summary>The intent of <paramref name="plan"/>, and the sides each of its rooms opens through by the room's id.</summary>
    public static (MapIntent Intent, IReadOnlyDictionary<string, IReadOnlyList<Side>> RoomDoors) Compile(ComposedBoard plan, ContactGraph board)
    {
        var spawns = Images(plan.Spawns, board).Select(at => Spawn(plan, board, at.Marker, at.Index, at.Image)).ToList();
        var dyes = 0;
        var wools = Images(plan.Wools, board).Select(at => Wool(plan, board, at.Marker, at.Index, at.Image,
            at.Index == 0 ? Teams[at.Image].Color : PieceDefaults.Dyes[dyes++ % PieceDefaults.Dyes.Length])).ToList();

        var structures = Structures(plan, board);
        var intent = PlayIds.Assign(new MapIntent
        {
            Symmetry = board.Fold,
            Teams = [.. Teams.Take(board.Fold.Order)],
            MaxPlayers = plan.MaxPlayers,
            Spawns = [.. spawns.Select(spawn => spawn.Room)],
            Wools = [.. wools.Select(wool => wool.Room)],
            Observer = new ObserverIntent { Height = new Height.Absolute(plan.Surface + 15) },
            Build = new BuildIntent { Areas = [.. Zones(plan, board).Select(zone => (PieceArea)(Rectangle)zone)], Holes = [] },
            Meta = new MetaIntent { Name = plan.Name },
            RedstoneLines = structures.RedstoneLines,
            IronCubes = structures.IronCubes,
            Walls = structures.Walls,
            Chests = structures.Chests,
        });
        var doors = intent.Spawns.Select(spawn => spawn.Id).Zip(spawns.Select(spawn => spawn.Doors))
            .Concat((intent.Wools ?? []).Select(wool => wool.Id).Zip(wools.Select(wool => wool.Doors)));
        return (intent, doors.ToDictionary(room => room.First, room => room.Second));
    }

    private static IEnumerable<(T Marker, int Index, int Image)> Images<T>(IReadOnlyList<T> markers, ContactGraph board) =>
        Enumerable.Range(0, board.Fold.Order).SelectMany(image => markers.Select((marker, index) => (marker, index, image)));

    private static (SpawnIntent Room, IReadOnlyList<Side> Doors) Spawn(ComposedBoard plan, ContactGraph board, SpawnMarker spawn, int index, int image)
    {
        var rect = board[spawn.RectId];
        var (dx, dz) = SpawnFacings.Direction(spawn.Facing);
        var doors = Turned(RoomDoors.ForSpawn(board.Openings(rect), spawn.Facing), board.Fold, image);
        var marker = Place(rect.Rect, spawn.At, plan.Surface).Image(board.Fold, image);
        return (new SpawnIntent
        {
            Team = Teams[image].Id,
            Stamp = Stamp(PieceKinds.Spawn, spawn.Id, index, image),
            Reflected = board.Fold.Reflects(image),
            X = marker.X, Z = marker.Z,
            Protection = [((Rectangle)rect.Rect).Image(board.Fold, image)],
            Turn = board.Fold.YawImage(Heading.YawTo(0, 0, dx, dz), image),
            Doors = [.. doors.Select(StatedDoor.Centred)],
        }, doors);
    }

    private static (WoolIntent Room, IReadOnlyList<Side> Doors) Wool(ComposedBoard plan, ContactGraph board, WoolMarker wool, int index, int image, string color)
    {
        var rect = board[wool.RectId];
        var openings = board.Openings(rect);
        var house = House(rect.Rect, openings.Select(opening => opening.Side));
        return (new WoolIntent
        {
            Owner = Teams[image].Id,
            Stamp = Stamp(PieceKinds.WoolRoom, wool.Id, index, image),
            Reflected = board.Fold.Reflects(image),
            Color = color,
            Protection = [((Rectangle)rect.Rect).Image(board.Fold, image)],
            House = RoomHouse.Over(house).Image(board.Fold, image),
            Doors = [.. openings.Select(opening => Door(rect.Rect, opening).Image(board.Fold, image))],
            Spawn = WoolSpawnIntent.At(Middle(house, plan.Surface).Image(board.Fold, image)),
        }, Turned(openings.Select(opening => opening.Side), board.Fold, image));
    }

    private static ColumnRect House(ColumnRect piece, IEnumerable<Side> doors) =>
        doors.Distinct().Aggregate(piece.Grown(-RoomFrames.DefaultGap), (house, door) => house.Grown(door, RoomFrames.DefaultGap - WoolRoomCriteria.LineRoomLeast));

    private static Pt Middle(ColumnRect house, int surface)
    {
        var (x, z) = SpawnPad.IsGridLine(house.CentreX) && SpawnPad.IsGridLine(house.CentreZ)
            ? (house.CentreX, house.CentreZ)
            : (Column.Holding(house.CentreX, house.CentreZ).Centre[0], Column.Holding(house.CentreX, house.CentreZ).Centre[1]);
        return new Pt(x, surface, z);
    }

    private static Pt Place(ColumnRect room, double[] at, int surface)
    {
        var (x, z) = new Frame(room.At(0)).ToMap(at[0], at[1]);
        return new Pt(x, surface, z);
    }

    private static IEnumerable<ColumnRect> Zones(ComposedBoard plan, ContactGraph board) =>
        plan.Zones.SelectMany(zone => board.Fold.Frames.Select(image => image.ToMap(zone.Rect.Scaled(plan.Cell)))).Distinct();

    private static StatedDoor Door(ColumnRect room, EdgeSpan opening)
    {
        var across = opening.Side.Positive() ? room.Across(opening.Side).Max : room.Across(opening.Side).Min;
        var along = (opening.Span.Min + opening.Span.Max) / 2.0;
        return opening.Side.AlongX() ? StatedDoor.At(opening.Side, along, across) : StatedDoor.At(opening.Side, across, along);
    }

    private static IReadOnlyList<Side> Turned(IEnumerable<Side> sides, Fold fold, int image) => [.. sides.Select(side => side.Turned(fold.Frames[image].Turn))];

    private static MapIntent Structures(ComposedBoard plan, ContactGraph board)
    {
        var structures = new MapIntent();
        var entrances = board.Rects.Where(rect => rect.Role == PieceRoles.WoolRoom)
            .SelectMany(room => board.Openings(room).Select(opening => RectLayout.Lay(room.Rect, opening.LocalTo(room.Rect), depth: 1, inside: 1)));
        foreach (var (entrance, index) in entrances.Select((entrance, index) => (entrance, index)))
            foreach (var (image, frame) in board.Fold.Frames.Index())
            {
                var row = frame.ToMap(entrance);
                structures.RedstoneLines.Add(new RedstoneLine(row.MinX, row.MinZ, row.LastX, row.LastZ, Stamp(PieceKinds.RedstoneLine, "", index, image)));
            }

        var placeOf = board.Rects.Select((rect, at) => (rect.Id, at)).ToDictionary(rect => rect.Id, rect => rect.at);
        var walls = plan.Walls.OrderBy(wall => Math.Min(placeOf[wall.A], placeOf[wall.B])).ThenBy(wall => Math.Max(placeOf[wall.A], placeOf[wall.B]));
        foreach (var (wall, index) in walls.Select((wall, index) => (wall, index)))
        {
            var outer = board[wall.A].Rect;
            var seam = ShapeRelation.Seam(outer, board[wall.B].Rect)!.Value;
            var (bar, chests) = ApproachWalls.OverSeam(
                RectLayout.Lay(outer, seam.LocalTo(outer), depth: 2, inside: 1), plan.Surface + RoomFrames.WallCourses - 1, seam.Side.Positive(),
                Stamp(PieceKinds.Wall, "", index, 0), chest => Stamp(PieceKinds.Chest, $"{index}-{chest}", 0, 0));
            for (var image = 0; image < board.Fold.Order; image++)
            {
                structures.Walls.Add(bar.Image(board.Fold, image));
                structures.Chests.AddRange(chests.Select(chest => chest.Image(board.Fold, image)));
            }
        }
        return structures;
    }

    private static PieceId Stamp(string kind, string id, int index, int image) =>
        new(kind, id.Length == 0 ? index.ToString(CultureInfo.InvariantCulture) : id, image);
}
