using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Intent;

namespace PgmStudio.Pgm.Authoring;

/// <summary>Moves, resizes or turns one play piece of an intent by its id, and every orbit image of it with it.</summary>
public static class PlayPieceMove
{
    /// <summary>Moves a piece, or the named part of a room, onto <paramref name="placed"/>, and its images with it.</summary>
    public static PieceEdit Apply(
        MapIntent intent, string id, string? part, Rectangle placed, bool alone = false,
        int wing = 0)
    {
        var building = part == StructuralRoles.Building;
        var symmetry = intent.Symmetry ?? Fold.None;
        if (PlayIds.RoomOfMarker(id) is { } room && Marker(intent, room, part, placed, symmetry, alone) is { } marked)
            return marked;
        if (intent.Spawns.FindIndex(spawn => spawn.Id == id) is var spawnAt and >= 0)
        {
            var spawn = intent.Spawns[spawnAt];
            if (RoomCarry(part, StructuralRoles.Spawn, spawn.Protection, WingOf(spawn.Raised(), wing), placed, symmetry, out var carried, out var resized)
                is { } stopped) return (null, stopped);
            var spawns = Images(intent.Spawns, spawnAt, entry => entry.Stamp, symmetry, alone, (entry, step) =>
            {
                var carry = carried(entry.Protection, step);
                return building ? entry with { House = carry.Of(entry.Raised()), Doors = carry.Of(entry.Doors) } : carry.Of(entry);
            });
            var changed = Carried(intent.Spawns, spawns);
            return resized
                ? Checked(intent with { Spawns = spawns }, changed.Select(entry => (entry.Id, entry.Protection, entry.House, entry.Point)))
                : Checked(intent with { Spawns = spawns }, changed.Select(entry => (entry.Id, entry.Protection, entry.House?.Bounds)));
        }

        var wools = intent.Wools ?? [];
        if (wools.FindIndex(wool => wool.Id == id) is var woolAt and >= 0)
        {
            var wool = wools[woolAt];
            if (RoomCarry(part, StructuralRoles.WoolRoom, wool.Protection, WingOf(wool.Raised(), wing), placed, symmetry, out var carried, out var resized)
                is { } stopped) return (null, stopped);
            var moved = Images(wools, woolAt, entry => entry.Stamp, symmetry, alone, (entry, step) =>
            {
                var carry = carried(entry.Protection, step);
                return building ? entry with { House = carry.Of(entry.Raised()), Doors = carry.Of(entry.Doors) } : carry.Of(entry);
            });
            var changed = Carried(wools, moved);
            return resized
                ? Checked(intent with { Wools = moved }, changed.Select(entry => (entry.Id, entry.Protection, entry.House, entry.Spawn)))
                : Checked(intent with { Wools = moved }, changed.Select(entry => (entry.Id, entry.Protection, entry.House?.Bounds)));
        }

        var destroyables = intent.Destroyables ?? [];
        if (destroyables.FindIndex(goal => goal.Id == id) is var goalAt and >= 0)
        {
            if (BlockStep(part, PlayPieces.Destroyable(destroyables[goalAt]), placed, out var step) is { } stopped) return (null, stopped);
            var moved = Orbit(destroyables, goalAt, entry => entry.Stamp, symmetry, alone, step,
                (entry, by) => entry with { Anchor = entry.Anchor + by, Box = null });
            return (intent with { Destroyables = moved }, Findings.None);
        }

        var cores = intent.Cores ?? [];
        if (cores.FindIndex(core => core.Id == id) is var coreAt and >= 0)
        {
            if (BlockStep(part, PlayPieces.Core(cores[coreAt]), placed, out var step) is { } stopped) return (null, stopped);
            var moved = Orbit(cores, coreAt, entry => entry.Stamp, symmetry, alone, step,
                (entry, by) => entry with { Anchor = entry.Anchor + by, Box = null });
            return (intent with { Cores = moved }, Findings.None);
        }

        var points = intent.ControlPoints ?? [];
        if (points.FindIndex(point => point.Id == id) is var pointAt and >= 0)
        {
            if (Unpartable(part, null) is { } unpartable) return (null, unpartable);
            if (OffGrid(placed) is { } offGrid) return (null, offGrid);
            var pad = RegionSpan.Blocks(placed);
            var size = points[pointAt].Size;
            if (!SameSpan(PlayPieces.ControlPoint(points[pointAt]), placed))
            {
                size = pad.LongSide;
                if (size < ObjectiveDefaults.MinControlPointSize || size > ObjectiveDefaults.MaxControlPointSize)
                    return Refuse(RequestRules.Unreadable, "placed",
                        $"a control point is {ObjectiveDefaults.MinControlPointSize} to {ObjectiveDefaults.MaxControlPointSize} blocks across, and the request's `placed` is {size}", id);
            }
            var (fromX, fromZ) = ObjectiveFootprint.AnchorCell(points[pointAt].Anchor);
            var (toX, toZ) = pad.Middle(size, size).Centre;
            var moved = Orbit(points, pointAt, entry => entry.Stamp, symmetry, alone, new Vec3(toX, 0, toZ) - new Vec3(fromX, 0, fromZ),
                (entry, by) => entry with { Anchor = entry.Anchor + by, Size = size });
            return (intent with { ControlPoints = moved }, Findings.None);
        }

        if (intent.Build is { } build && build.Areas.FindIndex(area => area.Id == id) is var areaAt and >= 0)
        {
            if (Unpartable(part, null) is { } unpartable) return (null, unpartable);
            if (AreaCarry(build.Areas[areaAt].Bounds, placed, symmetry, out var carried) is { } stopped) return (null, stopped);
            return (intent with { Build = build with { Areas = AreaImages(build.Areas, areaAt, symmetry, alone, carried) } }, Findings.None);
        }

        if (intent.WaterLanes is { } lanes && lanes.Rects.FindIndex(lane => lane.Id == id) is var laneAt and >= 0)
        {
            if (Unpartable(part, null) is { } unpartable) return (null, unpartable);
            if (AreaCarry(lanes.Rects[laneAt].Bounds, placed, symmetry, out var carried) is { } stopped) return (null, stopped);
            return (intent with { WaterLanes = lanes with { Rects = AreaImages(lanes.Rects, laneAt, symmetry, alone, carried) } }, Findings.None);
        }

        if (intent.Structures is { } structures)
        {
            if (structures.IronCubes.FindIndex(cube => cube.Id == id) is var cubeAt and >= 0)
            {
                var cube = structures.IronCubes[cubeAt];
                if (BlockStep(part, PlayPieces.Iron(cube.MinX, cube.MinZ), placed, out var step) is { } stopped) return (null, stopped);
                var moved = Orbit(structures.IronCubes, cubeAt, entry => entry.Stamp, symmetry, alone, step,
                    (entry, by) => Moved(entry.MinX, entry.MinZ, by) is var (x, z) ? entry with { MinX = x, MinZ = z } : entry);
                return (intent with { Structures = structures with { IronCubes = moved } }, Findings.None);
            }

            if (structures.Walls.FindIndex(wall => wall.Id == id) is var wallAt and >= 0)
            {
                if (BlockStep(part, PlayPieces.Wall(structures.Walls[wallAt]), placed, out var step) is { } stopped) return (null, stopped);
                var moved = Orbit(structures.Walls, wallAt, entry => entry.Stamp, symmetry, alone, step,
                    (entry, by) => entry with { Points = [.. entry.Points.Select(point => Moved(point[0], point[1], by) is var (x, z) ? new[] { x, z } : point)] });
                return (intent with { Structures = structures with { Walls = moved } }, Findings.None);
            }

            if (structures.Chests.FindIndex(chest => chest.Id == id) is var chestAt and >= 0)
            {
                if (BlockStep(part, PlayPieces.Chest(structures.Chests[chestAt]), placed, out var step) is { } stopped) return (null, stopped);
                var moved = Orbit(structures.Chests, chestAt, entry => entry.Stamp, symmetry, alone, step,
                    (entry, by) => Moved(entry.X, entry.Z, by) is var (x, z) ? entry with { X = x, Z = z } : entry);
                return (intent with { Structures = structures with { Chests = moved } }, Findings.None);
            }
        }

        if (id == PlayIds.Observer && intent.Observer is { } observer)
        {
            if (BlockStep(part, PlayPieces.Observer(observer), placed, out var step) is { } stopped) return (null, stopped);
            var holders = observer.SignHolders?.Select(holder => holder with { Point = holder.Point + step }).ToList();
            return (intent with { Observer = observer with { Point = observer.Point + step, SignHolders = holders } }, Findings.None);
        }

        return Refuse(RequestRules.NoSuchSubject, "id", $"the map has no play piece with the id '{id}'", id);
    }

