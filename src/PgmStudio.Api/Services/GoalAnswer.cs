using PgmStudio.Api.Endpoints;
using PgmStudio.Contracts;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Services;

/// <summary>How one goal of a built board is found, as text and on the wire.</summary>
/// <param name="space">The built board.</param>
/// <param name="kind">What it is, as <see cref="Contracts.GoalReadDto"/> names kinds.</param>
/// <param name="name">Its own name.</param>
/// <param name="owner">The defending team in the intent; empty when nobody's.</param>
/// <param name="subject">The part of it a player looks for.</param>
/// <param name="aim">Which walk each spawn takes.</param>
internal sealed class GoalAnswer(Space space, string kind, string name, string owner, Subject subject, WalkAim aim)
{
    private readonly Sought? sought = Lookout.Of(space, subject, WalkReads.Fieldable(aim));
    private IReadOnlyList<(Approach Walk, WayStations Stations)>? ways;

    /// <summary>What it is.</summary>
    public string Kind => kind;

    /// <summary>The box an eye looks for.</summary>
    public BlockCuboid Box { get; } = Lookout.Box(space.Record, subject)!.Value;

    /// <summary>The walk from each spawn that reaches it, the attackers' first, with what is met on it.</summary>
    public IReadOnlyList<(Approach Walk, WayStations Stations)> Ways => ways ??= sought is null ? [] :
    [
        .. Lookout.Walked(space, sought, space.Placed.Where(place => place.Word == PieceKinds.Spawn), aim)
            .OrderByDescending(Attacks).ThenBy(Team, StringComparer.Ordinal).Select(walk => (walk, WayStations.Of(space, sought, walk.Places))),
    ];

    /// <summary>Every monument, core, wool room, control point and flag post of the board, in that order.</summary>
    public static IReadOnlyList<GoalAnswer> All(Space space, WalkAim aim) =>
    [
        .. (space.Stated.Destroyables ?? []).Select(goal => (Kind: "monument", Name: goal.GoalName, goal.Owner, Subject: new Subject(goal.Stamp, StampParts.Body)))
            .Concat((space.Stated.Cores ?? []).Select(core => (Kind: "core", Name: core.GoalName, core.Owner, Subject: new Subject(core.Stamp, StampParts.Casing))))
            .Concat(StatedRoom.All(space).Where(room => room.Word == PieceKinds.WoolRoom).Select(room => (Kind: "wool room", Name: room.Id, Owner: room.Team, Subject: new Subject(room.Piece))))
            .Concat((space.Stated.ControlPoints ?? []).Select(point => (Kind: "control point", Name: PlayIds.GoalName(point.Id, point.Name, ""), Owner: "", Subject: new Subject(point.Stamp, StampParts.Pad))))
            .Concat((space.Stated.Flags ?? []).SelectMany(flag => flag.Posts.Select(post => (Kind: "flag", Name: FlagName(flag, post, space.Stated.Teams), Owner: flag.Team, Subject: new Subject(post.Stamp)))))
            .Where(goal => Lookout.Box(space.Record, goal.Subject) is not null)
            .Select(goal => new GoalAnswer(space, goal.Kind, goal.Name, goal.Owner, goal.Subject, aim)),
    ];

    /// <summary>The answer on the wire.</summary>
    /// <param name="stations">Whether every place of each way is listed.</param>
    public GoalReadDto Dto(bool stations)
    {
        var crowd = Crowded();
        var rise = Rise();
        return new GoalReadDto(kind, name, Defender(), [Box.MinX, Box.MinY, Box.MinZ, Box.MaxX, Box.MaxY, Box.MaxZ],
            sought is { Seat: var seat } ? WalkReads.Spot(seat) : null, sought?.Outlook.SkyWalk,
            sought?.Roof is { } roof ? [roof.X, roof.Y, roof.Z] : null, sought?.Roof is { } over ? LaidBy([over]) : null,
            sought?.Outlook.Around ?? 0, Share(sought?.Outlook.Seen ?? 0), LaidBy(sought?.Outlook.Hiders ?? []),
            [.. Ways.Select(way => Journey(way.Walk, way.Stations, stations))],
            [.. In().Select(way => new GoalWayDto(way.Width, WalkReads.Spot(way.Middle), way.Bridged))],
            Faces()?.Select(face => new RoomFaceDto(face.Side.Word(), face.Share, Extent.OnTheVoid(face.Share))).ToList(),
            stations ? OnTheWire(ToSky()?.Each ?? []) : null, crowd is null ? null : Share(crowd.Share), LaidBy(crowd?.Blocks ?? []),
            rise?.Rise, rise is null ? null : Share(rise.FallenShare), rise is null ? null : Share(rise.VoidShare), rise?.Platform);
    }

