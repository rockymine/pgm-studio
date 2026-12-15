using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Playability;

/// <summary>What stands in a space: how many blocks of it there are and which of them hold a block a body does
/// not pass through.</summary>
/// <param name="Space">How many blocks the space holds, the goal's own box left out.</param>
/// <param name="Blocks">Every block in it that stands in a player's way.</param>
public sealed record Crowd(int Space, IReadOnlyList<(int X, int Y, int Z)> Blocks)
{
    /// <summary>The share of the space that holds a block.</summary>
    public double Share => Space == 0 ? 0 : (double)Blocks.Count / Space;
}

/// <summary>
/// The space round a location or a goal, and what stands in it. The space round a location is a box
/// <see cref="Radius"/> blocks out on every side and <see cref="Height"/> blocks high from the player's feet,
/// so the ground under the player is never in it and a wall, a slope or a tree beside the way is. The space round
/// a goal is its box widened by the same radius, from the feet of the location it is reached at to its top, with
/// the goal's own blocks left out. Both are one question asked of two boxes, so a goal's surroundings and a
/// player's are measured alike.
/// </summary>
public static class Crowding
{
    /// <summary>How far out round a location or a goal the space reaches, in blocks.</summary>
    public const int Radius = 4;

    /// <summary>How high above a player's feet the space round a location reaches, in blocks.</summary>
    public const int Height = 3;

    /// <summary>What stands in <paramref name="space"/>, leaving out <paramref name="hollow"/>.
    /// <paramref name="stands"/> names the blocks a body does not pass through.</summary>
    public static Crowd In(BlockCuboid space, Func<int, int, int, bool> stands, BlockCuboid? hollow = null)
    {
        var blocks = new List<(int X, int Y, int Z)>();
        var count = 0;
        for (var x = space.MinX; x < space.MaxX; x++)
        for (var y = space.MinY; y < space.MaxY; y++)
        for (var z = space.MinZ; z < space.MaxZ; z++)
        {
            if (hollow is { } kept && kept.Contains(x, y, z)) continue;
            count++;
            if (stands(x, y, z)) blocks.Add((x, y, z));
        }
        return new Crowd(count, blocks);
    }

    /// <summary>The space round a player standing at <paramref name="place"/>.</summary>
    public static BlockCuboid Round(WalkPlace place) =>
        BlockCuboid.FromLast(place.X - Radius, place.Y, place.Z - Radius, place.X + Radius, place.Y + Height - 1, place.Z + Radius);

    /// <summary>The space round a goal's box reached at <paramref name="seat"/>.</summary>
    public static BlockCuboid Round(BlockCuboid box, WalkPlace seat) =>
        BlockCuboid.FromLast(box.MinX - Radius, Math.Min(seat.Y, box.MinY), box.MinZ - Radius, box.LastX + Radius,
            Math.Max(box.LastY, seat.Y + Height - 1), box.LastZ + Radius);

    /// <summary>The crowding of a goal and of every way to it as lines of text, each naming the build step whose
    /// blocks crowd the goal most.</summary>
    public static IEnumerable<string> Describe(GoalRead read, Func<int, int, int, string?> causeAt)
    {
        if (read.Crowd is { } goal)
            yield return $"  within {Radius} blocks of the box: {Percent(goal.Share)} of {goal.Space} blocks of space "
                         + "hold a block"
                         + (GoalSight.MostlyBy(causeAt, goal.Blocks) is { } most
                             ? $", mostly by {most.Step}, such as ({most.Block.X}, {most.Block.Y}, {most.Block.Z})"
                             : "");
        foreach (var way in read.Journeys)
        {
            var worst = way.MostCrowded;
            yield return $"  team '{way.Team}' way crowded {Percent(way.Crowded)} on average, most at "
                         + $"({worst.Place.X}, {worst.Place.Y}, {worst.Place.Z}) with {Percent(worst.Crowded)}";
        }
    }

    private static string Percent(double share) => $"{Math.Round(share * 100)} percent";
}