    private static PieceEdit? Marker(
        MapIntent intent, string room, string? part, Rectangle placed, Fold symmetry, bool alone)
    {
        if (intent.Spawns.FindIndex(spawn => spawn.Id == room) is var spawnAt and >= 0)
        {
            if (BlockStep(part, PlayPieces.Marker(intent.Spawns[spawnAt].Point), placed, out var step) is { } stopped) return (null, stopped);
            var spawns = Orbit(intent.Spawns, spawnAt, entry => entry.Stamp, symmetry, alone, step,
                (entry, by) => entry with { Point = entry.Point + by });
            return Seated(intent with { Spawns = spawns }, Carried(intent.Spawns, spawns)
                .Select(entry => (entry.Id, entry.Point, entry.Protection, entry.House?.Room)));
        }

        var wools = intent.Wools ?? [];
        if (wools.FindIndex(wool => wool.Id == room) is var woolAt and >= 0)
        {
            if (BlockStep(part, PlayPieces.Marker(wools[woolAt].Spawn), placed, out var step) is { } stopped) return (null, stopped);
            var moved = Orbit(wools, woolAt, entry => entry.Stamp, symmetry, alone, step,
                (entry, by) => entry with { Spawn = entry.Spawn + by });
            return Seated(intent with { Wools = moved }, Carried(wools, moved)
                .Select(entry => (entry.Id, entry.Spawn, entry.Protection, entry.House?.Room)));
        }
        return null;
    }

