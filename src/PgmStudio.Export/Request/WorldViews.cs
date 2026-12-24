using PgmStudio.Build.Builder;
using PgmStudio.Minecraft.Palette;
using System.Globalization;
using System.Text.Json.Serialization;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>
/// One picture of a board from a player's eye, by name: the thing it looks at, and where the eye stands, how
/// high, and how far it tips down, where the view says. A view without <see cref="FromX"/> leaves the eye to
/// find its own place when the picture is drawn, which is <c>render/eye</c>'s <c>look</c>. A view that states
/// its <see cref="Yaw"/> is a camera stated whole — where it stands, how high, which way it turns and how far it
/// tips — and its look point is only where that camera's middle lands, kept to draw and list it by.
/// <see cref="Picture"/> marks the kept view the map's picture is drawn from.
/// </summary>
public sealed record WorldView(string Id, string Name, int LookX, int LookZ,
                               int? FromX = null, int? FromZ = null, double? Y = null, double? Pitch = null,
                               double? Yaw = null, bool Picture = false)
{
    /// <summary>The <c>render/eye</c> query words that draw this view.</summary>
    [JsonIgnore]
    public string Query =>
        (Yaw is { } yaw && FromX is { } standX && FromZ is { } standZ
            ? string.Create(CultureInfo.InvariantCulture, $"from={standX},{standZ}&yaw={yaw:0.#}")
            : string.Create(CultureInfo.InvariantCulture, $"look={LookX},{LookZ}")
              + (FromX is { } x && FromZ is { } z ? string.Create(CultureInfo.InvariantCulture, $"&from={x},{z}") : ""))
        + (Y is { } y ? string.Create(CultureInfo.InvariantCulture, $"&y={y:0.##}") : "")
        + (Pitch is { } pitch ? string.Create(CultureInfo.InvariantCulture, $"&pitch={pitch:0.#}") : "");
}

/// <summary>
/// The pictures of a built board worth looking at before anyone has asked for one: the board from above one
/// side, every team's spawn and the view a player gets on arriving there, every objective, and the first of
/// the buildings and boulders the dressing placed.
///
/// <para>Spawns and objectives are shown for every team, because each is a different team's first sight of
/// the board. A prop is shown at its first orbit image only: the others are the same thing turned.</para>
///
/// <para><b>A building is framed here, not by the eye.</b> The eye finds its own place for a small thing, but
/// what it reads as a thing's ground and top is the columns around it, and inside a building those are its
/// roof — and a wool room's marker floats above that. What is known here is the building's footprint, so the
/// eye is stood on the terrain outside it, far enough back that its width and height fit the frame, and
/// tipped to the middle of its body: the ground under it to the height its walls reach from that ground.</para>
///
/// <para><b>So is a goal</b>, from the box it was built in: the ground under it to the box's top. The goal's
/// sky marker hangs far over that box and is not part of it.</para>
/// </summary>
public static class WorldViews
{
    private const int HousesShown = 4, BouldersShown = 2, DownTheRoad = 24;

    /// <summary>The most air a building's own column holds between one block and the next — a doorway.</summary>
    private const int DoorwayGap = 3;

    /// <summary>How far past its footprint a building's roof may reach — where a sight meeting something is
    /// meeting the building itself.</summary>
    private const int RoofReach = 3;

    /// <summary>How much of the frame a framed building may fill across and down — the tangents of the eye's
    /// default half-angles, 35° across and about 21.5° down a 16:9 frame, with a margin.</summary>
    private const double AcrossFill = 0.56, DownFill = 0.3;

    /// <summary>How steeply the eye looks down on a thing, in degrees, where no stand on the ground sees it:
    /// from the ground first, then from ever higher in the air.</summary>
    private static readonly double?[] Lifts = [null, 25, 45, 65];

    /// <summary>How steeply, in degrees, an eye on the ground may look up at a thing: past it the stand is
    /// under a cliff the thing stands on, and the picture is of sky.</summary>
    private const double SteepestUp = 20;

    private static readonly Vec3 East = new(1, 0, 0);

