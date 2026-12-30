using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

internal static class PlacedReadings
{
    internal static IEnumerable<Reading>? Walked(Space space, Subject subject, Other? against, int broken) =>
        At(space, subject) is { } from && Ways.Shortest(space, from, against!.Word, against.Whose == Whose.Own) is { } way
            ? [new(Value: way.Cost.Distance, Where: from.Blocks, Against: way.To.Subject, Says: $"{way.Cost.Distance} blocks walked to {way.To.Subject.Stated}")]
            : null;

    internal static IEnumerable<Reading>? Steepness(Space space, Subject subject, Other? against, int broken)
    {
        if (At(space, subject) is not { } to || Ways.Steepest(space, to, against!.Word) is not var (from, climb)) return null;
        return
        [
            new(Value: climb.Degrees, Where: to.Blocks, Against: from.Subject,
                InTheWay: [(climb.From.X, climb.From.Y - 1, climb.From.Z), (climb.To.X, climb.To.Y - 1, climb.To.Z)],
                Says: $"the careful walk from {from.Subject.Stated} climbs {climb.Degrees} degrees from {climb.From.X},{climb.From.Y},{climb.From.Z} "
                    + $"to {climb.To.X},{climb.To.Y},{climb.To.Z}"),
        ];
    }

    internal static IEnumerable<Reading>? Behind(Space space, Subject subject, Other? against, int broken)
    {
        if (At(space, subject) is not { } goal
            || TeamLands.Of(space, against!.Word).FirstOrDefault(land => string.Equals(land.Team, goal.Team, StringComparison.OrdinalIgnoreCase)) is not { } land) return null;
        var centres = goal.Blocks.Select(block => new Column(block.X, block.Z).Centre).ToList();
        var (x, z) = (centres.Average(centre => centre[0]), centres.Average(centre => centre[1]));
        if (land.Shared.Contains(Column.Holding(x, z)))
            return [new(false, Where: goal.Blocks, Says: "on land both teams stand on, between the teams")];
        var (share, length) = (land.Share(x, z), land.Back - land.Front);
        return
        [
            new(Value: share, Where: goal.Blocks, Says: share < 0
                ? $"{-share * length:0} blocks in front of its team's land, between the teams"
                : $"{share * length:0} blocks back from its front, {share:P0} of its team's land of {length:0} blocks"),
        ];
    }

    internal static IEnumerable<Reading>? ToOtherStart(Space space, Subject start, Other? against, int broken) =>
        At(space, start) is { } own && Distance.ToNearestStart(space, start) is var (distance, other)
            ? [new(Value: distance, Where: own.Blocks, Against: other, Says: $"the nearest other start is {distance:0.#} blocks off")]
            : null;

    internal static IEnumerable<Reading>? ToLine(Space space, Subject subject, Other? against, int broken)
    {
        if (At(space, subject) is not { } goal || Ways.ToLine(space, subject.OnePiece(), against!.Word) is not { } nearest) return null;
        return [new(Value: nearest, Where: goal.Blocks, Says: $"the nearest line of {against.Word} is {nearest} blocks off")];
    }

    internal static IEnumerable<Reading>? FromDoors(Space space, Subject room, Other? against, int broken)
    {
        if (space.Ground is not { } ground) return null;
        var found = space.Once($"columns {against!.Word}", () => Subject.Columns(space.Record, against.Word, against.Word));
        var doors = RoomFloor.Doors(space.Record, room).Select(entry => entry.Door).Distinct().ToList();
        if (doors.Count == 0) return null;
        var far = doors.Where(door => ((Column)door.Cell).NearestWithin(broken - 1, cell => found.Contains(cell)) is null).ToList();
        if (far.Count == 0) return [];
        double? nearest = found.Count == 0 ? null : far.Max(door => found.Min(cell => ((Column)door.Cell).StepsTo(cell)));
        return
        [
            new(nearest is not null, nearest, Where: [.. far.Select(door => (door.X, door.Y - 1, door.Z))],
                Says: nearest is null ? $"the map has no {against.Word}" : $"{nearest} blocks from a door to the nearest {against.Word}"),
        ];
    }

