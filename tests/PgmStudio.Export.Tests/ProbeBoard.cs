using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Export.Tests;

/// <summary>
/// The small two-team boards the world tests build on, stated as the sketch and intent the world build reads:
/// a turned board whose team island is one mirrored group, and an intent naming red and blue with no goal.
/// A goal the test states for red gets its turned image for blue, as a board's own orbit would.
/// </summary>
internal static class ProbeBoard
{
    /// <summary>The symmetry every probe board is turned by.</summary>
    public const string Turn = "rot_180";

    /// <summary>A rectangle of ground covering blocks <paramref name="minX"/> to <paramref name="maxX"/> − 1 and
    /// <paramref name="minZ"/> to <paramref name="maxZ"/> − 1, standing <paramref name="height"/> high.</summary>
    public static SketchShape Land(string id, int minX, int minZ, int maxX, int maxZ, int height) => new()
    {
        Id = id, Type = "polygon", Operation = "add",
        Vertices = [[minX, minZ], [maxX, minZ], [maxX, maxZ], [minX, maxZ]],
        Height = height,
    };

    /// <summary>The sketch: the team island's shapes in one mirrored group, inside a frame reaching
    /// <paramref name="halfX"/> and <paramref name="halfZ"/> blocks from the centre.</summary>
    public static string Ground(int halfX, int halfZ, params SketchShape[] island) => Layout(halfX, halfZ, island).ToJson();

    /// <summary>The sketch <see cref="Ground"/> writes, for a test that adds to it before the build.</summary>
    public static SketchLayout Layout(int halfX, int halfZ, params SketchShape[] island) => new()
    {
        Setup = new SketchSetup
        {
            MirrorMode = Turn,
            Center = new SketchCenter { Cx = 0, Cz = 0 },
            Bbox = new SketchBbox { MinX = -halfX, MaxX = halfX, MinZ = -halfZ, MaxZ = halfZ },
        },
        Layers = [SketchLayer.Ground([.. island],
            island.Length == 0 ? [] : [new SketchGroup
            {
                Id = "team", Name = "Team island", Mirrors = true, ShapeIds = [.. island.Select(shape => shape.Id!)],
            }])],
    };

    /// <summary>Red and blue, an observer over the centre at <paramref name="observerY"/>, and nothing to
    /// play for yet.</summary>
    public static MapIntent TwoTeams(string name, int observerY = 24) => new()
    {
        Teams = [new TeamDef { Id = "red", Name = "Red", Color = "red" }, new TeamDef { Id = "blue", Name = "Blue", Color = "blue" }],
        Spawns = [],
        Wools = [],
        Observer = new ObserverIntent { Point = new Pt(0, observerY, 0), Yaw = 0 },
        Build = new BuildIntent(),
        Meta = new MetaIntent { Name = name, Authors = [], Contributors = [] },
    };

    /// <summary>The block a point's column turns onto under <see cref="Turn"/>.</summary>
    public static Pt Turned(Pt point)
    {
        var (x, z) = Symmetry.Cell((int)Math.Floor(point.X), (int)Math.Floor(point.Z), Turn, 0, 0, 1);
        return new Pt(x, point.Y, z);
    }

    /// <summary>Red's monument as stated and blue's on its turned column; an unnamed pair is named for its
    /// teams.</summary>
    public static List<DestroyableIntent> Monuments(DestroyableIntent red) =>
    [
        red with
        {
            Id = "destroyable-red", Owner = "red", Name = red.Name.Length > 0 ? red.Name : "Red Monument",
            Stamp = new StampId("destroyable", "destroyable-1", 0),
        },
        red with
        {
            Id = "destroyable-blue", Owner = "blue", Name = red.Name.Length > 0 ? red.Name : "Blue Monument",
            Anchor = Turned(red.Anchor), Stamp = new StampId("destroyable", "destroyable-1", 1),
        },
    ];

    /// <summary>Red's core as stated and blue's on its turned column.</summary>
    public static List<CoreIntent> Cores(CoreIntent red) =>
    [
        red with { Id = "core-red", Owner = "red", Stamp = new StampId("core", "core-1", 0) },
        red with
        {
            Id = "core-blue", Owner = "blue", Anchor = Turned(red.Anchor), Stamp = new StampId("core", "core-1", 1),
        },
    ];

    /// <summary>A mirrored CTW board in two heights: red's spawn room at the north west on ground
    /// <paramref name="spawnSurface"/> high, red's wool room at the south east on ground
    /// <paramref name="woolSurface"/> high, and a lane 20 high between them. The rooms sit apart on x, so
    /// neither image lands on the other's ground.</summary>
    public static (SketchLayout Layout, MapIntent Intent) Rooms(int spawnSurface, int woolSurface)
    {
        var layout = new SketchLayout
        {
            Setup = new SketchSetup
            {
                MirrorMode = "mirror_z",
                Center = new SketchCenter { Cx = 0, Cz = 0 },
                Bbox = new SketchBbox { MinX = -45, MaxX = 45, MinZ = -75, MaxZ = 75 },
            },
            Layers = [SketchLayer.Ground(
            [
                Land("spawn-ground", -40, -70, -10, -40, spawnSurface),
                Land("wool-ground", 10, 40, 40, 70, woolSurface),
                Land("lane", -40, -40, 40, 40, 20),
            ],
            [new SketchGroup { Id = "team", Name = "Team island", Mirrors = true, ShapeIds = ["spawn-ground", "wool-ground", "lane"] }])],
            Rooms = new Dictionary<string, RoomGround>
            {
                ["spawn-red"] = new() { Height = spawnSurface, Doors = ["south"] },
                ["spawn-blue"] = new() { Height = spawnSurface, Doors = ["north"] },
                ["wool-red-red"] = new() { Height = woolSurface, Doors = ["north"] },
                ["wool-blue-blue"] = new() { Height = woolSurface, Doors = ["south"] },
            },
        };
        var intent = TwoTeams("") with
        {
            Spawns =
            [
                new SpawnIntent
                {
                    Id = "spawn-red", Stamp = new StampId("spawn", "spawn-1", 0), Team = "red",
                    Point = new Pt(-37.5, spawnSurface, -67.5), Protection = [new PgmRectangle(-40, -70, -10, -40)],
                    Yaw = 0, Doors = [StatedDoor.Centred(Side.South)],
                },
                new SpawnIntent
                {
                    Id = "spawn-blue", Stamp = new StampId("spawn", "spawn-1", 1), Reflected = true, Team = "blue",
                    Point = new Pt(-37.5, spawnSurface, 67.5), Protection = [new PgmRectangle(-40, 40, -10, 70)],
                    Yaw = 180, Doors = [StatedDoor.Centred(Side.North)],
                },
            ],
            Wools =
            [
                new WoolIntent
                {
                    Id = "wool-red-red", Stamp = new StampId("wool", "wool-1", 0), Owner = "red", Color = "red",
                    Protection = [new PgmRectangle(10, 40, 40, 70)], Spawn = new Pt(12.5, woolSurface, 42.5),
                    Doors = [new StatedDoor("north", 25, 40)],
                },
                new WoolIntent
                {
                    Id = "wool-blue-blue", Stamp = new StampId("wool", "wool-1", 1), Reflected = true, Owner = "blue",
                    Color = "blue", Protection = [new PgmRectangle(10, -70, 40, -40)], Spawn = new Pt(12.5, woolSurface, -42.5),
                    Doors = [new StatedDoor("south", 25, -40)],
                },
            ],
        };
        return (layout, intent);
    }
}
