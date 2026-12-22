using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria a tree is asked before it is laid and again on the finished map.</summary>
public static class TreeCriteria
{
    /// <summary>The fewest columns from a tree's foot to a goal's structure.</summary>
    public const int GoalLeast = 5;

    /// <summary>The fewest columns from a tree's foot to a goal's marker.</summary>
    public const int GoalMarkerLeast = 10;

    /// <summary>The fewest columns from a tree's foot to what the map is played with.</summary>
    public const int KeptClearLeast = 3;

    /// <summary>The fewest columns from a tree's foot to a road.</summary>
    public const int RoadLeast = 3;

    /// <summary>The fewest columns from a tree's foot to a house.</summary>
    public const int HouseLeast = 2;

    /// <summary>The fewest columns between two things that may not share one.</summary>
    public const int ApartLeast = 1;

    /// <summary>A tree stands clear of a goal's structure.</summary>
    public static readonly Criterion TreeOffGoal = Off("treeOffGoal", "A tree's foot keeps the limit from a goal's structure.",
        PlayRegions.Goal, nameof(GoalLeast), GoalLeast, ObjectiveRules.PropInClearance);

    /// <summary>A tree stands clear of a goal's marker.</summary>
    public static readonly Criterion TreeOffGoalMarker = Off("treeOffGoalMarker", "A tree's foot keeps the limit from a goal's marker.",
        PlayRegions.GoalMarker, nameof(GoalMarkerLeast), GoalMarkerLeast, ObjectiveRules.PropInClearance);

