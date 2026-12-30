using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>Where a way of one width and height may go.</summary>
/// <param name="Free">The places in a free square.</param>
/// <param name="Ridges">The narrow tops that drop on both sides.</param>
public sealed record WalkShape(HashSet<WalkPlace> Free, HashSet<WalkPlace> Ridges);

/// <summary>Which places a way may pass when it must be wide and high.</summary>
public static class WalkWidth
{
    /// <summary>How near an end of a way no width is asked: doors are narrower.</summary>
    public const int Allowed = 8;

    /// <summary>How far to each side the ground must drop for a narrow place to be climbed.</summary>
    public const int RidgeReach = 4;

    /// <summary>How many blocks down that drop goes at least.</summary>
    public const int RidgeDrop = 2;

    /// <summary>The places lying in a square <paramref name="wide"/> across with steps of one block and <paramref name="high"/> open blocks.</summary>
    public static HashSet<WalkPlace> Free(WalkGround ground, int wide, int high)
    {
        var free = new HashSet<WalkPlace>();
        foreach (var corner in ground.Passable)
            if (ground.ClearAbove(corner) >= high && Square(ground, corner, wide, high) is { } square) free.UnionWith(square);
        return free;
    }

    /// <summary>The widest free square through <paramref name="place"/>, up to <paramref name="most"/> blocks, or 0 where it has no room.</summary>
    public static int Across(WalkGround ground, WalkPlace place, int high, int most)
    {
        var across = 0;
        while (across < most && InSquare(ground, place, across + 1, high)) across++;
        return across;
    }

    private static bool InSquare(WalkGround ground, WalkPlace place, int wide, int high)
    {
        var first = place.Cell.Shifted(1 - wide, 1 - wide);
        return ColumnRect.FromSize(first.X, first.Z, wide, wide).Cells()
            .Where(cell => ground.Stacks.ContainsKey(cell))
            .SelectMany(cell => ground.Stacks[cell])
            .Any(corner => ground.ClearAbove(corner) >= high && Square(ground, corner, wide, high) is { } square && square.Contains(place));
    }

    private static IEnumerable<WalkPlace>? Square(WalkGround ground, WalkPlace corner, int wide, int high)
    {
        var cells = ColumnRect.FromSize(corner.X, corner.Z, wide, wide);
        var chosen = new Dictionary<Column, (WalkPlace Place, int Level)> { [corner.Cell] = (corner, corner.Y) };
        var queue = new Queue<Column>([corner.Cell]);
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            var level = chosen[cell].Level;
            foreach (var next in cell.Beside())
            {
                if (!cells.Contains(next)) continue;
                if (chosen.TryGetValue(next, out var held))
                {
                    if (Math.Abs(held.Level - level) > Player.Step) return null;
                    continue;
                }
                if (ground.Nearest(next, level) is not { } place || ground.ClearAbove(place) < high) return null;
                var bridged = !ground.Ground.Contains(place);
                if (!bridged && Math.Abs(place.Y - level) > Player.Step) return null;
                chosen[next] = (place, bridged ? level : place.Y);
                queue.Enqueue(next);
            }
        }
        return chosen.Count == wide * wide ? chosen.Values.Select(held => held.Place) : null;
    }

    /// <summary>Whether a step rises over a block or falls further than a player falls unharmed.</summary>
    public static bool TooFar(WalkPlace from, WalkPlace to) => to.Y - from.Y > Player.Step || from.Y - to.Y > Player.SafeFall;

    /// <summary>Whether the ground drops on both sides of <paramref name="place"/>, as on a wall, a fence or a ridge.</summary>
    public static bool Ridge(WalkGround ground, WalkPlace place) =>
        Drops(ground, place, Side.East) && Drops(ground, place, Side.West) || Drops(ground, place, Side.North) && Drops(ground, place, Side.South);

    private static bool Drops(WalkGround ground, WalkPlace place, Side side) =>
        Enumerable.Range(1, RidgeReach).Any(steps => ground.Nearest(place.Cell.Toward(side, steps), place.Y) is { } below && below.Y <= place.Y - RidgeDrop);

    /// <summary>The places of <paramref name="ground"/> a way <paramref name="wide"/> across passes and those it climbs.</summary>
    public static WalkShape Shape(WalkGround ground, int wide, int high)
    {
        var free = Free(ground, wide, high);
        return new WalkShape(free, ground.Ground.Where(place => !free.Contains(place) && ground.ClearAbove(place) >= high && Ridge(ground, place)).ToHashSet());
    }

    /// <summary>The ground a way of that width and height may take.</summary>
    public static WalkGround Narrowed(WalkGround ground, int wide, int high, IReadOnlyCollection<WalkPlace> ends) =>
        wide <= 1 && high <= Player.Height ? ground : Narrowed(ground, Shape(ground, wide, high), wide, high, ends);

    /// <summary>The same ground for places already shaped by <see cref="Shape"/>.</summary>
    public static WalkGround Narrowed(WalkGround ground, WalkShape shape, int wide, int high, IReadOnlyCollection<WalkPlace> ends)
    {
        if (wide <= 1 && high <= Player.Height) return ground;
        bool Near(WalkPlace place) => ends.Any(end => end.Cell.StepsTo(place.Cell) <= Allowed);
        bool Loose(WalkPlace place) => shape.Ridges.Contains(place) || Near(place);
        return ground.Narrowed(place => shape.Free.Contains(place) || Loose(place)) with
        {
            Jumps = false,
            Breakable = null,
            Barred = (from, to) => TooFar(from, to) && !Loose(from) && !Loose(to)
                && ground.Ground.Contains(from) && ground.Ground.Contains(to),
        };
    }
}