    internal static IEnumerable<Reading>? FromLineEnds(Space space, Subject road, Other? against, int broken)
    {
        if (EndsOfLine.Of(space, road, against!) is not { Count: > 0 } ends) return null;
        var far = ends.Where(end => end.Gap is not { } gap || gap >= broken).ToList();
        if (far.Count == 0) return [];
        return
        [
            new(far.All(end => end.Gap is not null), far.Max(end => end.Gap), Where: [.. far.Select(end => space.OverGround(end.End))],
                Says: $"a road ends at {against}, {EndsOfLine.Unnamed}; this one ends at {string.Join(" and ", far.Select(end => $"({end.End.X}, {end.End.Z}), "
                    + (end.Gap is { } gap ? $"{Wording.Count(gap, "block")} short of {end.Place} at ({end.At.X}, {end.At.Z})" : "with no place on the map")))}"),
        ];
    }

    internal static IEnumerable<Reading>? DoorToEdge(Space space, Subject room, Other? against, int broken)
    {
        if (space.Regions?.GetValueOrDefault(against!.Word) is not { } edge) return null;
        var fronts = RoomFloor.Fronts(space.Record).Where(front => front.Room == room.Piece).ToList();
        if (fronts.Count == 0) return null;
        var near = (from front in fronts
                    from door in front.Doors
                    let at = (Column)door.Cell
                    from cell in Ahead(door, at.Toward(front.Side), broken).Prepend(at).Where(edge.Contains)
                    group (At: door, Steps: at.StepsTo(cell)) by front.Side into found
                    let nearest = found.MinBy(door => door.Steps)
                    orderby found.Key
                    select (Side: found.Key, nearest.At, nearest.Steps)).ToList();
        if (near.Count == 0) return [];
        return [new(Value: near.Min(door => door.Steps), Where: [.. near.Select(door => (door.At.X, door.At.Y - 1, door.At.Z))],
            Says: string.Join(" and ", near.Select(door => $"the edge of its protection is {Wording.Count(door.Steps, "block")} from the {door.Side.Word()} door")))];
    }

    internal static IEnumerable<Reading>? DoorToVoid(Space space, Subject room, Other? against, int broken)
    {
        if (space is not { World: { } world, Ground: { } ground }) return null;
        var doors = RoomFloor.Doors(space.Record, room);
        if (doors.Count == 0) return null;
        var near = doors.Select(door => (door.Door, door.Out, Void: Ahead(door.Door, door.Out, broken)
                .Where(cell => Extent.Void(space, cell) && !space.Zones.Zone.Contains(cell)).Cast<Column?>().FirstOrDefault()))
            .Where(door => door.Void is not null).ToList();
        if (near.Count == 0) return [];
        var (at, step, found) = near.MinBy(door => door.Out.StepsTo(door.Void!.Value));
        var blocks = step.StepsTo(found!.Value);
        return [new(Value: blocks, Where: [(at.X, at.Y - 1, at.Z), (found.Value.X, at.Y - 1, found.Value.Z)],
            Says: $"void {Wording.Count(blocks, "block")} from its door at ({at.X}, {at.Z}), at ({found.Value.X}, {found.Value.Z})")];
    }

    private static IEnumerable<Column> Ahead(WalkPlace door, Column step, int blocks)
    {
        var side = new BlockEdge(door.Cell, step).Side;
        var doorway = ColumnRect.FromSize(door.X, door.Z, 1, 1).Grown(1).Strip(side, -1);
        return doorway.Strip(side, blocks).Cells().Prepend(step).OrderBy(step.StepsTo);
    }

    internal static IEnumerable<Reading>? FacesOnVoid(Space space, Subject room, Other? against, int broken)
    {
        if (Faces(space, room) is not { } faces || Extent.Box(space.Record, room) is not { } box) return null;
        return
        [
            new(Value: faces.Count(face => face.OnVoid), Says: $"{faces.Count(face => face.OnVoid)} of its faces on the void",
                Where: [.. faces.Where(face => !face.OnVoid).SelectMany(face => Columns.Of(box.Footprint.Strip(face.Side, -1)))
                    .Select(cell => (cell.X, box.MinY, cell.Z))]),
        ];
    }

    internal static IReadOnlyList<(Side Side, bool OnVoid)>? Faces(Space space, Subject room) =>
        space.World is { } world && Extent.Box(space.Record, room) is { } box
            ? space.Once($"{nameof(Faces)} {room}", () => (IReadOnlyList<(Side, bool)>)
            [
                .. Extent.Faces(box.Footprint, Extent.FaceReach, (x, z) => Extent.Void(space, (x, z)))
                    .Select(face => (face.Side, Extent.OnTheVoid(face.Share))),
            ])
            : null;

    internal static IEnumerable<Reading>? Turned(Space space, Subject subject, Other? against, int broken)
    {
        if (At(space, subject) is not { Seat: var seat } || space.SpawnOf(subject.Piece) is not { } spawn
            || subject.BlocksIn(space.Record).Count == 0 || !space.Record.StackAt(seat.X, seat.Z).Any(held => space.Record.Is(space.Record.WholePieceOf(held.Piece), subject.Word))
            || Ways.Out(space, seat, subject.Word!) is not { Count: > 0 } doors) return null;
        var point = space.Standing!.PointOf(spawn);
        var turned = doors.Min(door => new Column(door.X, door.Z).Centre is var centre
            ? Math.Abs(Heading.Wrap(spawn.Turn - Heading.YawTo(point.X, point.Z, centre[0], centre[1]))) : 0);
        return
        [
            new(Value: turned, Where: [(seat.X, seat.Y - 1, seat.Z), .. doors.Select(door => (door.X, door.Y - 1, door.Z))],
                Says: $"it faces {turned:0} degrees off the nearest way out"),
        ];
    }

    internal static IEnumerable<Reading>? Narrowing(Space space, Subject room, Other? against, int broken)
    {
        if (space is not { World: { } world, Ground: { } ground, Zones: { } zones } || At(space, room) is not { } wool) return null;
        var way = space.Placed.Where(placed => placed.Word == against!.Word && !placed.Beside(wool))
            .Select(spawn => Walks.Between(spawn.Seat, wool.Seat, ground, MeasureWay.ShortestWalk)).OfType<WalkPath>().MinBy(path => path.Cost.Distance);
        if (way is null) return null;
        var land = space.Once("land", () => Extent.Land(world, space.Record, zones.Zone, zones.Floor));
        var own = space.Record.WholeOf(room.OnePiece());
        var stations = way.Places.Reverse().SkipWhile(place => own.ContainsKey(place.Cell)).DistinctBy(place => place.Cell).ToList();
        if (Necks.Find(Extent.Breadth(land, [.. stations.Select(place => place.Cell)], Necks.Reach)) is not { } neck
            || ((Column)stations[neck.At].Cell).NearestWithin(1, cell => zones.Zone.Contains(cell)) is not null) return [];
        return
        [
            new(neck.Width > 0, neck.Width > 0 ? neck.Wider / neck.Width : null, Says: $"a neck {neck.Width} blocks wide before land {neck.Wider} blocks wide",
                Where: [.. stations.Skip(neck.First).Take(neck.Last - neck.First + 1).Select(place => (place.X, place.Y - 1, place.Z))]),
        ];
    }

    internal static Placed? At(Space space, Subject subject) => space.Placed.FirstOrDefault(placed => placed.Subject.Piece == subject.Piece);
}
