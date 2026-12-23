using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Measures;

/// <summary>A step from one place a player stands to the next.</summary>
/// <param name="From">The place left.</param>
/// <param name="To">The place stepped onto.</param>
public readonly record struct WalkStep(WalkPlace From, WalkPlace To)
{
    /// <summary>The blocks it climbs, or falls where negative.</summary>
    public int Height => To.Y - From.Y;
}

/// <summary>The steps a player takes along a way or off a stretch of ground, each with its height.</summary>
public static class Steps
{
    /// <summary>The steps along <paramref name="path"/> between places on the ground, without ladders and laid bridges.</summary>
    public static IEnumerable<WalkStep> Along(WalkPath path, WalkGround ground) =>
        path.Places.Zip(path.Places.Skip(1), (from, to) => new WalkStep(from, to))
            .Where(step => ground.Ground.Contains(step.From) && ground.Ground.Contains(step.To)
                && ground.LiftAt(step.From) is null && ground.LiftAt(step.To) is null);

    /// <summary>The steps from <paramref name="places"/> over their sides onto ground in other columns.</summary>
    public static IEnumerable<WalkStep> Off(IReadOnlyCollection<WalkPlace> places, WalkGround ground)
    {
        var own = places.Select(place => place.Cell).ToHashSet();
        return from place in places
               from beside in ((Column)place.Cell).Beside(Neighbours.Four)
               where !own.Contains(beside) && ground.Stacks.ContainsKey(beside)
               let stood = ground.Stacks[beside].Where(ground.Ground.Contains).ToList()
               where stood.Count > 0
               select new WalkStep(place, stood.MinBy(to => Math.Abs(to.Y - place.Y)));
    }

    /// <summary>The lowest highest step on a way to a place <paramref name="outside"/> takes, or null without one.</summary>
    /// <param name="ground">The ground walked over; no block is placed.</param>
    /// <param name="from">The place the way starts at.</param>
    /// <param name="outside">The places that end the way.</param>
    /// <param name="within">The places the way may cross, or null for all.</param>
    /// <param name="falls">Whether a step down counts like a step up.</param>
    public static int? LeastOut(WalkGround ground, WalkPlace from, Func<WalkPlace, bool> outside, Func<WalkPlace, bool>? within = null, bool falls = true)
    {
        if (!Leaves(int.MaxValue)) return null;
        var height = 0;
        while (!Leaves(height)) height++;
        return height;

        bool Leaves(int height) => OnFoot(ground, from, height, within, falls).Any(outside);
    }

    /// <summary>The places walked to without placing a block, no step taller than <paramref name="height"/>; falls as in <see cref="LeastOut"/>.</summary>
    public static IReadOnlySet<WalkPlace> OnFoot(WalkGround ground, WalkPlace from, int height, Func<WalkPlace, bool>? within = null, bool falls = true) =>
        Walk.Reached(from, ground, height, falls ? height : int.MaxValue, place => ground.Ground.Contains(place) && within?.Invoke(place) != false);
}
