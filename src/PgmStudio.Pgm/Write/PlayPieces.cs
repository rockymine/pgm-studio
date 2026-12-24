using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Intent;

namespace PgmStudio.Pgm.Authoring;

/// <summary>One play piece where the sketch draws it: its id, kind, colour and ground.</summary>
/// <param name="Id">The piece's id, which the piece route moves it by.</param>
/// <param name="Kind">What it is, a <see cref="PieceKinds"/> word.</param>
/// <param name="Color">The colour it is drawn in, or empty.</param>
/// <param name="Rect">Where it stands, in blocks.</param>
/// <param name="Carried">Whether it moves only with another, as an image or seated cube.</param>
/// <param name="Line">A wall's corners in order, on block corners; null for any other.</param>
/// <param name="Shape">A control point's pad (<see cref="ControlPointShapes"/>); null for every other piece.</param>
/// <param name="Ring">The corners of an area, lane or room, or null.</param>
public readonly record struct PlayPiece(
    string Id, string Kind, string Color, Rectangle Rect, bool Carried, int[][]? Line = null, string? Shape = null,
    int[][]? Ring = null)
{
    /// <summary>Whether it stands on <paramref name="column"/>.</summary>
    public bool Holds(Column column) => Ring is { } ring ? new RegionRing(ring).Columns().Contains(column) : RegionSpan.HoldsBlock(Rect, column.X, column.Z);
}

/// <summary>
/// Every play piece of an intent as the sketch draws it, each at the rectangle the piece route reads it as
/// standing on, so a drag of the drawn rectangle is a move the route accepts.
/// </summary>
public static class PlayPieces
{
    /// <summary>The id of every piece of <paramref name="intent"/>.</summary>
    public static IReadOnlySet<string> Ids(MapIntent intent) => Of(intent).Select(piece => piece.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>The pieces of <paramref name="intent"/>, its symmetry's images included.</summary>
    public static IEnumerable<PlayPiece> Of(MapIntent intent)
    {
        var stored = new HashSet<string>(PlayIds.Stated(PlayIds.Assign(intent)), StringComparer.Ordinal);
        var expanded = PlayIds.Assign(SymmetryExpander.Expand(intent));
        string TeamColor(string team) => expanded.Teams?.FirstOrDefault(t => t.Id == team)?.Color ?? team;
        bool Carried(string id, PieceId stamp) => !stored.Contains(id) || stamp.Image > 0;
        PlayPiece Piece(string id, string kind, string color, Rectangle rect, PieceId stamp = default) =>
            new(id, kind, color, rect, Carried(id, stamp));

        foreach (var spawn in expanded.Spawns)
        {
            if (spawn.Protection.Count > 0)
            {
                yield return Piece(spawn.Id, PieceKinds.Spawn, TeamColor(spawn.Team), spawn.Protection[0].Bounds, spawn.Stamp) with { Ring = spawn.Protection[0].Points };
                yield return new PlayPiece(PlayIds.Marker(spawn.Id), PieceKinds.SpawnPoint, TeamColor(spawn.Team),
                                           Marker(spawn.Point), Carried(spawn.Id, spawn.Stamp));
            }
            for (var at = 0; at < spawn.Iron.Count; at++)
                yield return new PlayPiece($"{spawn.Id}-iron-{at + 1}", PieceKinds.IronCube, TeamColor(spawn.Team),
                                           RoomFrames.IronCube(spawn.Iron[at].X, spawn.Iron[at].Z),
                                           true);
        }
        foreach (var wool in expanded.Wools ?? [])
            if (wool.Protection.Count > 0)
            {
                var color = wool.Color.Length > 0 ? wool.Color : TeamColor(wool.Owner);
                yield return Piece(wool.Id, PieceKinds.WoolRoom, color, wool.Protection[0].Bounds, wool.Stamp) with { Ring = wool.Protection[0].Points };
                yield return new PlayPiece(PlayIds.Marker(wool.Id), PieceKinds.WoolSpawn, color, Marker(wool.Spawn),
                                           Carried(wool.Id, wool.Stamp));
            }
        foreach (var goal in expanded.Destroyables ?? [])
            yield return Piece(goal.Id, PieceKinds.Destroyable, TeamColor(goal.Owner), Destroyable(goal), goal.Stamp);
        foreach (var core in expanded.Cores ?? [])
            yield return Piece(core.Id, PieceKinds.Core, TeamColor(core.Owner), Core(core), core.Stamp);
        foreach (var point in expanded.ControlPoints ?? [])
            yield return Piece(point.Id, PieceKinds.ControlPoint, "", ControlPoint(point), point.Stamp) with { Shape = point.Shape };
        foreach (var area in expanded.Build?.Areas ?? [])
            yield return Piece(area.Id, PieceKinds.BuildArea, "", area.Bounds) with { Ring = area.Points };
        foreach (var lane in expanded.WaterLanes?.Rects ?? [])
            yield return Piece(lane.Id, PieceKinds.WaterLane, "", lane.Bounds) with { Ring = lane.Points };
        foreach (var cube in expanded.Structures?.IronCubes ?? [])
            yield return Piece(cube.Id, PieceKinds.IronCube, "", Iron(cube.MinX, cube.MinZ), cube.Stamp);
        foreach (var wall in expanded.Structures?.Walls ?? [])
            yield return Piece(wall.Id, PieceKinds.Wall, "", Wall(wall), wall.Stamp) with { Line = wall.Points };
        foreach (var chest in expanded.Structures?.Chests ?? [])
            yield return Piece(chest.Id, PieceKinds.Chest, "", Chest(chest), chest.Stamp);
        if (expanded.Observer is { } observer)
            yield return Piece(PlayIds.Observer, PieceKinds.Observer, "", Observer(observer));
    }

    /// <summary>A destroyable's footprint: its structure centred on the anchor, in whole blocks.</summary>
    public static Rectangle Destroyable(DestroyableIntent goal)
    {
        var (width, _, depth) = goal.Extent;
        return ObjectiveFootprint.Centred(goal.Anchor.X, goal.Anchor.Z, width, depth);
    }

    /// <summary>A core's footprint, the same way.</summary>
    public static Rectangle Core(CoreIntent core)
    {
        var (width, depth) = ObjectiveFootprint.Core(core.Size);
        return ObjectiveFootprint.Centred(core.Anchor.X, core.Anchor.Z, width, depth);
    }

    /// <summary>A control point's pad, its size a side, centred on the block its anchor stands in.</summary>
    public static Rectangle ControlPoint(ControlPointIntent point) =>
        ObjectiveFootprint.Anchored(point.Anchor, ObjectiveFootprint.ControlPoint(point.Size));

    /// <summary>An iron cube's footprint from its min corner.</summary>
    public static Rectangle Iron(int minX, int minZ) => ColumnRect.FromSize(minX, minZ, RoomFrames.IronSpan, RoomFrames.IronSpan);

    /// <summary>The rectangle a wall's columns span.</summary>
    public static Rectangle Wall(WallStructure wall) => wall.Bounds();

    /// <summary>The block a defence chest stands in.</summary>
    public static Rectangle Chest(ChestMarker chest) => ColumnRect.FromSize(chest.X, chest.Z, 1, 1);

    /// <summary>A room's marker: the block-wide square centred on its point.</summary>
    public static Rectangle Marker(Pt point) => new Rectangle(point.X, point.Z, point.X, point.Z).Grown(0.5);

    /// <summary>The block the observer stands in.</summary>
    public static Rectangle Observer(ObserverIntent observer) =>
        ObjectiveFootprint.Centred(observer.Point.X, observer.Point.Z, 1, 1);
}
