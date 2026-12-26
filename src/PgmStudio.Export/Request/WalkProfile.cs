using PgmStudio.Build.Render;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using System.Text;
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
    /// <summary>A step that leaves a walk or crosses a stated wall: cell, signed difference, word.</summary>
    public readonly record struct Event(int X, int Z, int Difference, string Word);

    /// <summary>The word for a step onto or off a wall's claim, which the greatest difference leaves out.</summary>
    public const string WallWord = PieceKinds.Wall;

    /// <summary>The non-walk steps of a route, its counts and greatest difference, and its steepest climb.</summary>
    public sealed record Profile(IReadOnlyList<Event> Events, int Up, int Down, int GreatestDifference, WalkClimb? Climb);

    /// <summary>The profile of <paramref name="path"/> over the world <paramref name="provenance"/> records:
    /// its events and their totals, a cell <paramref name="blocksPerCell"/> blocks across.</summary>
    public static Profile Of(WalkPath path, WorldProvenance provenance, int blocksPerCell)
    {
        var steps = Enumerable.Range(1, Math.Max(0, path.Places.Count - 1))
            .Select(index => (Difference: path.Places[index].Y - path.Places[index - 1].Y, Word: StepWordAt(path, index, provenance)))
            .ToList();
        var all = LineHeights.Count(steps.Select(step => step.Difference));
        var ground = LineHeights.Count(steps.Where(step => step.Word != WallWord).Select(step => step.Difference));
        return new Profile(Events(path, provenance), all.Up, all.Down, ground.Greatest,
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

        bool IsWall(WalkPlace place) => provenance.BlockAt(place.X, place.Y - 1, place.Z)?.Piece.Kind == PieceKinds.Wall;
    }

    /// <summary>One owner met near a route: the first cell it was met at and its distance to the route.</summary>
    public readonly record struct Neighbour(PieceId Owner, int X, int Z, int Distance);

    /// <summary>The claims a player meets standing beside a route: a wall, a wool room's redstone line, an
    /// iron cube, a spawn, a wool, a destroyable, a core, a control point, a house, a tree, a boulder, a
    /// chest and a fluid.</summary>
    private static readonly HashSet<string> StandingKinds =
    [
        PieceKinds.Wall, PieceKinds.RedstoneLine, PieceKinds.IronCube,
        PieceKinds.Destroyable, PieceKinds.Core, PieceKinds.ControlPoint, PieceKinds.House, PieceKinds.Tree,
        PieceKinds.Boulder, PieceKinds.Chest, PieceKinds.Fluid,
    ];


    /// <summary>Every piece recorded within <paramref name="radius"/> cells of the path, with its nearest cell and distance.</summary>
    public static IReadOnlyList<Neighbour> Beside(WalkPath path, WorldProvenance provenance, int radius)
    {
        if (radius <= 0) return [];

        var distance = new Dictionary<Column, int>();
        foreach (var (ring, near) in Columns.Of(path.Cells).Rings(radius).Select((ring, near) => (ring, near)))
            foreach (var column in ring) distance[(column.X, column.Z)] = near;

        var found = new Dictionary<PieceId, Neighbour>();
        foreach (var (cell, near) in distance.OrderBy(entry => entry.Value)
                                              .ThenBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z))
        {
            foreach (var piece in provenance.StackAt(cell.X, cell.Z).Select(held => provenance.WholePieceOf(held.Piece)))
                if (StandingKinds.Contains(piece.Kind)) found.TryAdd(piece, new Neighbour(piece, cell.X, cell.Z, near));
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
            + $"{path.Cost.Blocks} placed, {path.Cost.Falls} fall(s), greatest fall {path.Cost.GreatestFall}\n");

        text.Append($"  {WorldReadCatalog.Heights}\n");
        text.Append("  place            y   difference\n");
        for (var i = 0; i < path.Places.Count; i++)
        {
            var place = path.Places[i];
            text.Append("  ").Append($"({place.X}, {place.Z})".PadRight(16)).Append(place.Y.ToString().PadLeft(4));
            if (i > 0)
            {
                var word = StepWordAt(path, i, provenance);
                if (word != "walk") text.Append("   ").Append(LineHeights.Event(word, place.Y - path.Places[i - 1].Y));
            }
            text.Append('\n');
        }

        text.Append($"up {profile.Up}, down {profile.Down}, greatest difference {profile.GreatestDifference}: ");
        text.Append(profile.Events.Count == 0
            ? "walked end to end"
            : string.Join("; ", profile.Events.Select(step => $"{LineHeights.Event(step.Word, step.Difference)} at ({step.X}, {step.Z})")));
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

    private static string Named(PieceId owner) =>
        owner.Image == 0 ? $"{owner.Kind} {owner.Unit}" : $"{owner.Kind} {owner.Unit}#{owner.Image}";
}
