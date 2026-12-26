using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>One search for the cheapest ways from a place; a later ask goes on where the last one stopped.</summary>
internal sealed class WalkSearch
{
    private const int LeastPerCell = 99;

    private readonly WalkSearches searches;
    private readonly WalkAim aim;
    private readonly WalkPlace? ahead;
    private readonly PriorityQueue<int, (int, int, int)> queue = new();
    private readonly List<int> met = [];
    private Node[] nodes;

    /// <summary>A search that has not left <paramref name="from"/> yet.</summary>
    /// <param name="searches">The searches of its ground.</param>
    /// <param name="from">The place every way starts at.</param>
    /// <param name="aim">What orders the ways.</param>
    /// <param name="ahead">The one place it is asked for, or null for any.</param>
    public WalkSearch(WalkSearches searches, WalkPlace from, WalkAim aim, WalkPlace? ahead = null)
    {
        (this.searches, this.aim) = (searches, aim);
        this.ahead = aim is WalkAim.Travel or WalkAim.Careful ? ahead : null;
        var start = searches.NumberOf(from);
        nodes = new Node[searches.Places];
        nodes[start] = new(start, 0, searches.StandingBlocks(from), searches.Deficit(start), default, Met: true, Settled: false);
        met.Add(start);
        queue.Enqueue(start, Ahead(from, Rank(nodes[start])));
    }

    /// <summary>The way to <paramref name="to"/>, or null where none leads there.</summary>
    public WalkPath? To(WalkPlace to)
    {
        var end = searches.NumberOf(to);
        Run(end);
        if (!nodes[end].Met) return null;
        var route = new List<WalkPlace> { to };
        for (var place = end; nodes[place].Came != place; route.Add(searches.Place(place))) place = nodes[place].Came;
        route.Reverse();
        return new WalkPath(route, Cost(nodes[end]));
    }

    /// <summary>What it costs to reach every place, in the order they were met.</summary>
    public IReadOnlyDictionary<WalkPlace, WalkCost> Costs()
    {
        Run(end: null);
        return met.ToDictionary(searches.Place, place => Cost(nodes[place]));
    }

    private void Run(int? end)
    {
        MakeRoom();
        while ((end is not { } goal || !nodes[goal].Settled) && queue.TryDequeue(out var place, out _))
        {
            if (nodes[place].Settled) continue;
            nodes[place].Settled = true;
            var here = nodes[place];
            var edges = searches.EdgesFrom(place);
            MakeRoom();
            foreach (var edge in edges)
            {
                ref var known = ref nodes[edge.To];
                if (known.Settled) continue;
                var next = searches.Place(edge.To);
                var candidate = new Node(place, here.Distance + edge.Hundredths + Charge(edge), here.Blocks + edge.Blocks,
                    Math.Max(here.Deficit, searches.Deficit(edge.To)), here.Walked.Then(edge), Met: true, Settled: false);
                if (known.Met && Rank(known).CompareTo(Rank(candidate)) <= 0) continue;
                if (!known.Met) met.Add(edge.To);
                known = candidate;
                queue.Enqueue(edge.To, Ahead(next, Rank(candidate)));
            }
        }
    }

    private void MakeRoom()
    {
        if (nodes.Length < searches.Places) Array.Resize(ref nodes, searches.Places * 2);
    }

    private int Charge(WalkEdge edge) =>
        (Math.Max(0, edge.Fall - Step.MaxSafeFall) * Walk.FallWeight * Walk.Straight / searches.BlocksPerCell)
        + (aim != WalkAim.Careful ? 0
            : (edge.Blocks * Walk.CarefulBlock + Math.Max(0, edge.Fall - Step.MaxWalk) * Walk.CarefulDrop + (edge.Jumped ? Walk.CarefulJump : 0))
              * Walk.Straight / searches.BlocksPerCell);

    private (int, int, int) Ahead(WalkPlace place, (int, int, int) rank) =>
        ahead is { } goal ? (rank.Item1 + (int)(place.Cell.DistanceTo(goal.Cell) * LeastPerCell), rank.Item2, rank.Item3) : rank;

    private (int, int, int) Rank(Node node) => aim switch
    {
        WalkAim.Reach => (node.Blocks, node.Distance, node.Deficit),
        WalkAim.Comfort => (node.Deficit, node.Distance, node.Blocks),
        _ => (node.Distance, node.Blocks, node.Deficit),
    };

    private WalkCost Cost(Node node) =>
        new((int)Math.Round(node.Walked.Hundredths * searches.BlocksPerCell / 100.0), node.Blocks, node.Walked.Falls, node.Walked.Greatest);

    private record struct Node(int Came, int Distance, int Blocks, int Deficit, Walked Walked, bool Met, bool Settled);

    private readonly record struct Walked(int Hundredths, int Falls, int Greatest)
    {
        public Walked Then(WalkEdge edge) => edge.Fall > Step.MaxSafeFall
            ? new(Hundredths + edge.Hundredths, Falls + 1, Math.Max(Greatest, edge.Fall)) : this with { Hundredths = Hundredths + edge.Hundredths };
    }
}
