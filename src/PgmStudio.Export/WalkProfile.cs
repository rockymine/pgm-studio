using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using System.Text;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Export;

/// <summary>
/// A walked route's own profile, read off nothing but the route itself and the provenance the world was
/// built with — the half `WalkRender` draws as a picture, answered instead as facts a caller subtracts: the
/// steps that are not a plain walk, and what stands beside the route.
/// </summary>
public static class WalkProfile
{
    /// <summary>One step of a route that is not a plain walk — a scramble, a barrier, a drop, or the climb onto
    /// or off a stated wall: the cell it lands on, the signed rise from the place before it, and its word.</summary>
    public readonly record struct Event(int X, int Z, int Rise, string Word);

    /// <summary>The word for a step onto or off a wall's claim, which the worst step leaves out.</summary>
    public const string WallWord = ThingKinds.Wall;

    /// <summary>The steps of a route that are not a plain walk, and their totals: how many climbed, how
    /// many fell, and the largest in either direction that is not a stated wall — zero where the route never
    /// left a walk — and the steepest climb over a stretch of the route (<see cref="WalkGrade.Steepest"/>).</summary>
    public sealed record Profile(IReadOnlyList<Event> Events, int Rises, int Falls, int WorstStep, WalkClimb? Climb);

    /// <summary>The profile of <paramref name="path"/> over the world <paramref name="provenance"/> records:
    /// its events and their totals, a cell <paramref name="blocksPerCell"/> blocks across.</summary>
    public static Profile Of(WalkPath path, WorldProvenance provenance, int blocksPerCell)
    {
        var events = Events(path, provenance);
        var ground = events.Where(step => step.Word != WallWord).ToList();
        return new Profile(events, events.Count(step => step.Rise > 0), events.Count(step => step.Rise < 0),
            ground.Count == 0 ? 0 : ground.Max(step => Math.Abs(step.Rise)),
            WalkGrade.Steepest(path.Places, blocksPerCell));
    }

    /// <summary>Every step of <paramref name="path"/> that is not a plain walk, in route order.</summary>
    public static IReadOnlyList<Event> Events(WalkPath path, WorldProvenance provenance)
    {
        var events = new List<Event>();
        for (var i = 1; i < path.Places.Count; i++)
        {
            var word = StepWordAt(path, i, provenance);
            if (word != "walk")
                events.Add(new Event(path.Places[i].X, path.Places[i].Z, path.Places[i].Y - path.Places[i - 1].Y, word));
        }
        return events;
    }

    /// <summary>The word for the step into place <paramref name="index"/>: <see cref="Step.Word"/>'s, or
    /// <see cref="WallWord"/> where a step that leaves a walk lands on or leaves a <c>wall</c> claim.</summary>
    private static string StepWordAt(WalkPath path, int index, WorldProvenance provenance)
    {
        var (before, here) = (path.Places[index - 1], path.Places[index]);
        var word = Step.Word(here.Y - before.Y);
        if (word == "walk") return word;
        return IsWall(here) || IsWall(before) ? WallWord : word;

        bool IsWall(WalkPlace place) => provenance.ClaimAt(place.X, place.Y - 1, place.Z)?.Owner?.Kind == ThingKinds.Wall;
    }

    /// <summary>One thing the provenance record names within a stated distance of a route: the claim, the
    /// first cell it was met at, and that cell's distance to the nearest cell the route passes
    /// through.</summary>
    public readonly record struct Neighbour(StampId Owner, int X, int Z, int Distance);

    /// <summary>The claims a player meets standing beside a route: a wall, a wool room's redstone line, an
    /// iron cube, a spawn, a wool, a destroyable, a core, a control point, a house, a tree, a boulder, a
    /// chest and a fluid.</summary>
    private static readonly HashSet<string> StandingKinds =
    [
        ThingKinds.Wall, ThingKinds.RedstoneLine, ThingKinds.IronCube, ThingKinds.Spawn, ThingKinds.WoolRoom,
        ThingKinds.Destroyable, ThingKinds.Core, ThingKinds.ControlPoint, ThingKinds.House, ThingKinds.Tree,
        ThingKinds.Boulder, ThingKinds.Chest, ThingKinds.Fluid,
    ];