    /// <summary>A tree stands clear of a spawn and its protection.</summary>
    public static readonly Criterion TreeOffSpawnGround = Off("treeOffSpawnGround", "A tree's foot keeps the limit from a spawn and its protection.",
        PlayRegions.SpawnGround, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of a wool, its protection and its monuments.</summary>
    public static readonly Criterion TreeOffWoolGround = Off("treeOffWoolGround",
        "A tree's foot keeps the limit from a wool, its protection and its monuments.",
        PlayRegions.WoolGround, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands outside the lane in front of a door.</summary>
    public static readonly Criterion TreeOffDoorApproach = Off("treeOffDoorApproach", "A tree's foot stands outside the lane in front of a room's door.",
        PlayRegions.DoorApproach, nameof(ApartLeast), ApartLeast, DressingRules.KeptClear);

    /// <summary>A tree stands outside a shape marked as kept clear.</summary>
    public static readonly Criterion TreeOffKeptClear = Off("treeOffKeptClear", "A tree's foot stands outside every shape marked as kept clear.",
        PlayRegions.KeptClear, nameof(ApartLeast), ApartLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of the rooms, walls and goals.</summary>
    public static readonly Criterion TreeOffGamePieces = Off("treeOffGamePieces", "A tree's foot keeps the limit from every piece the match is played with.",
        BuildStages.GamePieces, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of an item spawner's pad.</summary>
    public static readonly Criterion TreeOffSpawner = Off("treeOffSpawner", "A tree's foot keeps the limit from an item spawner's pad.",
        PieceKinds.Spawner, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of an enclosure's blocks over the ground.</summary>
    public static readonly Criterion TreeOffEnclosure = Off("treeOffEnclosure", "A tree's foot keeps the limit from an enclosure's open blocks.",
        PieceKinds.Enclosure, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands clear of a schematic.</summary>
    public static readonly Criterion TreeOffSchematic = Off("treeOffSchematic", "A tree's foot keeps the limit from a schematic.",
        PieceKinds.Schematic, nameof(KeptClearLeast), KeptClearLeast, DressingRules.KeptClear);

    /// <summary>A tree stands in no water or lava.</summary>
    public static readonly Criterion TreeOffFluid = Off("treeOffFluid", "A tree's foot stands in no column of a fluid.",
        PieceKinds.Fluid, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands outside every house.</summary>
    public static readonly Criterion TreeOutsideHouse = Off("treeOutsideHouse", "A tree's foot stands in no column of a house.",
        PieceKinds.House, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands on no boulder.</summary>
    public static readonly Criterion TreeOffBoulder = Off("treeOffBoulder", "A tree's foot stands in no column of a boulder.",
        PieceKinds.Boulder, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands on no chest.</summary>
    public static readonly Criterion TreeOffChest = Off("treeOffChest", "A tree's foot stands in no column of a chest.",
        PieceKinds.Chest, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands on no road.</summary>
    public static readonly Criterion TreeOffPaving = Off("treeOffPaving", "A tree's foot stands in no column of a road.",
        StampParts.Paving, nameof(ApartLeast), ApartLeast, DressingRules.GroundTaken);

    /// <summary>A tree stands back from a road.</summary>
    public static readonly Criterion TreeBackFromRoad = Off("treeBackFromRoad", "A tree's foot keeps the limit from a road.",
        StampParts.Paving, nameof(RoadLeast), RoadLeast, DressingRules.RoadStandoff);

    /// <summary>A tree stands back from a house.</summary>
    public static readonly Criterion TreeBackFromHouse = Off("treeBackFromHouse", "A tree's foot keeps the limit from a house.",
        PieceKinds.House, nameof(HouseLeast), HouseLeast, DressingRules.KeptClear);

    /// <summary>A tree shares no block and no block face with another tree.</summary>
    public static readonly Criterion TreesApart = new("treesApart", CriteriaGroups.Pieces, "A tree shares no block and no block face with another tree.",
        Subject.Each(PieceKinds.Tree), "distance touching", Severity.Decline, [], Against: PieceKinds.Tree, Alias: DressingRules.TreesTouch);

    /// <summary>The ground under a tree's trunk is soil.</summary>
    public static readonly Criterion TreeOnSoil = Criterion.Complaint("treeOnSoil", CriteriaGroups.Pieces, "The ground under a tree's trunk is soil.", Subject.Each(PieceKinds.Tree), null)
        with { Alias = DressingRules.TreeOnBareGround };

    private static readonly IReadOnlyList<Criterion> Distances =
    [
        TreeOffGoal, TreeOffGoalMarker, TreeOffSpawnGround, TreeOffWoolGround, TreeOffDoorApproach, TreeOffKeptClear, TreeOffGamePieces,
        TreeOffSpawner, TreeOffEnclosure, TreeOffSchematic, TreeOffFluid, TreeOutsideHouse, TreeOffBoulder, TreeOffChest, TreeOffPaving,
        TreeBackFromRoad, TreeBackFromHouse,
    ];

    /// <summary>Every tree criterion, in the order they are asked.</summary>
    public static readonly IReadOnlyList<Criterion> All = [.. Distances, TreesApart, TreeOnSoil];

    /// <summary>Every tree criterion <paramref name="tree"/> fails, in the order they are asked.</summary>
    internal static IEnumerable<Judgement> Failing(Space space, Piece tree)
    {
        var foot = new Subject(tree.Id, StampParts.Foot);
        IReadOnlyList<(int X, int Y, int Z)> blocks =
            [.. foot.BlocksIn(space.Record).OrderBy(column => column.Key).Select(column => (column.Key.X, column.Value.Lowest, column.Key.Z))];
        if (blocks.Count == 0) yield break;
        foreach (var criterion in Distances)
        {
            var limit = criterion.Limits[0];
            if (Distance.Across(space, foot, criterion.Against!, (int)limit.Low!.Value - 1) is not { } near) continue;
            yield return Fails(criterion, blocks, $"{near.Columns} {limit.Unit} from {near.Piece?.ToString() ?? criterion.Against} "
                + $"at ({near.At.X}, {near.At.Z}), {limit.Words}") with { Against = near.Piece ?? Subject.Region(criterion.Against!), Measured = near.Columns, Edit = Moved(space, criterion, tree) };
        }
        if (Distance.Touching(space, tree.Id, TreesApart.Against!) is { } met)
            yield return Fails(TreesApart, [met.At], $"it meets {met.Piece} there") with { Against = met.Piece };
        if (Under(space, tree) is { } ground && !Blocks.RootsATree(ground.Id))
            yield return Fails(TreeOnSoil, [ground.At], $"it stands on {Blocks.Name(ground.Id, ground.Data)}");

        Judgement Fails(Criterion criterion, IReadOnlyList<(int X, int Y, int Z)> at, string says) =>
            criterion.Fails(tree.Id, at, says);
    }

    /// <summary>Every tree criterion failed on the finished map, once a tree however many of its images fail it.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space) =>
    [
        .. space.Record.Pieces.Where(piece => piece.Id.Kind == PieceKinds.Tree).SelectMany(tree => Failing(space, tree))
            .DistinctBy(judgement => (judgement.Criterion, judgement.Subject.Thing().Unit)),
    ];

    private static Criterion Off(string name, string asks, string against, string limit, int least, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, Subject.Each(PieceKinds.Tree, StampParts.Foot), "distance across", Severity.Decline,
            [Limit.Least(limit, least, "columns")], Against: against, Alias: alias);

    private static (int Id, int Data, (int X, int Y, int Z) At)? Under(Space space, Piece tree)
    {
        var (x, z) = tree.Placement.Frame.Origin;
        if (space.World is not { } world || !space.Record.BlocksOf(tree.Id).TryGetValue((x, z), out var trunk)) return null;
        var before = space.Record.Before;
        var y = trunk.Lowest;
        while (y < CourseSet.Height && Stands(y)) y++;
        while (y >= 0 && !Stands(y)) y--;
        if (y < 0) return null;
        var (id, data) = world.GetBlock(x, y, z);
        return (id, data, (x, y, z));

        bool Stands(int course) => world.GetBlock(x, course, z).Id != Blocks.Air
            && before.BlockAt(x, course, z)?.Piece is var held && held != tree.Id && held?.Kind != PieceKinds.Flora;
    }

    private static DocumentEdit? Moved(Space space, Criterion criterion, Piece tree)
    {
        if (tree.Id.Image != 0 || Extent.Box(space.Record, tree.Id) is not { } box) return null;
        var holding = space.Holding(criterion.Against!, CourseSet.Span(box.MinY, box.LastY));
        var least = (int)criterion.Limits[0].Low!.Value;
        var foot = Columns.Of(space.Record.BlocksOf(tree.Id, StampParts.Foot).Keys.Select(cell => (Column)cell));
        var moves = new[] { Side.South, Side.North, Side.East, Side.West }.Select(side =>
        {
            var (moved, to) = (foot, tree.Placement.Frame.Origin);
            for (var by = 1; by <= least + 1; by++)
            {
                var (dx, dz) = side.Outward();
                (moved, to) = (moved.Shifted(dx, dz), to.Shifted(dx, dz));
                if (Distance.Across([.. moved], holding, least - 1) is null) return (Side: side, By: by, To: to);
            }
            return (Side: side, By: int.MaxValue, To: to);
        });
        var nearest = moves.MinBy(move => move.By);
        return nearest.By == int.MaxValue ? null
            : DocumentEdit.Of(DocumentNames.Layout, $"dressing.props[{tree.Id.Unit}]", DocumentEdit.Move, new { x = nearest.To.X, z = nearest.To.Z },
                $"move `dressing.props[{tree.Id.Unit}]` {Wording.Count(nearest.By, "block")} {nearest.Side.ToString().ToLowerInvariant()} "
                + $"to ({nearest.To.X}, {nearest.To.Z})");
    }
}
