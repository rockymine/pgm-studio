using PgmStudio.Pgm.Boards;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that an approach wall is crossed, never walked round, and stands apart from the wool room it guards.</summary>
public static class WallCriteria
{
    /// <summary>No ground a player stands on runs past either end of an approach wall.</summary>
    public static readonly Criterion WallNotRounded = Criterion.Complaint("wallNotRounded",
        "No ground a player stands on runs past either end of an approach wall.", ThingKinds.Wall, null) with { Rule = BoardRules.WallAtJunction };

    /// <summary>An approach wall shares no face with a wool room.</summary>
    public static readonly Criterion WallApartFromWoolRoom = new("wallApartFromWoolRoom",
        "An approach wall shares no face with a wool room.", ThingKinds.Wall, "distance beside", Severity.Refusal, Rule: BoardRules.WallOnWoolRoom);

    /// <summary>Every wall criterion: a wall rounded is a complaint, a wall against a wool room a refusal.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WallNotRounded, WallApartFromWoolRoom];

    /// <summary>Every approach wall at fault, with the ground past its ends or its blocks beside a wool room.</summary>
    public static IReadOnlyList<Judgement> Judge(WorldProvenance record, WalkGround ground)
    {
        var faults = new List<Judgement>();
        var rooms = Subject.Columns(record, ThingKinds.WoolRoom);
        var walls = Subject.Things(record, ThingKinds.Wall);
        foreach (var wall in walls)
        {
            var blocks = record.BlocksOf(wall);
            if (blocks.Count == 0) continue;
            var alongX = blocks.Keys.Max(cell => cell.X) - blocks.Keys.Min(cell => cell.X)
                >= blocks.Keys.Max(cell => cell.Z) - blocks.Keys.Min(cell => cell.Z);
            var (low, high) = (blocks.Values.Min(courses => courses.Lowest), blocks.Values.Max(courses => courses.Highest));
            var past = Ends(blocks.Keys.ToHashSet(), alongX)
                .Where(ground.Stacks.ContainsKey)
                .SelectMany(cell => ground.Stacks[cell])
                .Where(place => place.Y >= low && place.Y <= high + 1)
                .Select(place => (place.X, place.Y - 1, place.Z)).ToList();
            if (past.Count > 0) faults.Add(WallNotRounded.Fails(wall.ToString(), past));
            var touching = Distance.Beside(record, wall, rooms).Select(cell => (cell.X, blocks[cell].Lowest, cell.Z)).ToList();
            if (touching.Count > 0) faults.Add(WallApartFromWoolRoom.Fails(wall.ToString(), touching));
        }
        return faults;
    }

    private static IEnumerable<(int X, int Z)> Ends(IReadOnlySet<(int X, int Z)> cells, bool alongX)
    {
        var (first, last) = alongX
            ? (cells.Min(cell => cell.X), cells.Max(cell => cell.X))
            : (cells.Min(cell => cell.Z), cells.Max(cell => cell.Z));
        foreach (var cell in cells)
        {
            var at = alongX ? cell.X : cell.Z;
            if (at == first) yield return alongX ? (cell.X - 1, cell.Z) : (cell.X, cell.Z - 1);
            if (at == last) yield return alongX ? (cell.X + 1, cell.Z) : (cell.X, cell.Z + 1);
        }
    }
}