    /// <summary>The answer as lines of text, each number with the build step whose blocks roof, hide or crowd the goal.</summary>
    public IEnumerable<string> Lines()
    {
        yield return $"{kind} '{name}' of {(owner.Length == 0 ? "nobody" : $"team '{Defender()}'")}, box ({Box.MinX}, {Box.MinY}, {Box.MinZ}) to ({Box.LastX}, {Box.LastY}, {Box.LastZ})";
        if (sought is { Seat: var seat, Outlook: var outlook })
        {
            yield return $"  reached at {At(seat)}";
            yield return "  open sky: " + (outlook.SkyWalk is { } sky ? $"{sky} blocks away" : "none reachable")
                + (sought.Roof is { } roof ? $"; roofed at {At(roof)}" + (LaidBy([roof]) is { } step ? $" by {step}" : "") : "; open over it");
            var into = In();
            yield return $"  ways in within {SeatRise.Margin} blocks of the box: {into.Count}"
                + string.Concat(into.Select(way => $", {way.Width} wide at {At(way.Middle)}{(way.Bridged ? " built across" : "")}"));
            yield return $"  seen from {Percent(outlook.Seen)} of {outlook.Around} locations within {Outlook.Reach} blocks" + Most("; hidden", outlook.Hiders);
        }
        else yield return $"  no location within {SeatRise.Margin} blocks of the box: nothing measured";

        foreach (var (walk, stations) in Ways)
            yield return $"  team '{Team(walk)}' {(Attacks(walk) ? "attacks" : "defends")}, {walk.Length} blocks from {At(walk.Places[0])}: "
                + $"seen turning round {Along(walk.SeenAround)}, seen ahead {Along(walk.SeenAhead)}; roofed {Percent(stations.Roofed)} of the way, "
                + $"{stations.SkySwitches} sky switches; {WalkGrade.Describe(stations.Climb)}" + Most("; hidden", walk.Hiders);
        if (Crowded() is { } crowd)
            yield return $"  within {Crowd.Reach} blocks of the box: {Percent(crowd.Share)} of {crowd.Space} blocks of space hold a block" + Most(",", crowd.Blocks);
        foreach (var (walk, stations) in Ways)
            yield return $"  team '{Team(walk)}' way crowded {Percent(stations.Crowded)} on average, most at {At(stations.MostCrowded.Glance.Place)} with {Percent(stations.MostCrowded.Crowded)}";
        if (Rise() is { } rise)
            yield return $"  ground within {SeatRise.Margin} blocks of the box lies {rise.Rise} under the seat (median), "
                + $"{Percent(rise.FallenShare)} of {rise.Columns} columns more than {Step.OneBlockClimb} under it, {Percent(rise.VoidShare)} void, {rise.Platform} columns a walk from it";
        foreach (var (walk, stations) in Ways)
            if (stations.Narrowest is { } narrow)
                yield return $"  team '{Team(walk)}' way narrowest {narrow.Breadth} blocks across over {WalkGrade.Span} blocks from {At(narrow.From)} to {At(narrow.To)}";
        if (Faces() is { } faces)
            yield return $"  faces on the void within {Extent.FaceReach} blocks: " + string.Join(", ", faces.Select(face => $"{face.Side.Word()} {Math.Round(face.Share * 100)}%"));
    }

    private GoalJourneyDto Journey(Approach walk, WayStations met, bool stations) => new(Team(walk), Attacks(walk), WalkReads.Spot(walk.Places[0]), walk.Length,
        walk.SeenAhead is { } ahead ? Share(ahead) : null, walk.SeenAround is { } around ? Share(around) : null, Share(met.Roofed), met.SkySwitches,
        LaidBy(walk.Hiders), Share(met.Crowded), WalkReads.Spot(met.MostCrowded.Glance.Place), WalkReads.Climb(met.Climb),
        met.Narrowest is { } narrow ? new WalkNarrowDto(narrow.Breadth, WalkReads.Spot(narrow.From), WalkReads.Spot(narrow.To)) : null,
        stations ? OnTheWire(met.Each) : null);

    private static List<GoalStationDto> OnTheWire(IReadOnlyList<WayStation> stations) =>
    [
        .. stations.Select(station => new GoalStationDto(WalkReads.Spot(station.Glance.Place), Math.Round(station.Glance.Along, 4), Math.Round(station.Glance.Facing, 1),
            station.Glance.Ahead, station.Glance.Blocker is null, station.Roofed, Share(station.Crowded), station.Grade, station.Breadth)),
    ];

    private bool Attacks(Approach walk) => !string.Equals(walk.From.Team, owner, StringComparison.OrdinalIgnoreCase);

    private string Defender() => owner.Length == 0 ? "" : IntentNaming.TeamId(owner);

    private static string FlagName(FlagIntent flag, FlagPostIntent post, IEnumerable<TeamDef>? teams) =>
        post.Name.Length > 0 ? post.Name : flag.Called(teams) is { Length: > 0 } called ? called : "Flag";

    private static string Team(Approach walk) => IntentNaming.TeamId(walk.From.Team);

    private IReadOnlyList<WayIn> In() => sought is null ? [] : WayIn.Into(Box, sought.Seat, sought.Ground);

    private SeatRise? Rise() => sought is null ? null : SeatRise.Of(Box, sought.Seat, sought.Ground);

    private Crowd? Crowded() => sought is null ? null : Crowd.Round(space.World!, Box, sought.Seat);

    private WayStations? ToSky() => sought is { Outlook.Sky: { } sky } && Walk.Between(sought.Seat, sky, sought.Ground, WalkReads.Fieldable(aim)) is { } way
        ? WayStations.Of(space, sought, way.Places) : null;

    private IReadOnlyList<(Side Side, double Share)>? Faces() => kind != "wool room" ? null
        : Extent.Faces(Box.Footprint, Extent.FaceReach, (x, z) => Extent.Void(space.World!, space.Record, x, z, space.Zones.Floor));

    private string? LaidBy(IEnumerable<BlockPlace> blocks) => Contents.LaidMost(space.Record, blocks)?.Step;

    private string Most(string what, IEnumerable<BlockPlace> blocks) =>
        Contents.LaidMost(space.Record, blocks) is var (step, block) ? $"{what} mostly by {step}, such as {At(block)}" : "";

    private static string At(WalkPlace place) => At((place.X, place.Y, place.Z));

    private static string At(BlockPlace place) => $"({place.X}, {place.Y}, {place.Z})";

    private static double Share(double share) => Math.Round(share, 3);

    private static string Percent(double share) => $"{Math.Round(share * 100)} percent";

    private static string Along(double? share) => share is { } at ? $"at {Percent(at)}" : "never";
}