    /// <summary>Every distinct thing the provenance record names within <paramref name="radius"/> cells
    /// (Chebyshev) of any cell <paramref name="path"/> passes through — the nearest such cell for each one,
    /// and its distance. Empty at a radius of zero or less.</summary>
    public static IReadOnlyList<Neighbour> Beside(WalkPath path, WorldProvenance provenance, int radius)
    {
        if (radius <= 0) return [];

        var distance = new Dictionary<(int X, int Z), int>();
        foreach (var (ring, near) in Columns.Of(path.Cells.Select(column => (Geom.Column)column)).Rings(radius).Select((ring, near) => (ring, near)))
            foreach (var column in ring) distance[(column.X, column.Z)] = near;

        var found = new Dictionary<StampId, Neighbour>();
        foreach (var (cell, near) in distance.OrderBy(entry => entry.Value)
                                              .ThenBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z))
        {
            foreach (var claim in provenance.StackAt(cell.X, cell.Z))
                if (claim.Owner is { } owner && StandingKinds.Contains(owner.Kind) && !found.ContainsKey(owner))
                    found[owner] = new Neighbour(owner, cell.X, cell.Z, near);
        }
        return [.. found.Values.OrderBy(n => n.Distance).ThenBy(n => n.Owner.Kind).ThenBy(n => n.Owner.Unit)];
    }

    /// <summary>The route as characters: its own numbers, a station at every place it stood with the word and
    /// the signed step where it left a walk, the totals, and what stands beside it.</summary>
    public static string Render(WalkPlace from, WalkPlace to, string aim, WalkPath path, Profile profile,
        IReadOnlyList<Neighbour> beside, WorldProvenance provenance)
    {
        var text = new StringBuilder();
        text.Append($"ROUTE ({from.X}, {from.Z}) -> ({to.X}, {to.Z}) aim {aim}: {path.Cost.Distance} blocks, "
            + $"{path.Cost.Blocks} placed, {path.Cost.Drops} drop(s), worst drop {path.Cost.WorstDrop}\n");

        text.Append("  place            y   step\n");
        for (var i = 0; i < path.Places.Count; i++)
        {
            var place = path.Places[i];
            text.Append("  ").Append($"({place.X}, {place.Z})".PadRight(16)).Append(place.Y.ToString().PadLeft(4));
            if (i > 0)
            {
                var word = StepWordAt(path, i, provenance);
                if (word != "walk") text.Append("   ").Append(word).Append(' ').Append(Signed(place.Y - path.Places[i - 1].Y));
            }
            text.Append('\n');
        }

        text.Append($"rises {profile.Rises}, falls {profile.Falls}, worst step {profile.WorstStep}: ");
        text.Append(profile.Events.Count == 0
            ? "walked end to end"
            : string.Join("; ", profile.Events.Select(step => $"{step.Word} {Signed(step.Rise)} at ({step.X}, {step.Z})")));
        text.Append('\n');
        text.Append(WalkGrade.Describe(profile.Climb)).Append('\n');

        if (beside.Count > 0)
            text.Append("beside: ").Append(string.Join(", ",
                beside.Select(near => $"{Named(near.Owner)} at ({near.X}, {near.Z}) d{near.Distance}")))
                .Append('\n');

        return text.ToString();
    }

    /// <summary>The unreached answer, for a route the ground does not join.</summary>
    public static string RenderUnreachable(WalkPlace from, WalkPlace to, string aim) =>
        $"ROUTE ({from.X}, {from.Z}) -> ({to.X}, {to.Z}) aim {aim}: unreachable\n";

    private static string Signed(int value) => value >= 0 ? $"+{value}" : value.ToString();

    /// <summary>A claim as a reader names it — <c>kind unit</c>, with <c>#image</c> where it is an orbit image
    /// rather than the authored unit itself.</summary>
    private static string Named(StampId owner) =>
        owner.Image == 0 ? $"{owner.Kind} {owner.Unit}" : $"{owner.Kind} {owner.Unit}#{owner.Image}";
}
