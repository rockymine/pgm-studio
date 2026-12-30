using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>Which ways a rule asks about, each word of <see cref="Seated.Words"/>, sided by <c>own</c> or <c>enemy</c>.</summary>
/// <param name="From">What a way starts at.</param>
/// <param name="To">What it ends at; a goal asks only <c>own</c> words.</param>
/// <param name="Via">What it passes, in order.</param>
/// <param name="High">The open blocks over the way.</param>
/// <param name="Wide">The blocks across asked for the climb rule.</param>
public sealed record WayQuestion(IReadOnlyList<string> From, IReadOnlyList<string> To, IReadOnlyList<string>? Via = null, int High = 3, int Wide = 4)
{
    /// <summary>The ways the studio's rules ask.</summary>
    public static WayQuestion Studio { get; } = new(["spawn", "own wool", "own monument", "own core"],
        ["own wool", "own monument", "own core", "enemy wool", "enemy monument", "enemy core", "flag", "hill", "score box", "spawner"]);

    /// <summary>One reading per way, its width in blocks, asked <paramref name="broken"/> + 1 across.</summary>
    public IEnumerable<Reading>? Widths(Space space, Subject subject, Other? against, int broken) =>
        Asked(space, broken + 1)?.Select(way => new Reading(Value: way.Found, Where: At(way.Narrow ?? way.Start),
            Says: $"{way.Names}: {Told(way)}"));

    /// <summary>One reading per way that exists, the most blocks a player places at one place on it.</summary>
    public IEnumerable<Reading>? Climbs(Space space, Subject subject, Other? against, int broken) =>
        Asked(space, Wide)?.Where(way => way.Found > 0).Select(way => new Reading(Value: way.MostAtOnce, Where: At(way.Climb ?? way.Start),
            Says: $"{way.Names}: {way.MostAtOnce} blocks placed at one place"));

    /// <summary>The reading of the question that <paramref name="asked"/> names: a width, or the blocks placed at one place.</summary>
    public TakesReading Takes(MeasureAsked asked) => asked.Way == MeasureWay.Across ? Widths : Climbs;

    private string Told(Way way) => (way.Found, way.Narrow) switch
    {
        (0, { } steep) => $"no way of single steps, the way there climbs or jumps at {steep.X},{steep.Y},{steep.Z}",
        (0, _) => way.Walkable ? $"no way {High} high without breaking blocks" : "no way at all",
        (var found, { } narrow) => $"{found} wide, narrowest at {narrow.X},{narrow.Y},{narrow.Z}",
        var (found, _) => $"{found} wide",
    };

    private static IReadOnlyList<BlockPlace> At(WalkPlace place) => [new(place.X, place.Y, place.Z)];

    private sealed record Way(string Names, int Found, int MostAtOnce, WalkPlace Start, WalkPlace? Narrow, WalkPlace? Climb, bool Walkable = true);

    private IReadOnlyList<Way>? Asked(Space space, int wide) =>
        space is not { World: not null, Ground.BlocksPerCell: 1 } ? null
        : space.Once($"{nameof(WayQuestion)} {string.Join(",", From)}>{string.Join(",", To)}>{string.Join(",", Via ?? [])} {wide}x{High}",
            () => (IReadOnlyList<Way>)[.. Ways(space, Math.Max(1, wide))]);

    private IEnumerable<Way> Ways(Space space, int wide)
    {
        var shapes = new Dictionary<(string Team, int Wide), WalkShape>();
        var asked = new HashSet<(Seated, Seated)>();
        foreach (var word in From)
        {
            var goal = Named(word).Word;
            foreach (var from in Seated.All(space).Where(place => place.Image == 0 && place.Answers(goal)))
            {
                var starting = from.Role == PlayRole.Start;
                var targets = To.Select(Named).Where(to => starting || to.Whose == Whose.Own)
                    .SelectMany(to => Targets(space, to.Word, to.Whose, from)).DistinctBy(to => (to.Place.Id, to.Place.Image))
                    .Where(to => to.Place != from && !(asked.Contains((to.Place, from)) && !starting)).ToList();
                foreach (var target in targets) asked.Add((from, target.Place));
                foreach (var way in FromOne(space, from, targets, wide, shapes)) yield return way;
            }
        }
    }

    private static IEnumerable<(Seated Place, WayStop Stop)> Targets(Space space, string word, Whose? whose, Seated origin) =>
        from place in Seated.All(space)
        where place.Answers(word) && (whose is null || (place.Team.Length > 0 && origin.Team.Length > 0 && place.Of(origin.Team) == (whose == Whose.Own)))
        select (place, WayStop.Of(space, $"{word} {place.Id}", place, origin.Team));

