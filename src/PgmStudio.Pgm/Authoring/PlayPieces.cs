using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Authoring;

/// <summary>One play piece where the sketch draws it: its id, kind, colour, rectangle, and whether it moves only with another.</summary>
/// <param name="Id">The piece's id, which the piece route moves it by.</param>
/// <param name="Kind">What it is, a <see cref="ThingKinds"/> word.</param>
/// <param name="Color">The colour it is drawn in, or empty.</param>
/// <param name="Rect">Where it stands, in blocks.</param>
/// <param name="Carried">Whether it moves only with another, as an image or seated cube.</param>
/// <param name="Line">A wall's corners in order, on block corners; null for any other.</param>
/// <param name="Shape">A control point's pad (<see cref="ControlPointShapes"/>); null for every other piece.</param>
/// <param name="Ring">An area's or lane's corners in ring order; null for any other.</param>
public readonly record struct PlayPiece(
    string Id, string Kind, string Color, PgmRectangle Rect, bool Carried, int[][]? Line = null, string? Shape = null,
    int[][]? Ring = null);

/// <summary>
/// Every play piece of an intent as the sketch draws it, each at the rectangle the piece route reads it as
/// standing on, so a drag of the drawn rectangle is a move the route accepts.
/// </summary>
public static class PlayPieces
{
    /// <summary>The pieces of <paramref name="intent"/>, its symmetry's images included.</summary>
    public static IEnumerable<PlayPiece> Of(MapIntent intent)
    {
        var stored = new HashSet<string>(PlayIds.Stated(PlayIds.Assign(intent)), StringComparer.Ordinal);
        var expanded = PlayIds.Assign(SymmetryExpander.Expand(intent));
        string TeamColor(string team) => expanded.Teams?.FirstOrDefault(t => t.Id == team)?.Color ?? team;
        bool Carried(string id, StampId stamp) => !stored.Contains(id) || stamp.Image > 0;
        PlayPiece Piece(string id, string kind, string color, PgmRectangle rect, StampId stamp = default) =>
            new(id, kind, color, rect, Carried(id, stamp));

        foreach (var spawn in expanded.Spawns)
        {
            if (spawn.Protection.Count > 0)
            {
                yield return Piece(spawn.Id, ThingKinds.Spawn, TeamColor(spawn.Team), spawn.Protection[0], spawn.Stamp);
                yield return new PlayPiece(PlayIds.Marker(spawn.Id), ThingKinds.SpawnPoint, TeamColor(spawn.Team),
                                           Marker(spawn.Point), Carried(spawn.Id, spawn.Stamp));
            }
            for (var at = 0; at < spawn.Iron.Count; at++)
                yield return new PlayPiece($"{spawn.Id}-iron-{at + 1}", ThingKinds.IronCube, TeamColor(spawn.Team),
                                           Iron(RoomFrames.IronCorner(spawn.Iron[at].X), RoomFrames.IronCorner(spawn.Iron[at].Z)),
                                           true);
        }
        foreach (var wool in expanded.Wools ?? [])
            if (wool.Protection.Count > 0)
            {
                var color = wool.Color.Length > 0 ? wool.Color : TeamColor(wool.Owner);
                yield return Piece(wool.Id, ThingKinds.WoolRoom, color, wool.Protection[0], wool.Stamp);
                yield return new PlayPiece(PlayIds.Marker(wool.Id), ThingKinds.WoolSpawn, color, Marker(wool.Spawn),
                                           Carried(wool.Id, wool.Stamp));
            }
        foreach (var goal in expanded.Destroyables ?? [])
            yield return Piece(goal.Id, ThingKinds.Destroyable, TeamColor(goal.Owner), Destroyable(goal), goal.Stamp);
        foreach (var core in expanded.Cores ?? [])
            yield return Piece(core.Id, ThingKinds.Core, TeamColor(core.Owner), Core(core), core.Stamp);
        foreach (var point in expanded.ControlPoints ?? [])
            yield return Piece(point.Id, ThingKinds.ControlPoint, "", ControlPoint(point), point.Stamp) with { Shape = point.Shape };
        foreach (var area in expanded.Build?.Areas ?? [])
            yield return Piece(area.Id, ThingKinds.BuildArea, "", area.Bounds) with { Ring = area.Points };
        foreach (var lane in expanded.WaterLanes?.Rects ?? [])
            yield return Piece(lane.Id, ThingKinds.WaterLane, "", lane.Bounds) with { Ring = lane.Points };
        foreach (var cube in expanded.Structures?.IronCubes ?? [])
            yield return Piece(cube.Id, ThingKinds.IronCube, "", Iron(cube.MinX, cube.MinZ), cube.Stamp);
        foreach (var wall in expanded.Structures?.Walls ?? [])
            yield return Piece(wall.Id, ThingKinds.Wall, "", Wall(wall), wall.Stamp) with { Line = wall.Points };
        foreach (var chest in expanded.Structures?.Chests ?? [])
            yield return Piece(chest.Id, ThingKinds.Chest, "", Chest(chest), chest.Stamp);
        if (expanded.Observer is { } observer)
            yield return Piece(PlayIds.Observer, ThingKinds.Observer, "", Observer(observer));
    }

