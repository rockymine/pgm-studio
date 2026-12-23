using System.Globalization;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Composition;

/// <summary>Writes the intent a composed board is played by: teams, rooms, build zones, redstone lines and walls, at every team's image.</summary>
internal static class BoardCompiler
{
    private static readonly TeamDef[] Teams =
        [.. new[] { "red", "blue", "yellow", "green" }.Select(color => new TeamDef { Id = color, Name = char.ToUpperInvariant(color[0]) + color[1..], Color = color })];

    /// <summary>The intent of <paramref name="plan"/>, and the sides each of its rooms opens through by the room's id.</summary>
    public static (MapIntent Intent, IReadOnlyDictionary<string, IReadOnlyList<Side>> RoomDoors) Compile(ComposedBoard plan, ContactGraph board)
    {
        var spawns = Images(plan.Spawns, board).Select(at => Spawn(plan, board, at.Marker, at.Index, at.Image)).ToList();
        var dyes = 0;
        var wools = Images(plan.Wools, board).Select(at => Wool(plan, board, at.Marker, at.Index, at.Image,
            at.Index == 0 ? Teams[at.Image].Color : PieceDefaults.Dyes[dyes++ % PieceDefaults.Dyes.Length])).ToList();

        var intent = PlayIds.Assign(new MapIntent
        {
            Symmetry = board.Fold,
            Teams = [.. Teams.Take(board.Fold.Order)],
            MaxPlayers = plan.MaxPlayers,
            Spawns = [.. spawns.Select(spawn => spawn.Room)],
            Wools = [.. wools.Select(wool => wool.Room)],
            Observer = new ObserverIntent { Point = new Pt(0, plan.Surface + 15, 0), Yaw = 0 },
            Build = new BuildIntent { Areas = [.. Zones(plan, board.Fold).Select(zone => (PieceArea)Area(zone))], Holes = [] },
            Meta = new MetaIntent { Name = plan.Name },
            Structures = Structures(plan, board) is { IsEmpty: false } structures ? structures : null,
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
        var (x, z) = BoardMarkers.Block(rect.Rect, spawn.At);
        var (dx, dz) = SpawnFacings.Direction(spawn.Facing);
        var doors = Turned(RoomDoors.ForSpawn(board.Openings(rect), spawn.Facing), board.Fold, image);
        var point = board.Fold.Point(x, z, image);
        return (new SpawnIntent
        {
            Team = Teams[image].Id,
            Stamp = Stamp(PieceKinds.Spawn, spawn.Id, index, image),
            Reflected = board.Fold.Reflects(image),
            Point = new Pt(point.X, plan.Surface, point.Z),
            Protection = [Area(board.Fold.Image(rect.Rect, image))],
            Yaw = Yaw(point, board.Fold.Point(x + dx, z + dz, image)),
            Doors = [.. doors.Select(StatedDoor.Centred)],
        }, doors);
    }

    private static (WoolIntent Room, IReadOnlyList<Side> Doors) Wool(ComposedBoard plan, ContactGraph board, WoolMarker wool, int index, int image, string color)
    {
        var rect = board[wool.RectId];
        var openings = board.Openings(rect);
        var (x, z) = BoardMarkers.Block(rect.Rect, wool.At);
        var point = board.Fold.Point(x, z, image);
        return (new WoolIntent
        {
            Owner = Teams[image].Id,
            Stamp = Stamp(PieceKinds.WoolRoom, wool.Id, index, image),
            Reflected = board.Fold.Reflects(image),
            Color = color,
            Protection = [Area(board.Fold.Image(rect.Rect, image))],
            Doors = [.. openings.Select(opening => Door(rect.Rect, opening, board.Fold, image))],
            Spawn = new Pt(point.X, plan.Surface, point.Z),
        }, Turned(openings.Select(opening => opening.Side), board.Fold, image));
    }

    private static IEnumerable<ColumnRect> Zones(ComposedBoard plan, Fold fold) =>
        plan.Zones.SelectMany(zone => Enumerable.Range(0, fold.Order).Select(image => fold.Image(zone.Rect.Scaled(plan.Cell), image))).Distinct();

    private static StatedDoor Door(ColumnRect room, EdgeSpan opening, Fold fold, int image)
    {
        var across = opening.Side.Positive() ? room.Across(opening.Side).Max : room.Across(opening.Side).Min;
        var along = (opening.Span.Min + opening.Span.Max) / 2.0;
        var (x, z) = opening.Side.AlongX() ? fold.Point(along, across, image) : fold.Point(across, along, image);
        return StatedDoor.At(opening.Side.Turned(fold.ImageTurn(image)), x, z);
    }

    private static IReadOnlyList<Side> Turned(IEnumerable<Side> sides, Fold fold, int image) => [.. sides.Select(side => side.Turned(fold.ImageTurn(image)))];

    private static StructureIntent Structures(ComposedBoard plan, ContactGraph board)
    {
        var structures = new StructureIntent();
        var entrances = board.Rects.Where(rect => rect.Role == PieceRoles.WoolRoom)
            .SelectMany(room => board.Openings(room).Select(opening => RectLayout.Lay(room.Rect, opening.LocalTo(room.Rect), depth: 1, inside: 1)));
        foreach (var (entrance, index) in entrances.Select((entrance, index) => (entrance, index)))
            for (var image = 0; image < board.Fold.Order; image++)
            {
                var row = board.Fold.Image(entrance, image);
                structures.RedstoneLines.Add(new RedstoneLine(row.MinX, row.MinZ, row.LastX, row.LastZ, Stamp(PieceKinds.RedstoneLine, "", index, image)));
            }

        var placeOf = board.Rects.Select((rect, at) => (rect.Id, at)).ToDictionary(rect => rect.Id, rect => rect.at);
        var walls = plan.Walls.OrderBy(wall => Math.Min(placeOf[wall.A], placeOf[wall.B])).ThenBy(wall => Math.Max(placeOf[wall.A], placeOf[wall.B]));
        foreach (var (wall, index) in walls.Select((wall, index) => (wall, index)))
        {
            var outer = board[wall.A].Rect;
            var seam = ShapeRelation.SharedEdge(outer, board[wall.B].Rect)!.Value;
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

    private static Rectangle Area(ColumnRect rect) => new(rect.MinX, rect.MinZ, rect.MaxX, rect.MaxZ);

    private static PieceId Stamp(string kind, string id, int index, int image) =>
        new(kind, id.Length == 0 ? index.ToString(CultureInfo.InvariantCulture) : id, image);

    private static double Yaw((double X, double Z) from, (double X, double Z) to)
    {
        var yaw = Math.Round(Math.Atan2(from.X - to.X, to.Z - from.Z) * 180 / Math.PI);
        return ((yaw % 360) + 360) % 360;
    }
}