    private IEnumerable<Way> FromOne(Space space, Seated from, IReadOnlyList<(Seated Place, WayStop Stop)> targets, int wide,
        Dictionary<(string, int), WalkShape> shapes)
    {
        if (targets.Count == 0) yield break;
        var ground = from.Team.Length > 0 ? TeamWays.Ground(space, from.Team) : space.Ground!;
        var via = (Via ?? []).Select(word => Stops(space, word, from)).ToList();
        if (via.Any(stops => stops.Count == 0)) yield break;
        var origin = WayStop.Of(space, $"{from.Word} {from.Id}", from, from.Team);
        var ends = targets.SelectMany(to => to.Stop.Ends).Append(origin.Start).Distinct().ToList();
        var walked = via.Count == 0 && ground.Passable.Contains(origin.Start) ? Walk.Field(origin.Start, ground, WalkAim.Reach) : null;
        bool Walkable((Seated Place, WayStop Stop) to) => walked is not null ? to.Stop.Ends.Any(walked.ContainsKey)
            : ground.Passable.Contains(origin.Start) && WayFound.Along(ground, [WayStop.At("", origin.Start)], [.. via, [to.Stop]], WalkAim.Reach) is not null;
        var left = new List<(Seated Place, WayStop Stop)>();
        foreach (var target in targets)
        {
            if (Walkable(target)) left.Add(target);
            else if (from.Role != PlayRole.Start && FromSpawns(space, from.Team, origin.Start) && FromSpawns(space, from.Team, [.. target.Stop.Ends]))
                yield return new Way($"{origin.Name} to {target.Stop.Name}", 0, 0, origin.Start, null, null, Walkable: false);
        }
        for (var across = wide; across >= 1 && left.Count > 0; across--)
        {
            if (!shapes.TryGetValue((from.Team, across), out var shape)) shapes[(from.Team, across)] = shape = WalkWidth.Shape(ground, across, High);
            var narrowed = WalkWidth.Narrowed(ground, shape, across, High, ends);
            var start = WayStop.At(origin.Name, origin.Start);
            var field = via.Count == 0 && narrowed.Passable.Contains(start.Start) ? Walk.Field(start.Start, narrowed, WalkAim.Reach) : null;
            foreach (var target in left.ToList())
            {
                if (field is not null && !target.Stop.Ends.Any(field.ContainsKey)) continue;
                if (WayFound.Along(narrowed, [start], [.. via, [target.Stop]], WalkAim.Reach) is not var (path, _, _)) continue;
                left.Remove(target);
                var placed = Walk.Climbed(path.Places, narrowed).Select((blocks, index) => (blocks, place: path.Places[index]))
                    .Where(step => narrowed.Ground.Contains(step.place)).OrderByDescending(step => step.blocks).FirstOrDefault();
                yield return new Way($"{start.Name} to {target.Stop.Name}", across, placed.blocks, start.Start,
                    across < wide ? WayFound.NarrowestOn(space, ground, path, ends, wide, High)?.At : null, placed.blocks > 0 ? placed.place : null);
            }
        }
        foreach (var target in left)
        {
            var steep = FirstClimbOrJump(ground, origin.Start, target.Stop);
            yield return new Way($"{origin.Name} to {target.Stop.Name}", 0, 0, origin.Start, steep, null);
        }
    }

    private static WalkPlace? FirstClimbOrJump(WalkGround ground, WalkPlace from, WayStop to)
    {
        if (!ground.Passable.Contains(from) || WayFound.Along(ground, [WayStop.At("", from)], [[to]], WalkAim.Reach) is not var (path, _, _)) return null;
        return path.Places.Zip(path.Places.Skip(1)).Where(step => WalkWidth.TooFar(step.First, step.Second) || step.First.Cell.SideStepsTo(step.Second.Cell) > 2)
            .Select(step => (WalkPlace?)step.First).FirstOrDefault();
    }

    private static bool FromSpawns(Space space, string team, params WalkPlace[] places)
    {
        var ground = team.Length > 0 ? TeamWays.Ground(space, team) : space.Ground!;
        var reached = space.Once($"{nameof(WayQuestion)} {nameof(FromSpawns)} {team}", () => (IReadOnlyList<IReadOnlyDictionary<WalkPlace, WalkCost>>)
        [
            .. Seated.All(space).Where(spawn => spawn.Role == PlayRole.Start && (team.Length == 0 || spawn.Of(team)) && ground.Passable.Contains(spawn.Seat))
                .Select(spawn => Walk.Field(spawn.Seat, ground, WalkAim.Reach)),
        ]);
        return places.Any(place => reached.Any(field => field.ContainsKey(place)));
    }

    private static IReadOnlyList<WayStop> Stops(Space space, string word, Seated from)
    {
        var (named, whose) = Named(word);
        return Seated.Words.Contains(named) ? [.. Targets(space, named, whose, from).Select(to => to.Stop)]
            : [.. Seated.All(space).Where(place => place.Id == named).Select(place => WayStop.Of(space, named, place, from.Team))];
    }

    /// <summary>A word of a question as the word it names and whose it says it is.</summary>
    public static (string Word, Whose? Whose) Named(string word)
    {
        var sided = Enum.GetValues<Whose>().Where(whose => whose is Vocabulary.Whose.Own or Vocabulary.Whose.Enemy && word.StartsWith(whose.Spoken() + " ", StringComparison.Ordinal))
            .Select(whose => (Whose?)whose).FirstOrDefault();
        return sided is { } one ? (word[(one.Spoken().Length + 1)..], one) : (word, null);
    }
}