    /// <summary>The views <paramref name="built"/> suggests, in the order a player meets the board: the whole
    /// of it, where they arrive, what they play for, and what stands on the way.</summary>
    public static IReadOnlyList<WorldView> Suggested(BuiltWorld built)
    {
        var (intent, standing) = (built.Intent, built.Standing);
        var views = new List<WorldView>();
        var middle = Middle(built.Surface);
        if (Overview(built.Surface) is { } overview) views.Add(overview);

        foreach (var (spawn, index) in intent.Spawns.Select((spawn, index) => (spawn, index)))
        {
            var team = TeamName(intent, spawn.Team);
            var name = $"{team} spawn";
            if (Room(spawn.House?.Bounds, standing.ProtectionOf(spawn)) is { } room)
            {
                var (centreX, centreZ) = room.Centre;
                views.Add(Framed($"spawn-{index}", name, built, room, (Heading.Direction(spawn.Yaw, 0) * 100).Moves(centreX, centreZ)));
            }
            else views.Add(At($"spawn-{index}", name, standing.PointOf(spawn)));
            views.Add(FromSpawn($"spawn-{index}-out", $"From the {team.ToLowerInvariant()} spawn", standing.PointOf(spawn), spawn.Yaw));
        }

        foreach (var (wool, index) in (intent.Wools ?? []).Select((wool, index) => (wool, index)))
        {
            var colour = wool.Color.Length > 0 ? wool.Color.Replace('_', ' ') : TeamName(intent, wool.Owner).ToLowerInvariant();
            var name = $"The {colour} wool";
            views.Add(Room(wool.House?.Bounds, standing.ProtectionOf(wool)) is { } room
                ? Framed($"wool-{index}", name, built, room, middle)
                : At($"wool-{index}", name, standing.PointOf(wool)));
        }
        foreach (var (goal, index) in (intent.Destroyables ?? []).Select((goal, index) => (goal, index)))
            views.Add(Goal($"destroyable-{index}", goal.Name.Length > 0 ? goal.Name : $"{TeamName(intent, goal.Owner)} monument",
                           built, standing.BoxOf(goal), goal.Anchor, middle));
        foreach (var (core, index) in (intent.Cores ?? []).Select((core, index) => (core, index)))
            views.Add(Goal($"core-{index}", core.Name.Length > 0 ? core.Name : $"{TeamName(intent, core.Owner)} core",
                           built, standing.BoxOf(core), core.Anchor, middle));
        foreach (var (point, index) in (intent.ControlPoints ?? []).Select((point, index) => (point, index)))
            views.Add(Goal($"point-{index}", point.Name.Length > 0 ? point.Name : "Control point",
                           built, standing.PadOf(point), point.Anchor, middle));

        var placements = built.Dressing.Placements.Where(placed => placed.Piece.Image == 0 && placed.Cells.Count > 0).ToList();
        foreach (var (house, index) in placements.Where(placed => placed.Piece.Kind == PieceKinds.House).Take(HousesShown).Select((claim, index) => (claim, index)))
            views.Add(Framed($"house-{index}", $"House {index + 1}", built, ColumnRect.Around(house.Cells), middle));
        foreach (var (boulder, index) in placements.Where(placed => placed.Piece.Kind == PieceKinds.Boulder).Take(BouldersShown).Select((claim, index) => (claim, index)))
            views.Add(Over($"boulder-{index}", $"Boulder {index + 1}", boulder.Cells));
        return views;
    }

    /// <summary>A goal framed on the box it was built in, or left to the eye where the build resolved
    /// none.</summary>
    private static WorldView Goal(string id, string name, BuiltWorld built, BlockCuboid? box, Pt anchor, (double X, double Z) toward) =>
        box is { } volume ? Framed(id, name, built, volume.Footprint, toward, volume.LastY)
                         : At(id, name, anchor);