    private static PieceEdit Seated(
        MapIntent intent, IEnumerable<(string Id, Pt Point, List<RegionRing> Protection, Rectangle? Footprint)> rooms)
    {
        foreach (var (id, point, protection, footprint) in rooms)
        {
            Rectangle? bound = footprint ?? (protection.Count == 1 ? protection[0].Bounds : null);
            if (bound is { } inside && !inside.Contains(PlayPieces.Marker(point)))
                return (null, Findings.Of(new Finding(RequestRules.Unreadable,
                    $"the marker of '{id}' would stand outside its {(footprint is null ? "region" : "building")}",
                    Field: "placed", Subjects: [PlayIds.Marker(id)])));
        }
        return (intent, Findings.None);
    }

    /// <summary>Turns the room <paramref name="id"/>, or its building alone, quarters clockwise seen from above, and its images.</summary>
    public static PieceEdit Turn(
        MapIntent intent, string id, string? part, int quarters, bool alone = false)
    {
        var building = part == StructuralRoles.Building;
        var symmetry = intent.Symmetry ?? Fold.None;
        if (intent.Spawns.FindIndex(spawn => spawn.Id == id) is var spawnAt and >= 0)
        {
            if ((Unpartable(part, StructuralRoles.Spawn) ?? Unturnable(intent.Spawns[spawnAt].Protection,
                    intent.Spawns[spawnAt].Raised()?.Bounds, building)) is { } stopped) return (null, stopped);
            var spawns = Images(intent.Spawns, spawnAt, entry => entry.Stamp, symmetry, alone,
                (entry, step) => TurnSpawn(entry, building, Handed(quarters, symmetry, step)));
            return Checked(intent with { Spawns = spawns }, Carried(intent.Spawns, spawns)
                .Select(entry => (entry.Id, entry.Protection, entry.House?.Bounds)));
        }

        var wools = intent.Wools ?? [];
        if (wools.FindIndex(wool => wool.Id == id) is var woolAt and >= 0)
        {
            if ((Unpartable(part, StructuralRoles.WoolRoom) ?? Unturnable(wools[woolAt].Protection,
                    wools[woolAt].Raised()?.Bounds, building)) is { } stopped) return (null, stopped);
            var turned = Images(wools, woolAt, entry => entry.Stamp, symmetry, alone,
                (entry, step) => TurnWool(entry, building, Handed(quarters, symmetry, step)));
            return Checked(intent with { Wools = turned }, Carried(wools, turned)
                .Select(entry => (entry.Id, entry.Protection, entry.House?.Bounds)));
        }

        if (intent.Build is { } build && build.Areas.FindIndex(area => area.Id == id) is var areaAt and >= 0)
        {
            if (Unpartable(part, null) is { } unpartable) return (null, unpartable);
            return (intent with { Build = build with { Areas = TurnAreas(build.Areas, areaAt, quarters, symmetry, alone) } },
                    Findings.None);
        }

        if (intent.WaterLanes is { } lanes && lanes.Rects.FindIndex(lane => lane.Id == id) is var laneAt and >= 0)
        {
            if (Unpartable(part, null) is { } unpartable) return (null, unpartable);
            return (intent with { WaterLanes = lanes with { Rects = TurnAreas(lanes.Rects, laneAt, quarters, symmetry, alone) } },
                    Findings.None);
        }

        if ((intent.Destroyables ?? []).Any(goal => goal.Id == id) || (intent.Cores ?? []).Any(core => core.Id == id)
            || (intent.ControlPoints ?? []).Any(point => point.Id == id))
            return Refuse(RequestRules.Unreadable, "turn", $"'{id}' is an objective, which states no facing to turn");
        if (PlayIds.RoomOfMarker(id) is { } room
            && (intent.Spawns.Any(spawn => spawn.Id == room) || (intent.Wools ?? []).Any(wool => wool.Id == room)))
            return Refuse(RequestRules.Unreadable, "turn", $"'{id}' is a room's marker, which turns with its room");
        if (intent.Structures is { } chested
            && chested.Chests.FindIndex(chest => chest.Id == id) is var chestAt and >= 0)
        {
            if (Unpartable(part, null) is { } unpartable) return (null, unpartable);
            var chests = Images(chested.Chests, chestAt, entry => entry.Stamp, symmetry, alone, (entry, step) =>
                entry with { Facing = TurnedEdge(entry.Facing, Handed(quarters, symmetry, step)) });
            return (intent with { Structures = chested with { Chests = chests } }, Findings.None);
        }
        if (intent.Structures is { } structures
            && (structures.IronCubes.Any(cube => cube.Id == id) || structures.Walls.Any(wall => wall.Id == id))
            || id == PlayIds.Observer && intent.Observer is not null)
            return Refuse(RequestRules.Unreadable, "turn", $"'{id}' is not a room or an area, which are what turns");
        return Refuse(RequestRules.NoSuchSubject, "id", $"the map has no play piece with the id '{id}'", id);
    }