    /// <summary>A destroyable's footprint: its structure centred on the anchor, in whole blocks.</summary>
    public static PgmRectangle Destroyable(DestroyableIntent goal)
    {
        var (width, _, depth) = goal.Extent;
        return Centred(goal.Anchor, width, depth);
    }

    /// <summary>A core's footprint, the same way.</summary>
    public static PgmRectangle Core(CoreIntent core)
    {
        var (width, depth) = ObjectiveFootprint.Core(core.Size);
        return Centred(core.Anchor, width, depth);
    }

    /// <summary>A control point's pad: its size a side, centred on the block its anchor stands in, as the build lays
    /// it.</summary>
    public static PgmRectangle ControlPoint(ControlPointIntent point)
    {
        var (x, z) = ObjectiveFootprint.AnchorCell(point.Anchor.X, point.Anchor.Z);
        var (width, depth) = ObjectiveFootprint.ControlPoint(point.Size);
        return Centred(new Pt(x, 0, z), width, depth);
    }

    /// <summary>An iron cube's footprint from its min corner.</summary>
    public static PgmRectangle Iron(int minX, int minZ) => new(minX, minZ, minX + RoomFrames.IronSpan, minZ + RoomFrames.IronSpan);

    /// <summary>The rectangle a wall's columns span.</summary>
    public static PgmRectangle Wall(WallStructure wall)
    {
        var bounds = wall.Bounds();
        return new PgmRectangle(bounds.MinX, bounds.MinZ, bounds.MaxX, bounds.MaxZ);
    }

    /// <summary>The block a defence chest stands in.</summary>
    public static PgmRectangle Chest(ChestMarker chest) => new(chest.X, chest.Z, chest.X + 1, chest.Z + 1);

    /// <summary>A room's marker: the block-wide square centred on its point.</summary>
    public static PgmRectangle Marker(Pt point) => new(point.X - 0.5, point.Z - 0.5, point.X + 0.5, point.Z + 0.5);

    /// <summary>The block the observer stands in.</summary>
    public static PgmRectangle Observer(ObserverIntent observer) =>
        new(Math.Floor(observer.Point.X), Math.Floor(observer.Point.Z),
            Math.Floor(observer.Point.X) + 1, Math.Floor(observer.Point.Z) + 1);

    private static PgmRectangle Centred(Pt anchor, int width, int depth)
    {
        var footprint = ObjectiveFootprint.Centred(anchor.X, anchor.Z, width, depth);
        return new PgmRectangle(footprint.MinX, footprint.MinZ, footprint.MaxX, footprint.MaxZ);
    }
}
