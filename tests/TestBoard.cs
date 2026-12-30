using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.World;

namespace PgmStudio.Tests;

/// <summary>
/// A board stated the way the sketch tool states one: block rectangles of ground on the ground layer, in one
/// group the symmetry copies, and an intent in which the first team's spawn, wools and goals are authored and
/// <see cref="SymmetryExpander"/> fills every other team's. Red and blue play a two-image symmetry, red,
/// blue, green and yellow a quarter turn, and red alone a board with no symmetry.
/// </summary>
internal sealed class TestBoard
{
    private readonly Fold symmetry;
    private readonly List<SketchShape> island = [];
    private readonly List<SketchShape> shared = [];
    private MapIntent intent;

    /// <summary>A board turned or mirrored by <paramref name="mirror"/>, about the origin where no centre is stated.</summary>
    public TestBoard(string mirror = "rot_180", string name = "Test Board", int observerY = 24, double centreX = 0, double centreZ = 0)
    {
        symmetry = new Fold(FoldModes.Asked(mirror), centreX, centreZ);
        var teams = symmetry.Order switch
        {
            4 => new[] { "red", "blue", "green", "yellow" },
            2 => ["red", "blue"],
            _ => ["red"],
        };
        intent = new MapIntent
        {
            Teams = [.. teams.Select(team => new TeamDef { Id = team, Name = char.ToUpperInvariant(team[0]) + team[1..], Color = team })],
            Symmetry = symmetry,
            Spawns = [],
            Wools = [],
            Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(observerY), Turn = 0 },
            Build = new BuildIntent(),
            Meta = new MetaIntent { Name = name, Authors = [], Contributors = [] },
        };
    }

    /// <summary>Ground over blocks <paramref name="minX"/> to <paramref name="maxX"/> − 1 and
    /// <paramref name="minZ"/> to <paramref name="maxZ"/> − 1, standing <paramref name="height"/> high. Team
    /// ground is copied onto every image; ground on the centre (<paramref name="mirrored"/> false) is drawn once.</summary>
    public TestBoard Land(int minX, int minZ, int maxX, int maxZ, int height, bool mirrored = true)
    {
        var shapes = mirrored ? island : shared;
        shapes.Add(new SketchShape
        {
            Id = $"{(mirrored ? "land" : "centre")}-{shapes.Count + 1}", Type = "polygon", Operation = "add",
            Vertices = [[minX, minZ], [maxX, minZ], [maxX, maxZ], [minX, maxZ]],
            Height = height,
        });
        return this;
    }

    /// <summary>Red's spawn at <paramref name="at"/> in the room <paramref name="room"/>, with a door on each of
    /// <paramref name="doors"/>; the room's floor stands at the spawn's height.</summary>
    public TestBoard Spawn(Rectangle room, Pt at, double yaw, params Side[] doors)
    {
        intent = intent with
        {
            Spawns = [.. intent.Spawns, new SpawnIntent
            {
                Team = "red", X = at.X, Z = at.Z, Height = new PgmStudio.World.Height.Absolute((int)at.Y), Protection = [room], Turn = yaw,
                Doors = [.. doors.Select(StatedDoor.Centred)],
            }],
        };
        return this;
    }

    /// <summary>A red wool of red's at <paramref name="at"/> in the room <paramref name="room"/>, with a door on
    /// each of <paramref name="doors"/>.</summary>
    public TestBoard Wool(Rectangle room, Pt at, params Side[] doors) => Wool(room, at, "red", doors);

    /// <summary>A wool of red's in <paramref name="color"/>, as <see cref="Wool(Rectangle, Pt, Side[])"/>.</summary>
    public TestBoard Wool(Rectangle room, Pt at, string color, params Side[] doors)
    {
        intent = intent with
        {
            Wools = [.. intent.Wools ?? [], new WoolIntent
            {
                Owner = "red", Color = color, Protection = [room], Spawn = WoolSpawnIntent.At(at),
                Doors = [.. doors.Select(StatedDoor.Centred)],
            }],
        };
        return this;
    }

    /// <summary>Red's monument, stated as given with red as its owner.</summary>
    public TestBoard Monument(DestroyableIntent red)
    {
        intent = intent with { Destroyables = [.. intent.Destroyables ?? [], red with { Owner = "red", Recipe = red.Recipe ?? ObjectiveDefaults.Recipe }] };
        return this;
    }

    /// <summary>A core's recipe: an obsidian box round <paramref name="lava"/> blocks of lava.</summary>
    public static GoalRecipe Cored(int lava, int courses, bool open = false)
    {
        int side = lava + 2, height = courses + (open ? 1 : 2), low = -((side - 1) / 2);
        var rows = from y in Enumerable.Range(0, height) from z in Enumerable.Range(low, side) from x in Enumerable.Range(low, side)
                   let held = x > low && x < low + side - 1 && z > low && z < low + side - 1 && y > 0 && (open || y < height - 1)
                   select new[] { x, y, z, held ? 11 : 49, 0 };
        return new GoalRecipe([new StatedPart("casing", [.. rows])]);
    }

    /// <summary>Red's core, stated as given with red as its owner.</summary>
    public TestBoard Core(CoreIntent red)
    {
        intent = intent with { Cores = [.. intent.Cores ?? [], red with { Owner = "red", Recipe = red.Recipe ?? ObjectiveDefaults.CoreRecipe }] };
        return this;
    }

    /// <summary>A build zone over <paramref name="area"/>, copied onto every image.</summary>
    public TestBoard Build(Rectangle area)
    {
        intent = intent with
        {
            Build = intent.Build! with { Areas = [.. intent.Build!.Areas, area] },
        };
        return this;
    }

    /// <summary>Any other change to the authored intent, made before the symmetry fills the other teams.</summary>
    public TestBoard With(Func<MapIntent, MapIntent> change)
    {
        intent = change(intent);
        return this;
    }

    /// <summary>The sketch the board draws.</summary>
    public SketchLayout Layout()
    {
        List<SketchGroup> groups = [];
        if (island.Count > 0)
            groups.Add(new SketchGroup { Id = "team", Name = "Team island", Mirrors = true, ShapeIds = [.. island.Select(shape => shape.Id!)] });
        if (shared.Count > 0)
            groups.Add(new SketchGroup { Id = "centre", Name = "Centre", Mirrors = false, ShapeIds = [.. shared.Select(shape => shape.Id!)] });
        var reach = island.Concat(shared).SelectMany(shape => shape.Vertices!).SelectMany(vertex => vertex)
            .Select(Math.Abs).DefaultIfEmpty(5).Max();
        return new SketchLayout
        {
            Symmetry = symmetry,
            Setup = new SketchSetup
            {
                Bbox = new SketchBbox { MinX = -reach - 5, MaxX = reach + 5, MinZ = -reach - 5, MaxZ = reach + 5 },
            },
            Layers = [SketchLayer.Ground([.. island, .. shared], groups)],
            Rooms = Rooms(Intent()),
        };
    }

    // Each room's floor stands at the height of the marker in it, with the doors the room states.
    private static Dictionary<string, RoomGround>? Rooms(MapIntent stated)
    {
        var rooms = stated.Spawns.Select(spawn => (spawn.Id, spawn.Point.Y, spawn.Doors))
            .Concat((stated.Wools ?? []).Select(wool => (wool.Id, wool.Spawn.Point.Y, wool.Doors)))
            .ToDictionary(room => room.Id, room => new RoomGround
            {
                Height = room.Y, Doors = room.Doors.Count > 0 ? [.. room.Doors.Select(door => door.Edge)] : null,
            });
        return rooms.Count > 0 ? rooms : null;
    }

    /// <summary>The intent the board states: every team's spawn, wools and goals, with ids. The symmetry fills
    /// only a team that states no goal, so each of red's goals is filled on its own and a team may own several.</summary>
    public MapIntent Intent()
    {
        var destroyables = (intent.Destroyables ?? [])
            .Select((goal, index) => goal with { Stamp = new PieceId("destroyable", $"{index}", 0) })
            .SelectMany(goal => SymmetryExpander.Expand(intent with { Destroyables = [goal] }).Destroyables!)
            .ToList();
        var cores = (intent.Cores ?? [])
            .Select((core, index) => core with { Stamp = new PieceId("core", $"{index}", 0) })
            .SelectMany(core => SymmetryExpander.Expand(intent with { Cores = [core] }).Cores!)
            .ToList();
        return PlayIds.Assign(SymmetryExpander.Expand(intent) with
        {
            Destroyables = destroyables.Count > 0 ? destroyables : null,
            Cores = cores.Count > 0 ? cores : null,
        });
    }
}