    /// <summary>
    /// A building over <paramref name="room"/> seen whole from the side facing <paramref name="toward"/>, or
    /// from the nearest side to it where the eye has terrain to stand on and nothing between it and the
    /// building. The eye stands back until the footprint across the view and the body's height both fit, and
    /// comes closer where that is what clears the way, and never stands so far below it that it looks up more
    /// steeply than <see cref="SteepestUp"/>. Where no stand on the ground is clear the eye rises
    /// into the air over the same places (<see cref="Lifts"/>), and where none of those is either it is left
    /// to find its own place, as it does for a small thing. <paramref name="stated"/> is the thing's top where
    /// its box states one, in place of the height its columns reach from the ground.
    /// </summary>
    private static WorldView Framed(string id, string name, BuiltWorld built, ColumnRect room, (double X, double Z) toward,
                                    int? stated = null)
    {
        var (lookX, lookZ) = room.Centre;
        var cells = room.Cells().ToList();
        var grounds = cells.Where(built.Surface.ContainsKey).Select(cell => built.Surface[cell]).Order().ToList();
        if (grounds.Count == 0) return new WorldView(id, name, lookX, lookZ);
        var ground = grounds[grounds.Count / 2];
        var top = stated ?? cells.Max(cell => Rise(built.World, cell.X, cell.Z, ground));
        var aim = room.Box(ground + 1, top).Middle();

        var centre = Middle(room);
        var pastEast = toward == centre ? 0 : Heading.Wrap(Heading.YawTo(centre.X, centre.Z, toward.X, toward.Z) + 90);
        foreach (var lift in Lifts)
        foreach (var turn in (int[])[0, 1, -1, 2, -2, 3, -3, 4])
        {
            var away = East.Turned((pastEast + turn * 45) / 360);
            var back = Math.Max(((Rectangle)room).HalfAcross(away) / AcrossFill, (top - ground + 1) / 2.0 / DownFill);
            foreach (var closer in (double[])[1, 0.75, 0.5])
            {
                var distance = ((Rectangle)room).HalfAlong(away) + Math.Max(6, back * closer);
                var stand = (away * distance).Moves(centre.X, centre.Z);
                var from = new Column((int)Math.Round(stand.X), (int)Math.Round(stand.Z));
                var standing = built.Surface.TryGetValue(from, out var underfoot);
                double eye;
                if (lift is { } degrees)
                {
                    eye = aim.Y + Heading.Drop(degrees, distance);
                    if (standing && eye < underfoot + 1 + Sight.EyeHeight) continue;
                }
                else if (standing) eye = underfoot + 1 + Sight.EyeHeight;
                else continue;
                var pitch = Heading.PitchTo(0, eye, 0, distance, aim.Y, 0);
                if (pitch < -SteepestUp) continue;
                if (!Clear(built.World, from.At(eye), aim, room)) continue;
                return new WorldView(id, name, lookX, lookZ, from.X, from.Z, Math.Round(eye, 2), Math.Round(pitch, 1));
            }
        }
        return new WorldView(id, name, lookX, lookZ);
    }

    private static bool Clear(VoxelWorld world, Vec3 eye, Vec3 at, ColumnRect room)
    {
        var way = at - eye;
        var roof = room.Grown(RoofReach);
        var steps = (int)(way.Length * 4);
        for (var i = 0; i < steps; i++)
        {
            var place = eye + way * ((double)i / steps);
            var (x, y, z) = Column.BlockHolding(place.X, place.Y, place.Z);
            if (roof.Contains(x, z)) return true;
            if (BlockRead.Of(world, x, y, z) is { IsAir: false } block && !SeenThrough.Contains(block.Id)) return false;
        }
        return true;
    }

    private static readonly HashSet<int> SeenThrough =
    [
        Blocks.TallGrass, Blocks.DeadBush, Blocks.Dandelion, Blocks.Flower, Blocks.BrownMushroom, Blocks.RedMushroom,
        Blocks.SnowLayer, Blocks.Vine, Blocks.DoublePlant,
    ];

    /// <summary>The view a board's picture — the <c>map.png</c> a server shows it by — is drawn from: the kept
    /// view marked as it, else the whole board seen from above its long side.</summary>
    public static WorldView? PictureOf(BuiltWorld built, IEnumerable<WorldView> kept) =>
        kept.FirstOrDefault(view => view.Picture) ?? Overview(built.Surface);

    private static WorldView? Overview(IReadOnlyDictionary<Column, int> surface)
    {
        if (surface.Count == 0) return null;
        var bounds = ColumnRect.Around(surface.Keys);
        var (x, z) = MiddleColumn(bounds);
        var back = (int)Math.Ceiling(0.45 * (bounds.LongSide - 1)) + 8;
        var off = bounds.Grown(back);
        var (fromX, fromZ) = bounds.Width >= bounds.Depth ? (x, off.LastZ) : (off.LastX, z);
        return new WorldView("overview", "The whole board", x, z, fromX, fromZ, surface.Values.Max() + 0.6 * back);
    }