    private static List<T> Orbit<T>(
        List<T> pieces, int at, Func<T, PieceId> stampOf, Fold symmetry, bool alone, Vec3 step, Func<T, Vec3, T> move) =>
        Images(pieces, at, stampOf, symmetry, alone, (piece, image) => move(piece, StepOn(step, symmetry, image)));

    private static Vec3 StepOn(Vec3 step, Fold symmetry, int image) =>
        image == 0 ? step : step.Turned(symmetry, image) is var turned ? new Vec3(Math.Round(turned.X), 0, Math.Round(turned.Z)) : step;

    /// <summary>The list with <paramref name="change"/> applied to the piece at <paramref name="at"/> (step 0)
    /// and, unless <paramref name="alone"/>, to every other image of its unit, given the symmetry step from the
    /// named image to it.</summary>
    internal static List<T> Images<T>(
        List<T> pieces, int at, Func<T, PieceId> stampOf, Fold symmetry, bool alone, Func<T, int, T> change)
    {
        var changed = new List<T>(pieces) { [at] = change(pieces[at], 0) };
        var stamp = stampOf(pieces[at]);
        if (alone || string.IsNullOrEmpty(stamp.Kind)) return changed;

        var order = symmetry.Order;
        for (var index = 0; index < pieces.Count; index++)
        {
            var image = stampOf(pieces[index]);
            if (index == at || image.Identity != stamp.Identity || image.Image == stamp.Image) continue;
            if (image.Image >= order || stamp.Image >= order) continue;
            changed[index] = change(pieces[index], ((image.Image - stamp.Image) % order + order) % order);
        }
        return changed;
    }

