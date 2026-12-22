using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that an approach wall is crossed, never walked round, and stands apart from the wool room it guards.</summary>
public static class WallCriteria
{
    /// <summary>No ground a player stands on runs past either end of an approach wall.</summary>
    public static readonly Criterion WallNotRounded = Criterion.Complaint("wallNotRounded", CriteriaGroups.Zones,
        "No ground a player stands on runs past either end of an approach wall.", Subject.Each(PieceKinds.Wall), null) with { Alias = BoardRules.WallAtJunction };

    /// <summary>An approach wall shares no face with a wool room.</summary>
    public static readonly Criterion WallApartFromWoolRoom = new("wallApartFromWoolRoom", CriteriaGroups.Zones,
        "An approach wall shares no face with a wool room.", Subject.Each(PieceKinds.Wall), "standsApartFrom", Severity.Refusal, [],
        Against: PieceKinds.WoolRoom, Alias: BoardRules.WallOnWoolRoom);

    /// <summary>Every wall criterion: a wall rounded is a complaint, a wall against a wool room a refusal.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WallNotRounded, WallApartFromWoolRoom];

    /// <summary>Every approach wall at fault, with the ground past its ends.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        if (space is not { Ground: { } ground, Record: var record }) return [];
        var faults = new List<Judgement>();
        var walls = Subject.Things(record, PieceKinds.Wall);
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
            if (past.Count > 0) faults.Add(WallNotRounded.Fails(wall, past));
        }
        return faults;
    }

    private static IEnumerable<(int X, int Z)> Ends(IReadOnlySet<(int X, int Z)> cells, bool alongX)
    {
        var run = Columns.Of(cells.Select(column => (Column)column));
        var outward = alongX ? new[] { Side.West, Side.East } : [Side.North, Side.South];
        return outward.SelectMany(side => side.Outward() is var (dx, dz) ? run.Shifted(dx, dz).Except(Columns.Of(run.Bounds)) : Columns.Empty)
            .Select(column => ((int X, int Z))column);
    }
}