    /// <summary>The id of every board's own straight-down view.</summary>
    public const string StraightDownId = "above";

    /// <summary>
    /// Every board's own view, kept by default rather than suggested: the whole board seen straight down,
    /// north at the top: the eye over the board's middle, high enough that
    /// its width fits across a 16:9 frame at the default field of view and its depth fits down it. From there
    /// almost nothing is hidden, so a mark drawn on it reads like a mark on a map while the picture is still the
    /// board as it is built.
    ///
    /// <para>The eye stands one block south of the middle and looks at it, which is what turns it to face north;
    /// tipped straight down, the block of offset is lost in the frame.</para>
    /// </summary>
    public static WorldView? StraightDown(BuiltWorld built)
    {
        var surface = built.Surface;
        if (surface.Count == 0) return null;
        var bounds = ColumnRect.Around(surface.Keys);
        var middle = MiddleColumn(bounds);
        var from = middle.Toward(Side.South);
        var over = Math.Max(bounds.Width / 2.0 / AboveAcross, bounds.Depth / 2.0 / AboveDown) + 4;
        var height = Math.Min(surface.Values.Max() + over, HighestEye);
        return new WorldView(StraightDownId, "Straight down", middle.X, middle.Z, from.X, from.Z, Math.Round(height, 1), 90);
    }

    /// <summary>The tangents of a 70° eye's half-angles across and down a 16:9 frame.</summary>
    private const double AboveAcross = 0.7002, AboveDown = 0.3939;

    /// <summary>The highest an eye may stand: the top of the world.</summary>
    private const double HighestEye = 320;

    private static (double X, double Z) Middle(IReadOnlyDictionary<Column, int> surface) =>
        surface.Count == 0 ? (0, 0) : Middle(ColumnRect.Around(surface.Keys));

    private static (double X, double Z) Middle(ColumnRect bounds) => ((Rectangle)bounds).Shifted(-0.5, -0.5).Centre;

    private static Column MiddleColumn(ColumnRect bounds)
    {
        var (x, z) = Middle(bounds);
        return new((int)x, (int)z);
    }

    private static WorldView At(string id, string name, Pt anchor)
    {
        var (x, z) = Column.Holding(anchor.X, anchor.Z);
        return new(id, name, x, z);
    }

    private static WorldView Over(string id, string name, IReadOnlyList<Column> cells) =>
        new(id, name, (int)Math.Round(cells.Average(cell => cell.X)), (int)Math.Round(cells.Average(cell => cell.Z)));

    private static string TeamName(MapIntent intent, string team) =>
        intent.Teams?.FirstOrDefault(def => def.Id == team) is { Name.Length: > 0 } def ? def.Name : team;

    private static ColumnRect? Room(Rectangle? house, IReadOnlyList<RegionRing> protection) =>
        (house ?? protection.Bounds()) is { } bounds ? RegionSpan.Blocks(bounds) : null;

    /// <summary>How high a column stands joined to <paramref name="ground"/>: the highest block reached from it
    /// upward without crossing more than <see cref="DoorwayGap"/> blocks of air. A wall reaches its eaves; a room's
    /// inside stops at its floor; and a marker floating over the roof is never reached.</summary>
    private static int Rise(VoxelWorld world, int x, int z, int ground)
    {
        var top = ground;
        while (Cover.FreeOver(world, x, top, z) is { Count: <= DoorwayGap, Until: { } next }) top = next.At.Y;
        return top;
    }

    private static WorldView FromSpawn(string id, string name, Pt point, double yaw)
    {
        var ahead = (Heading.Direction(yaw, 0) * DownTheRoad).Moves(point.X, point.Z);
        var (look, from) = (Column.Holding(ahead.X, ahead.Z), Column.Holding(point.X, point.Z));
        return new WorldView(id, name, look.X, look.Z, from.X, from.Z,
            Math.Round(point.Y + Sight.EyeHeight, 2), Pitch: 0, Yaw: Heading.Wrap(yaw));
    }
}