    /// <summary>The areas with the one at <paramref name="at"/> turned a quarter at a time about its middle, and
    /// its images turned the same way under a rotation and the other way under a reflection.</summary>
    private static List<PieceArea> TurnAreas(
        List<PieceArea> areas, int at, int quarters, Fold symmetry, bool alone) =>
        AreaImages(areas, at, symmetry, alone, (area, step) =>
        {
            var carry = PieceCarry.Quarters(area.Bounds, Handed(quarters, symmetry, step));
            return area.Mapped(carry.Corner);
        });

    /// <summary>The list with <paramref name="change"/> applied to the area at <paramref name="at"/> (step 0)
    /// and, unless <paramref name="alone"/>, to each area whose bounds are its image under a step of the
    /// symmetry, read before any of them changed.</summary>
    internal static List<PieceArea> AreaImages(
        List<PieceArea> areas, int at, Fold symmetry, bool alone, Func<PieceArea, int, PieceArea> change)
    {
        var changed = new List<PieceArea>(areas) { [at] = change(areas[at], 0) };
        if (alone) return changed;
        var named = areas[at];
        for (var step = 1; step < symmetry.Order; step++)
        {
            var carried = named.Image(symmetry, step);
            var image = areas.FindIndex(area => area.SameGround(carried));
            if (image >= 0 && image != at) changed[image] = change(areas[image], step);
        }
        return changed;
    }

    /// <summary>Turns the facing of the spawn <paramref name="id"/> and the door that opens that way, quarters clockwise.</summary>
    public static PieceEdit Face(
        MapIntent intent, string id, int quarters, bool alone = false)
    {
        var symmetry = intent.Symmetry ?? Fold.None;
        if (intent.Spawns.FindIndex(spawn => spawn.Id == id) is not (var spawnAt and >= 0))
            return Refuse(RequestRules.NoSuchSubject, "id", $"the map has no spawn with the id '{id}'", id);
        var spawns = Images(intent.Spawns, spawnAt, entry => entry.Stamp, symmetry, alone, (entry, step) =>
        {
            var handed = Handed(quarters, symmetry, step);
            var carry = PieceCarry.Quarters(entry.Protection.Count > 0 ? entry.Protection[0].Bounds : new Rectangle(0, 0, 1, 1), handed);
            return entry with { Doors = carry.Of(entry.Doors), Yaw = TurnedYaw(entry.Yaw, handed) };
        });
        return (intent with { Spawns = spawns }, Findings.None);
    }

    /// <summary>An edge word turned <paramref name="quarters"/> quarter turns clockwise seen from above.</summary>
    private static string TurnedEdge(string word, int quarters) =>
        SideWords.OfWord(word)?.Turned(Turns.Quarters(quarters)).Word() ?? word;

    private static double TurnedYaw(double yaw, int quarters) => Heading.FullTurn(yaw + 90 * quarters);

    private static int Handed(int quarters, Fold symmetry, int step) => symmetry.Reflects(step) ? -quarters : quarters;

    private static SpawnIntent TurnSpawn(SpawnIntent spawn, bool building, int quarters)
    {
        var carry = PieceCarry.Quarters(TurnedAbout(spawn.Protection, spawn.Raised(), building), quarters);
        return building && spawn.Raised() is { } house
            ? spawn with { House = carry.Of(house), Doors = carry.Of(spawn.Doors) }
            : carry.Of(spawn) with { Yaw = TurnedYaw(spawn.Yaw, quarters) };
    }

