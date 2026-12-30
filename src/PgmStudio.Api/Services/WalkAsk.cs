using PgmStudio.Api.Endpoints;
using PgmStudio.Contracts;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>A walk request's places, width and height, read off its words.</summary>
/// <param name="From">What it may start at.</param>
/// <param name="Via">What it passes.</param>
/// <param name="To">What it may end at.</param>
/// <param name="Wide">The blocks across asked.</param>
/// <param name="High">The open blocks asked.</param>
/// <param name="Plain">Whether it asks two coordinates and nothing more.</param>
/// <param name="Refused">Why it cannot be read, or null.</param>
internal sealed record WalkAsk(IReadOnlyList<WayStop> From, IReadOnlyList<IReadOnlyList<WayStop>> Via, IReadOnlyList<WayStop> To,
    int Wide, int High, bool Plain, Finding? Refused)
{
    /// <summary>What orders the ways: the fewest placed blocks first where a width or height is asked.</summary>
    public WalkAim Aim(WalkAim asked) => Wide > 1 || High > Player.Height ? WalkAim.Reach : asked;

    public static WalkAsk Of(Space space, WalkGround shared, string? team, string? from, string? via, string? to, int? wide, int? high)
    {
        var (across, open) = (Math.Clamp(wide ?? 1, 1, 8), Math.Clamp(high ?? Player.Height, Player.Height, 8));
        Finding? refused = null;
        IReadOnlyList<WayStop> Read(string? token, string field)
        {
            var (stops, why) = Stops(space, shared, team, token?.Trim() ?? "");
            if (stops.Count == 0) refused ??= new Finding(RequestRules.NothingToRead, why!, Field: why!.StartsWith("`team`", StringComparison.Ordinal) ? "team" : field);
            return stops;
        }
        var starts = Read(from, "from");
        var passed = (via ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(token => Read(token, "via")).ToList();
        var ends = Read(to, "to");
        var plain = across == 1 && open == Player.Height && passed.Count == 0 && Cell(from) && Cell(to);
        return new WalkAsk(starts, passed, ends, across, open, plain, refused);
    }

    private static bool Cell(string? token) => (token ?? "").Split(',') is { Length: 2 or 3 } parts && parts.All(part => int.TryParse(part, out _));

    private static (IReadOnlyList<WayStop> Stops, string? Why) Stops(Space space, WalkGround shared, string? team, string token)
    {
        if (Cell(token))
            return WalkReads.Seat(token, shared) is { } place ? ([WayStop.At(token, place)], null) : ([], $"'{token}' is not within 24 blocks of ground");
        var sided = Enum.GetValues<Whose>().Where(whose => whose is Whose.Own or Whose.Enemy && token.StartsWith(whose.Spoken() + " ", StringComparison.Ordinal))
            .Select(whose => (Whose?)whose).FirstOrDefault();
        var word = sided is { } one ? token[(one.Spoken().Length + 1)..] : token;
        if (Seated.Words.Contains(word))
        {
            if (sided is not null && team is null) return ([], $"`team` is needed to tell '{token}'");
            var named = WayStop.Named(space, word, sided, team);
            return named.Count > 0 ? (named, null) : ([], $"the map has no '{token}'");
        }
        var seated = Seated.All(space).Where(place => place.Id == token).Select(place => new WayStop(token, place.Seat, place.Ends(space), place.Reached is not null)).ToList();
        if (seated.Count > 0) return (seated, null);
        var piece = space.Record.Pieces.FirstOrDefault(held => held.Id.Unit == token);
        return piece is not null && Extent.Box(space.Record, new Subject(piece.Id)) is { } box && Walk.SeatBy(box, shared) is { } seat
            ? ([WayStop.At(token, seat)], null) : ([], $"'{token}' is no coordinate, piece of the map or word: {string.Join(", ", Seated.Words)}, with own or enemy before it");
    }

    private static string Ends(WayFound way) =>
        way.To.Reached && way.Path.Places[^1] is var last ? $"reached from {last.X},{last.Y},{last.Z}" : "gone to";

    /// <summary>Why no way was found where more than a player's height was asked.</summary>
    /// <param name="lower">Whether a way of a player's height exists.</param>
    public string Unmet(bool lower) =>
        $"no way is {High} high; " + (lower ? $"one {Player.Height} high exists" : $"none {Player.Height} high exists either");

    public static WalkWayDto Dto(WayFound way, int wide, int broken) =>
        new(way.From.Name, way.To.Name, Ends(way), wide, way.Found, way.MostAtOnce, way.Bridged, broken,
            way.Narrowest is { } narrow ? new WalkPinchDto(WalkReads.Spot(narrow.At), narrow.Width,
                narrow.Piece is { } piece ? $"{piece.Kind} {piece.Unit}" : null) : null);

    public static string Line(WayFound way, int wide, int broken) =>
        $"  {way.From.Name} to {way.To.Name}, {Ends(way)}: {way.Found} of {wide} wide, at most {way.MostAtOnce} blocks placed at one place, {way.Bridged} bridged"
        + (broken > 0 ? $", through the seal, {broken} blocks to break" : "")
        + (way.Narrowest is { } narrow ? $"; narrowest {narrow.Width} wide at {narrow.At.X},{narrow.At.Y},{narrow.At.Z}"
            + (narrow.Piece is { } piece ? $" beside {piece.Kind} {piece.Unit}" : ", where the ground breaks off or steps") : "") + "\n";
}
