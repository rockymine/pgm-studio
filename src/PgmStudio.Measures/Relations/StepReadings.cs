using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

internal static class StepReadings
{
    private const int LeastRise = 2;

    /// <summary>Every step past a walked one on the ways of each team, on the walk of <paramref name="walk"/>.</summary>
    internal static TakesReading Stepped(MeasureWay walk) => (space, subject, against, broken) =>
        space.Ground is not { } ground || space.Stated.Spawns.Count == 0 ? null
        : from way in TeamWays.All(space, walk)
          let path = TeamWays.Path(space, way, walk)
          where path is not null
          from step in Steps.Along(path, ground)
          where !Step.IsWalked(step.Height)
          group way by step into ways
          select Of(ways.Key, $"on the way of {string.Join(" and ", ways.Select(way => way.Team).Distinct())} to {ways.First().To.Stated}", Subject.Map);

    /// <summary>At each end of a climbing shape, the least step off it onto other ground.</summary>
    internal static IEnumerable<Reading>? OffItsEnd(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Ground is not { } ground) return null;
        var standing = space.Once(nameof(Distance.Standing), () => Distance.Standing(space, ground));
        if (!standing.TryGetValue(subject.OnePiece(), out var places)) return null;
        var (low, high) = (places.Min(place => place.Y), places.Max(place => place.Y));
        if (high - low < LeastRise) return null;
        var off = Steps.Off(places, ground).ToList();
        var ends = new[] { ("low", low), ("high", high) }.SelectMany(end => off.Where(step => step.From.Y == end.Item2)
            .OrderBy(step => Math.Abs(step.Height)).Take(1).Select(step => Of(step, $"at its {end.Item1} end"))).ToList();
        return ends.Count > 0 ? ends : null;
    }

    /// <summary>For each climbing shape, the share of its sides where walls of the land <paramref name="against"/> names face each other.</summary>
    internal static IEnumerable<Reading>? Walled(Space space, Subject subject, Other? against, int broken)
    {
        var ground = BlockGroups.Named(against?.Word) ?? throw new InvalidOperationException($"the catalogue holds no group '{against?.Word}'");
        var read = FacingWalls.All(space, ground, piece => subject.Only?.Any(word => space.Record.Is(piece, word)) != false).Where(shape => shape.Walls.Sides > 0).Select(shape => new Reading(
            Value: Math.Round((double)shape.Walls.Facing / shape.Walls.Sides, 3), Subject: space.Whole(shape.Piece),
            Where: [.. shape.Walls.Walled.Select(cell => (cell.X, space.Surface![cell] - 1, cell.Z))],
            Says: (shape.Walls.Taken > 0 ? $"it took {Wording.Count(shape.Walls.Taken, "block")} of land away and " : "it ")
                + $"has walls of {FacingWalls.Deep} or more of {ground.Name} facing each other on {shape.Walls.Facing} of its {shape.Walls.Sides} sides")).ToList();
        return read.Count > 0 ? read : null;
    }

    /// <summary>For each patch of a region, the highest step off it onto other ground, or that it holds no ground.</summary>
    internal static IEnumerable<Reading>? OffTheRegion(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Ground is not { } ground || space.Regions?.GetValueOrDefault(subject.Word!) is not { IsEmpty: false } region) return null;
        return region.Components().SelectMany(patch =>
        {
            var places = patch.Where(cell => ground.Stacks.ContainsKey(cell)).Select(cell => ground.Stacks[cell][^1]).Where(ground.Ground.Contains).ToList();
            return places.Count == 0 ? [new Reading(false, Where: [.. patch.Select(cell => (cell.X, 0, cell.Z))], Says: "no ground")]
                : Steps.Off(places, ground).OrderByDescending(step => Math.Abs(step.Height)).Take(1).Select(step => Of(step, "at its edge"));
        });
    }

    /// <summary>For each level floor of a piece on a team's way, the share of its sides where <paramref name="against"/> is higher.</summary>
    internal static IEnumerable<Reading>? SunkFloors(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Ground is not { } ground || against is null || space.Stated.Spawns.Count == 0) return null;
        if (!space.Once(nameof(Distance.Standing), () => Distance.Standing(space, ground)).TryGetValue(subject.OnePiece(), out var places)) return null;
        var crossed = space.Once(nameof(SunkFloors), () => new[] { MeasureWay.CarefulWalk, MeasureWay.FewestBlocksWalk }
            .SelectMany(walk => TeamWays.All(space, walk).SelectMany(way => TeamWays.Path(space, way, walk)?.Places ?? [])).ToHashSet());
        var floors = places.GroupBy(place => place.Y)
            .SelectMany(level => Columns.Of(level.Select(place => (Column)place.Cell)).Components(),
                (level, patch) => patch.Select(cell => new WalkPlace(cell.X, cell.Z, level.Key)).ToList())
            .Where(floor => floor.Any(crossed.Contains));
        var read = floors.Select(floor =>
        {
            var sides = Steps.Off(floor, ground).Where(step => Step.IsWalked(step.Height) && OnGround(step.To)).ToList();
            var higher = sides.Count(step => step.Height > 0);
            return sides.Count == 0 ? null : new Reading(Value: (double)higher / sides.Count, Where: [.. floor.Select(Under)],
                Says: $"the ground is higher on {higher} of the {Wording.Count(sides.Count, "side")} a player steps over onto its floor at y {floor[0].Y - 1}");
        }).OfType<Reading>().ToList();
        return read.Count > 0 ? read : null;

        bool OnGround(WalkPlace place) => space.Record.BlockAt(place.X, place.Y - 1, place.Z) is { } block && against.Names(space.Record, block.Piece, block.Part);
    }

    /// <summary>The highest step on the easiest way out of a spawn's room.</summary>
    internal static IEnumerable<Reading>? OutOfTheRoom(Space space, Subject subject, Other? against, int broken) =>
        space.Ground is { } ground && PlacedReadings.At(space, subject) is { Seat: var seat }
            && Steps.LeastOut(ground, seat, Outside(Subject.Columns(space.Record, subject.Word!))) is { } height
                ? [new Reading(Value: height, Where: [Under(seat)], Says: $"every way out has a step of {height} blocks")] : null;

    /// <summary>For each side of a door approach, and no other region, the highest step up on the easiest way off.</summary>
    internal static IEnumerable<Reading>? UpOffTheDoors(Space space, Subject subject, Other? against, int broken) =>
        OffTheDoors(space, subject, front => front.Ahead(new DoorReach(RoomFloor.AheadReach, RoomFloor.BesideReach)), broken, (ground, front, ahead, rises) =>
        {
            var before = front.Ahead(new DoorReach(RoomFloor.AheadReach - 1, RoomFloor.BesideReach - 1));
            return front.Doors.Min(door => Steps.LeastOut(ground, door, place => !before.Contains(place.Cell), ahead, falls: false))
                ?? (rises.Count > 0 ? rises.Min(step => step.Height) : null);
        }, (front, _, height) => $"every way {RoomFloor.AheadReach} blocks off its {front.Side.Word()} door has a step up of {height}");

    /// <summary>For each side of a door approach, and no other region, the level blocks before a step up.</summary>
    internal static IEnumerable<Reading>? AheadToAStepUp(Space space, Subject subject, Other? against, int broken) =>
        OffTheDoors(space, subject, front => front.Sill.Around(front.Sill.Strip(front.Side, RoomFloor.AheadReach)), 1, (ground, front, ahead, rises) =>
            rises.Count == 0 ? null : front.Doors.SelectMany(door => Steps.OnFoot(ground, door, 0, ahead, falls: false)).Max(place => -front.Sill.InFrom(front.Side, place.Cell)),
            (front, rises, blocks) => rises.MinBy(step => -front.Sill.InFrom(front.Side, step.To.Cell)) is var step
                ? $"{Wording.Count(blocks, "level block")} {(blocks == 1 ? "lies" : "lie")} between its {front.Side.Word()} door and a step up, where the ground outside is higher, y {step.To.Y - 1} over y {step.From.Y - 1}" : "");

    private static IEnumerable<Reading>? OffTheDoors(Space space, Subject subject, Func<DoorFront, ColumnRect> crossed, int rise,
        Func<WalkGround, DoorFront, Func<WalkPlace, bool>, IReadOnlyList<WalkStep>, int?> measured, Func<DoorFront, IReadOnlyList<WalkStep>, int, string> says)
    {
        if (subject.Word != PlayRegions.DoorApproach || space.Ground is not { } ground || RoomFloor.Fronts(space.Record) is not { Count: > 0 } fronts) return null;
        return fronts.Select(front =>
        {
            var (columns, room) = (crossed(front), space.Record.WholeOf(front.Room));
            var walked = front.Doors.SelectMany(door => Steps.OnFoot(ground, door, rise - 1, Ahead, falls: false)).ToHashSet();
            var rises = Steps.Off(walked, ground).Where(step => step.Height >= rise && Ahead(step.To) && !OnRoom(step.To)).ToList();
            return measured(ground, front, Ahead, rises) is { } value
                ? new Reading(Value: value, Where: [.. rises.Select(step => Under(step.To)).Distinct()], Subject: front.Room, Says: says(front, rises, value)) : null;

            bool Ahead(WalkPlace place) => columns.Contains(place.Cell);

            bool OnRoom(WalkPlace place) => room.TryGetValue(place.Cell, out var courses) && courses.Contains(place.Y - 1);
        }).OfType<Reading>();
    }

    private static Func<WalkPlace, bool> Outside(IReadOnlySet<Column> cells) => place => !cells.Contains(place.Cell);

    private static Reading Of(WalkStep step, string where, Subject? of = null) => new(Value: Math.Abs(step.Height),
        Where: [Under(step.From), Under(step.To)], Subject: of,
        Says: $"a step {(step.Height > 0 ? "up" : "down")} of {Math.Abs(step.Height)} blocks {where}");

    private static BlockPlace Under(WalkPlace place) => (place.X, place.Y - 1, place.Z);
}