    private static WoolIntent TurnWool(WoolIntent wool, bool building, int quarters)
    {
        var carry = PieceCarry.Quarters(TurnedAbout(wool.Protection, wool.Raised(), building), quarters);
        return building && wool.Raised() is { } house ? wool with { House = carry.Of(house), Doors = carry.Of(wool.Doors) } : carry.Of(wool);
    }

    private static Rectangle TurnedAbout(List<RegionRing> protection, RoomHouse? house, bool building) =>
        building && house?.Bounds is { } walls ? walls : protection[0].Bounds;

    private static Findings? Unturnable(IReadOnlyList<RegionRing> protection, Rectangle? footprint, bool building)
    {
        if (protection.Count != 1)
            return Findings.Of(new Finding(RequestRules.Unreadable,
                $"the room's `protection` has {protection.Count} rings, not 1", Field: "protection"));
        if (building && footprint is null)
            return Findings.Of(new Finding(RequestRules.Unreadable, "the room states no `house`", Field: "part"));
        return null;
    }

    /// <summary>The entries the move replaced — every other entry is the same object it was.</summary>
    private static IEnumerable<T> Carried<T>(List<T> was, List<T> moved) where T : class =>
        moved.Where((entry, index) => !ReferenceEquals(entry, was[index]));

    private static Findings? OffGrid(Rectangle placed) =>
        placed != placed.Rounded()
            ? Findings.Of(new Finding(RequestRules.Unreadable,
                "the placed rectangle is off the block grid, and a piece is resized by whole blocks", Field: "placed"))
            : placed.IsEmpty
                ? Findings.Of(new Finding(RequestRules.Unreadable, "the placed rectangle has no area", Field: "placed"))
                : null;

    private static Findings? RoomCarry(
        string? part, string region, List<RegionRing> protection, Rectangle? wing, Rectangle placed, Fold symmetry,
        out Func<List<RegionRing>, int, PieceCarry> carried, out bool resized)
    {
        var building = part == StructuralRoles.Building;
        (carried, resized) = ((_, _) => PieceCarry.By(default), false);
        if (Unpartable(part, region) is { } unpartable) return unpartable;
        if (Stopped(protection, wing, building, placed) is { } stopped) return stopped;
        var standing = building ? wing!.Value : protection[0].Bounds;
        resized = !building && !SameSpan(standing, placed);
        if (resized && OffGrid(placed) is { } offGrid) return offGrid;
        carried = resized
            ? (rings, image) => PieceCarry.Onto(rings[0].Bounds, placed.Image(symmetry, image).Rounded())
            : (_, image) => PieceCarry.By(StepOn(Step(standing, placed), symmetry, image));
        return null;
    }

    private static Findings? AreaCarry(
        Rectangle standing, Rectangle placed, Fold symmetry, out Func<PieceArea, int, PieceArea> carried)
    {
        carried = (area, image) => area.Mapped(PieceCarry.By(Step(standing, placed).Turned(symmetry, image)).Corner);
        if (SameSpan(standing, placed)) return null;
        carried = (area, image) => area.Mapped(PieceCarry.Onto(area.Bounds, placed.Image(symmetry, image).Rounded()).Corner);
        return OffGrid(placed);
    }

    private static PieceEdit Checked(
        MapIntent intent, IEnumerable<(string Id, List<RegionRing> Protection, RoomHouse? House, Pt Marker)> rooms)
    {
        foreach (var (id, _, house, marker) in rooms)
        {
            if (house is null) continue;
            if (house.Rects().Any(wing => RegionSpan.Blocks(wing).ShortSide < RoomFrames.LeastWing))
                return (null, Findings.Of(new Finding(RequestRules.Unreadable,
                    $"a wing of the house of '{id}' would be less than {RoomFrames.LeastWing} blocks across and have no inside",
                    Field: "placed", Subjects: [id])));
            if (house.Room is { } room && Column.Holding(marker.X, marker.Z) is var standing
                && !RegionSpan.Contains(room, new Column(standing.X, standing.Z)))
                return (null, Findings.Of(new Finding(RequestRules.Unreadable,
                    $"the marker of '{id}' would stand outside its room's wing", Field: "placed",
                    Subjects: [PlayIds.Marker(id)])));
        }
        return Checked(intent, rooms.Select(room => (room.Id, room.Protection, room.House?.Bounds)));
    }

