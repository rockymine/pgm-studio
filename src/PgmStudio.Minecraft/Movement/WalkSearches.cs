using System.Runtime.CompilerServices;

namespace PgmStudio.Minecraft.Movement;

/// <summary>The steps and the searched ways of one ground, each worked out once and kept as long as the ground.</summary>
internal sealed class WalkSearches
{
    private static readonly ConditionalWeakTable<WalkGround, WalkSearches> Kept = new();

    private readonly WalkGround ground;
    private readonly int standoff;
    private readonly Dictionary<WalkPlace, int> numbers = [];
    private readonly List<WalkPlace> places = [];
    private readonly List<WalkEdge[]?> edges = [];
    private readonly List<int?> deficits = [];
    private readonly List<Walk.WalkStep> steps = new(16);
    private readonly Dictionary<WalkPlace, WalkSearch> fewestBlocks = [];
    private readonly Dictionary<(WalkPlace From, WalkAim Aim), IReadOnlyDictionary<WalkPlace, WalkCost>> fields = [];
    private readonly Dictionary<(WalkPlace From, WalkPlace To, WalkAim Aim), WalkPath?> paths = [];

    private WalkSearches(WalkGround ground) =>
        (this.ground, standoff) = (ground, Math.Max(0, Walk.ClearanceWanted / Math.Max(1, ground.BlocksPerCell)));

    /// <summary>The searches over <paramref name="ground"/>, one set for each ground object.</summary>
    public static WalkSearches Of(WalkGround ground) => Kept.GetValue(ground, one => new WalkSearches(one));

    /// <summary>How many blocks one cell of the ground is across.</summary>
    public int BlocksPerCell => Math.Max(1, ground.BlocksPerCell);

    /// <summary>The most places a search meets, itself among them.</summary>
    public int Places => Math.Max(ground.Passable.Count, places.Count) + 1;

    /// <summary>The place that <paramref name="number"/> stands for.</summary>
    public WalkPlace Place(int number) => places[number];

    /// <summary>The number that stands for <paramref name="place"/>, given on the first ask.</summary>
    public int NumberOf(WalkPlace place)
    {
        if (numbers.TryGetValue(place, out var number)) return number;
        numbers[place] = number = places.Count;
        places.Add(place);
        edges.Add(null);
        deficits.Add(null);
        return number;
    }

    /// <summary>Every step from a place, in the order <see cref="Walk.AddSteps"/> gives them.</summary>
    public WalkEdge[] EdgesFrom(int number)
    {
        if (edges[number] is { } known) return known;
        steps.Clear();
        Walk.AddSteps(places[number], ground, steps);
        var found = new WalkEdge[steps.Count];
        for (var i = 0; i < found.Length; i++)
        {
            var step = steps[i];
            found[i] = new(NumberOf(step.Next), step.Hundredths, StandingBlocks(step.Next) + step.Blocks, step.Rise, step.Fall,
                Jumped: places[number].Cell.StepsTo(step.Next.Cell) > 1);
        }
        return edges[number] = found;
    }

    /// <summary>The blocks a player places to stand in a place.</summary>
    public int StandingBlocks(WalkPlace place) => Walk.StandingBlocks(place, ground);

    /// <summary>How many cells short of <see cref="Walk.ClearanceWanted"/> a place lies to the edge of the ground.</summary>
    public int Deficit(int number) => deficits[number] ??= standoff == 0 ? 0
        : Math.Max(0, standoff - Walk.ClearanceUpTo(ground, standoff).GetValueOrDefault(places[number].Cell, standoff));

    /// <summary>What <see cref="Walk.Field"/> answers from a place of the ground.</summary>
    public IReadOnlyDictionary<WalkPlace, WalkCost> Field(WalkPlace from, WalkAim aim)
    {
        lock (paths)
        {
            if (fields.TryGetValue((from, aim), out var known)) return known;
            return fields[(from, aim)] = (aim == WalkAim.Reach ? FewestBlocks(from) : new WalkSearch(this, from, aim)).Costs();
        }
    }

    /// <summary>What <see cref="Walk.Between"/> answers between two places of the ground.</summary>
    /// <param name="comfortable">The way for <see cref="WalkAim.Comfort"/>.</param>
    public WalkPath? Between(WalkPlace from, WalkPlace to, WalkAim aim, Func<WalkPath?> comfortable)
    {
        lock (paths)
        {
            if (paths.TryGetValue((from, to, aim), out var known)) return known;
            return paths[(from, to, aim)] = aim switch
            {
                WalkAim.Comfort => comfortable(),
                WalkAim.Reach => FewestBlocks(from).To(to),
                _ => new WalkSearch(this, from, aim, to).To(to),
            };
        }
    }

    /// <summary>What <see cref="Walk.Reached"/> answers.</summary>
    public IReadOnlySet<WalkPlace> Reached(WalkPlace from, int rise, int fall, Func<WalkPlace, bool> within)
    {
        lock (paths)
        {
            var reached = new HashSet<WalkPlace> { from };
            var frontier = new Queue<int>([NumberOf(from)]);
            while (frontier.TryDequeue(out var place))
                foreach (var edge in EdgesFrom(place))
                    if (edge.Rise <= rise && edge.Fall <= fall && within(places[edge.To]) && reached.Add(places[edge.To])) frontier.Enqueue(edge.To);
            return reached;
        }
    }

    private WalkSearch FewestBlocks(WalkPlace from) =>
        fewestBlocks.TryGetValue(from, out var known) ? known : fewestBlocks[from] = new WalkSearch(this, from, WalkAim.Reach);
}

/// <summary>A step from one numbered place to another.</summary>
/// <param name="To">The number of the place stepped onto.</param>
/// <param name="Hundredths">Its length in hundredths of a cell.</param>
/// <param name="Blocks">The blocks placed to make it and to stand there.</param>
/// <param name="Rise">The blocks climbed.</param>
/// <param name="Fall">The blocks fallen.</param>
/// <param name="Jumped">Whether it is a running jump.</param>
internal readonly record struct WalkEdge(int To, int Hundredths, int Blocks, int Rise, int Fall, bool Jumped);
