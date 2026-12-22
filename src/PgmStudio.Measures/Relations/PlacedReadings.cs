using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

internal static class PlacedReadings
{
    internal static IEnumerable<Reading>? ToOwn(Space space, Subject subject, string? against, int broken) => To(space, subject, against!, own: true);

    internal static IEnumerable<Reading>? ToEnemy(Space space, Subject subject, string? against, int broken) => To(space, subject, against!, own: false);

    internal static IEnumerable<Reading>? EnemyOverOwn(Space space, Subject subject, string? against, int broken)
    {
        if (At(space, subject) is not { } from || Ways.Shortest(space, from, against!, own: true) is not { Cost.Distance: > 0 } home
            || Ways.Shortest(space, from, against!, own: false) is not { } away) return null;
        var ratio = (double)away.Cost.Distance / home.Cost.Distance;
        return
        [
            new(Value: ratio, Where: from.Blocks, Against: away.To.Subject,
                Says: $"{ratio:0.0} times as far from {away.To.Subject} ({away.Cost.Distance}) as from {home.To.Subject} ({home.Cost.Distance})"),
        ];
    }

    internal static IEnumerable<Reading>? ByTeams(Space space, Subject subject, string? against, int broken)
    {
        if (At(space, subject) is not { } to || space.Placed.Where(placed => placed.Word == against).ToList() is not { Count: > 0 } starts) return null;
        var reached = Ways.From(space, to).Select(way => way.To).ToList();
        var readings = starts.GroupBy(start => start.Team, StringComparer.OrdinalIgnoreCase)
            .Where(team => !team.Any(reached.Contains))
            .Select(team => new Reading(false, Where: to.Blocks, Says: $"no {against} of {team.Key} walks to it, even placing blocks")).ToList();
        if (Ways.Shortest(space, to, against!, own: true) is { Cost.Blocks: > 0 } home)
            readings.Add(new Reading(false, Where: to.Blocks, Against: home.To.Subject,
                Says: $"{home.Cost.Blocks} blocks placed on the walk from {home.To.Subject}"));
        return readings;
    }

    internal static IEnumerable<Reading>? Steepness(Space space, Subject subject, string? against, int broken)
    {
        if (At(space, subject) is not { } to || Ways.Steepest(space, to, against!) is not var (from, climb)) return null;
        return
        [
            new(Value: climb.Degrees, Where: to.Blocks, Against: from.Subject,
                Says: $"the careful walk from {from.Subject} climbs {climb.Degrees} degrees from {climb.From.X},{climb.From.Y},{climb.From.Z} "
                    + $"to {climb.To.X},{climb.To.Y},{climb.To.Z}"),
        ];
    }

    internal static IEnumerable<Reading>? Behind(Space space, Subject subject, string? against, int broken)
    {
        if (At(space, subject) is not { } goal
            || TeamLands.Of(space).FirstOrDefault(land => string.Equals(land.Team, goal.Team, StringComparison.OrdinalIgnoreCase)) is not { } land) return null;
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

    internal static IEnumerable<Reading>? ToLine(Space space, Subject subject, string? against, int broken)
    {
        if (At(space, subject) is not { } goal || Ways.ToLine(space, subject.Thing(), against!) is not { } nearest) return null;
        return [new(Value: nearest, Where: goal.Blocks, Says: $"the nearest line of {against} is {nearest} blocks off")];
    }

    internal static IEnumerable<Reading>? FromDoors(Space space, Subject room, string? against, int broken)
    {
        if (space.Ground is not { } ground) return null;
        var found = space.Once($"columns {against}", () => Subject.Columns(space.Record, against!, against));
        var far = RoomFloor.Doors(space.Record, ground, room).Select(entry => entry.Door).Distinct()
            .Where(door => ((Column)door.Cell).NearestWithin(broken - 1, cell => found.Contains(cell)) is null).ToList();
        if (far.Count == 0) return [];
        double? nearest = found.Count == 0 ? null : far.Max(door => found.Min(cell => ((Column)door.Cell).StepsTo(cell)));
        return
        [
            new(nearest is not null, nearest, Where: [.. far.Select(door => (door.X, door.Y - 1, door.Z))],
                Says: nearest is null ? $"the map has no {against}" : $"{nearest} columns from a door to the nearest {against}"),
        ];
    }

    internal static IEnumerable<Reading>? FacesOnVoid(Space space, Subject room, string? against, int broken)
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
                .. Extent.Faces(box.Footprint, Extent.FaceReach, (x, z) => Extent.Void(world, space.Record, x, z, space.Zones.Floor))
                    .Select(face => (face.Side, Extent.OnTheVoid(face.Share))),
            ])
            : null;

    internal static IEnumerable<Reading>? Turned(Space space, Subject subject, string? against, int broken)
    {
        if (At(space, subject) is not { Seat: var seat } || space.Stated.Spawns.FirstOrDefault(spawn => spawn.Stamp == subject.Piece) is not { } spawn
            || space.Record.BlocksOf(subject.Thing()).Count == 0 || !InSpawnRoom(space, seat)
            || Ways.Out(space, seat) is not { Count: > 0 } doors) return null;
        var point = space.Standing!.PointOf(spawn);
        var turned = doors.Min(door => new Column(door.X, door.Z).Centre is var centre
            ? Math.Abs(Heading.Wrap(spawn.Yaw - Heading.YawTo(point.X, point.Z, centre[0], centre[1]))) : 0);
        return
        [
            new(Value: turned, Where: [(seat.X, seat.Y - 1, seat.Z), .. doors.Select(door => (door.X, door.Y - 1, door.Z))],
                Says: $"it faces {turned:0} degrees off the nearest way out"),
        ];
    }

    internal static IEnumerable<Reading>? Narrowing(Space space, Subject room, string? against, int broken)
    {
        if (space is not { World: { } world, Ground: { } ground, Zones: { } zones } || At(space, room) is not { } wool) return null;
        var way = space.Placed.Where(placed => placed.Word == PieceKinds.Spawn && !placed.Beside(wool))
            .Select(spawn => Walk.Between(spawn.Seat, wool.Seat, ground)).OfType<WalkPath>().MinBy(path => path.Cost.Distance);
        if (way is null) return null;
        var land = space.Once("land", () => Extent.Land(world, space.Record, zones.Zone, zones.Floor));
        var own = space.Record.BlocksOf(room.Thing());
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

    private static bool InSpawnRoom(Space space, WalkPlace seat) =>
        space.Record.StackAt(seat.X, seat.Z).Any(held => held.Piece.Kind == PieceKinds.Spawn);

    private static IEnumerable<Reading>? To(Space space, Subject subject, string against, bool own) =>
        At(space, subject) is { } from && Ways.Shortest(space, from, against, own) is { } way
            ? [new(Value: way.Cost.Distance, Where: from.Blocks, Against: way.To.Subject, Says: $"{way.Cost.Distance} blocks walked to {way.To.Subject}")]
            : null;
}