    private static Findings? Stopped(IReadOnlyList<RegionRing> protection, Rectangle? footprint, bool building, Rectangle placed)
    {
        if (protection.Count == 0)
            return Findings.Of(new Finding(RequestRules.Unreadable,
                "the room's `protection` has no region", Field: "protection"));
        // A region drawn as a union of several has no single rectangle a drag could mean, and moving the
        // first alone would tear the union apart.
        if (protection.Count > 1)
            return Findings.Of(new Finding(RequestRules.Unreadable,
                $"the room's `protection` has {protection.Count} rings, more than 1", Field: "protection"));

        if (!building) return null;

        if (footprint is not { } standing)
            return Findings.Of(new Finding(RequestRules.Unreadable, "the room states no `house`", Field: "part"));
        return SameSpan(standing, placed) ? null : Resized(standing, placed);
    }

    private static PieceEdit Checked(
        MapIntent intent, IEnumerable<(string Id, List<RegionRing> Protection, Rectangle? Footprint)> rooms)
    {
        foreach (var (id, protection, footprint) in rooms)
            if (footprint is { } house && protection.Count == 1 && !protection[0].Bounds.Contains(house))
                return (null, Findings.Of(new Finding(RoomFrameRules.FootprintOffPiece,
                    $"the building of '{id}' would reach outside the region of its room", Field: "part",
                    Subjects: [id])));
        return (intent, Findings.None);
    }

    /// <summary>A part the piece does not have: a room takes its own region word or <c>building</c>, and an
    /// objective, whose one rectangle is its structure, takes none. Absent is always the piece itself.</summary>
    private static Findings? Unpartable(string? part, string? region)
    {
        if (string.IsNullOrEmpty(part) || part == region || (region is not null && part == StructuralRoles.Building))
            return null;
        var takes = region is null ? "no `part`" : $"'{region}' or '{StructuralRoles.Building}'";
        return Findings.Of(new Finding(RequestRules.Unreadable,
            $"the request's `part` is '{part}', and the piece takes {takes}", Field: "part"));
    }

    private static Findings? BlockStep(string? part, Rectangle standing, Rectangle placed, out Vec3 step)
    {
        step = Step(standing, placed);
        if (Unpartable(part, null) is { } unpartable) return unpartable;
        if (!SameSpan(standing, placed)) return Resized(standing, placed);
        return double.IsInteger(step.X) && double.IsInteger(step.Z) ? null : Findings.Of(new Finding(RequestRules.Unreadable,
            "the placed rectangle is off the block grid, and the piece moves by whole blocks", Field: "placed"));
    }

    private static bool SameSpan(Rectangle standing, Rectangle placed) =>
        (standing.Width, standing.Depth) == (placed.Width, placed.Depth);

    private static Findings Resized(Rectangle was, Rectangle placed) =>
        Findings.Of(new Finding(RequestRules.Unreadable,
            $"the request's `placed` is {IntentCheck.Spoken(placed)} blocks, not the {IntentCheck.Spoken(was)} blocks of the rectangle it replaces",
            Field: "placed"));

    private static Vec3 Step(Rectangle was, Rectangle placed) => new Vec3(placed.MinX, 0, placed.MinZ) - new Vec3(was.MinX, 0, was.MinZ);

    private static Column Moved(int x, int z, Vec3 step) => new Column(x, z).Shifted((int)step.X, (int)step.Z);

    private static Rectangle? WingOf(RoomHouse? house, int index) =>
        house is not null && index >= 0 && index < house.Wings.Count ? RoomHouse.RectOf(house.Wings[index]) : null;

    private static PieceEdit Refuse(
        string rule, string field, string message, string? subject = null) =>
        (null, Findings.Of(new Finding(rule, message, Field: field, Subjects: subject is null ? null : [subject])));
}
