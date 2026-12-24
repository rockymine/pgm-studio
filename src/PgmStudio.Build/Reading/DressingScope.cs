using PgmStudio.Build.Lay;
using PgmStudio.Build;
using PgmStudio.Criteria;
using PgmStudio.Minecraft;
using PgmStudio.Build.Dressing;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>
/// What the dressing pass needs from a map rather than from a world: what the author placed, how the map is
/// mirrored, and which cells nothing may be placed on.
///
/// <para>Unlike <see cref="TerrainThemeScope"/>, there is no scope to resolve here — a prop is not a recipe
/// applied to a footprint, it is a thing standing at a position, so reading it is reading a list. The work
/// that remains is the mask: everything the map is played through has to come back bare.</para>
/// </summary>
public static class DressingScope
{
    /// <summary>Everything the author placed. An empty list is what a map that never opened the phase carries,
    /// and it makes the pass a no-op.</summary>
    public static IReadOnlyList<PlacedProp> PropsOf(string layoutJson) => DocOf(layoutJson).Props;

    /// <summary>The whole dressing document a layout carries — the placements and the recipes they name.
    /// Where the <c>dressing</c> key sits inside a layout is stated here and nowhere else, so a caller that
    /// wants the registry as well as the props does not learn the shape a second time.</summary>
    public static DressingDoc DocOf(string layoutJson)
    {
        var dressing = SketchLayout.Parse(layoutJson)?.Dressing;
        return dressing is null ? DressingDoc.Empty : DressingJson.Deserialize(dressing.Value.GetRawText());
    }

    /// <summary>The water the layout's modifier stack made, with the bed each modifier states under its own water
    /// and the lowest floor of the ground the board built, which falling water reaches. Null where the stack made
    /// none.</summary>
    public static StackedWater? StackWaterOf(string layoutJson)
    {
        var layout = SketchLayout.Parse(layoutJson);
        var water = SketchRasterizer.WaterOf(layout);
        if (water.Count == 0) return null;
        var floor = SketchRasterizer.RasterizeColumns(layout).Min(column => column.YFloor);
        return new StackedWater(water, TerrainThemeScope.BedsOf(layout), Math.Max(0, floor));
    }

    /// <summary>The map's symmetry, as the dressing pass reads it: the fold every prop is turned through.</summary>
    public static Fold SymmetryOf(string layoutJson) => SketchLayout.Parse(layoutJson).Fold();

    /// <summary>Whether a step stamps a built piece, whose blocks no prop writes over.</summary>
    public static bool Stamps(BuildStep step) => step.Stage == BuildStages.GamePieces || step.Piece.Kind == PieceKinds.Spawner;

    /// <summary>The columns of each <see cref="PlayRegions"/> word on a map.</summary>
    /// <param name="standing">Where the pieces of the intent stand.</param>
    /// <param name="shells">The rooms the doors are read from.</param>
    /// <param name="keepClear">The columns of the shapes marked as kept clear.</param>
    /// <param name="enclosures">The underground sections of the map.</param>
    /// <param name="ground">Every column of ground, which its islands are read from.</param>
    /// <param name="laid">The ground the edges of wool rooms are read from, or null.</param>
    /// <param name="objects">The columns of the drawn objects.</param>
    public static IReadOnlyDictionary<string, Columns> Regions(Standing standing, RoomShells shells,
        IEnumerable<Column>? keepClear = null, IReadOnlyList<Enclosure>? enclosures = null, IEnumerable<Column>? ground = null, BuildGround? laid = null, Columns? objects = null)
    {
        var intent = standing.Intent;
        var wools = intent.Wools ?? [];
        var regions = new Dictionary<string, Columns>
        {
            [PlayRegions.SpawnGround] = Ground(intent.Spawns.SelectMany(spawn => spawn.Protection), intent.Spawns.Select(spawn => spawn.Point)),
            [PlayRegions.WoolGround] = Ground(wools.SelectMany(wool => wool.Protection),
                wools.SelectMany(wool => wool.Monuments.Select(monument => monument.Location).Prepend(wool.Spawn))),
            [PlayRegions.DoorApproach] = Approaches(standing, shells),
            [PlayRegions.KeptClear] = Columns.Of((keepClear ?? [])),
            [PlayRegions.Goal] = GoalStructures(standing),
            [PlayRegions.GoalMarker] = Ground([], (intent.Destroyables ?? []).Select(goal => goal.Anchor)
                .Concat((intent.Cores ?? []).Select(goal => goal.Anchor)).Concat((intent.ControlPoints ?? []).Select(goal => goal.Anchor))
                .Concat(FlagPosts(intent).Select(post => post.At))),
            [PlayRegions.EntryPlate] = Columns.Of((enclosures ?? []).SelectMany(enclosure => enclosure.Entries)
                .SelectMany(entry => entry.Place.Keys)),
            [PlayRegions.EnclosureVoid] = Columns.Of((enclosures ?? []).SelectMany(enclosure => enclosure.Void)),
            [PlayRegions.SharedGround] = TeamTerritory.Shared(ground ?? [], intent),
            [PlayRegions.DrawnObject] = objects ?? Columns.Of(Array.Empty<Column>()),
        };
        if (laid is not null) regions[PlayRegions.WoolEdge] = WoolLines.Edge(intent, laid);
        return regions;

        static Columns Ground(IEnumerable<RegionRing> areas, IEnumerable<Pt> points) =>
            areas.Ground().Union(Columns.Of(points.Select(point => Column.Holding(point.X, point.Z))));
    }

    /// <summary>The columns of ground a piece of one of <paramref name="kinds"/> holds the top block of or stands over.</summary>
    public static Columns Over(WorldProvenance record, IReadOnlyDictionary<Column, int> surfaceTop, params string[] kinds) =>
        Columns.Of(surfaceTop.Where(column => record.StackAt(column.Key.X, column.Key.Z)
            .Any(held => kinds.Contains(held.Piece.Kind) && held.Courses.Highest >= column.Value - 1)).Select(column => column.Key));

    /// <summary>What the dressing leaves bare and why, read from the map's regions and the build record.</summary>
    public static Func<int, int, KeepOut?> KeptClearAt(
        WorldProvenance record, IReadOnlyDictionary<Column, int> surfaceTop, MapIntent intent,
        IReadOnlyDictionary<string, Columns> regions, int margin = DressingLimits.KeptClearDistance)
    {
        var blocked = new Dictionary<Column, KeepOut>();

        void Keep(Columns columns, KeepOut why)
        {
            foreach (var (x, z) in columns.Grown(margin, Neighbours.Eight)) blocked[(x, z)] = why;
        }

        Keep(regions[PlayRegions.SpawnGround], KeepOut.Spawn);
        Keep(regions[PlayRegions.WoolGround], KeepOut.WoolRoom);
        // A destroyable and a core are deliberately absent from this mask. They are not ground the pass must
        // avoid — grass and flowers belong under a floating monument as much as anywhere — and what they do
        // ask for is a different and wider thing: see GoalGroundAt.

        var stated = intent.Structures is { } structures
            ? structures.Walls.Select(wall => wall.Stamp).Concat(structures.Chests.Select(chest => chest.Stamp))
                .Concat(structures.IronCubes.Select(cube => cube.Stamp)).Concat(structures.RedstoneLines.Select(line => line.Stamp))
                .ToHashSet()
            : [];
        foreach (var placed in record.ColumnsOf(stated)) Keep(Columns.Of(placed.Cells), KeepOut.Structure);

        // A shape that says it is not ground to dress, marked exactly and with no margin: the wall a road runs
        // through a gate of has to keep its own columns and not a two-block verge either side of them.
        foreach (var cell in regions[PlayRegions.KeptClear])
            blocked[cell] = KeepOut.Structure;

        var built = new HashSet<Column>();
        foreach (var (cell, top) in surfaceTop)
            if (top <= 1 || record.BlockAt(cell.X, top - 1, cell.Z) is { } block && Stamps(block.Laid))
                built.Add(cell);
        var pieces = Over(record, surfaceTop, PieceKinds.Object, PieceKinds.Enclosure);
        Keep(Columns.Of(built.Concat(pieces)), KeepOut.Beside);
        foreach (var cell in pieces) blocked[cell] = KeepOut.Piece;
        foreach (var cell in built) blocked[cell] = KeepOut.Built;
        foreach (var cell in Over(record, surfaceTop, PieceKinds.ControlPoint)) blocked[cell] = KeepOut.Structure;

        var approach = regions[PlayRegions.DoorApproach];
        return (x, z) => blocked.TryGetValue((x, z), out var why) ? why
            : approach.Contains(x, z) ? KeepOut.Approach
            : null;
    }

    /// <summary>The cells the map is played between: every spawn, wool room, monument, objective anchor and flag post.</summary>
    public static IReadOnlyList<Column> WaypointsOf(MapIntent intent)
    {
        var cells = new List<Column>();
        void At(double x, double z) => cells.Add(((int)Math.Floor(x), (int)Math.Floor(z)));

        foreach (var spawn in intent.Spawns) At(spawn.Point.X, spawn.Point.Z);
        foreach (var wool in intent.Wools ?? [])
        {
            At(wool.Spawn.X, wool.Spawn.Z);
            foreach (var monument in wool.Monuments) At(monument.Location.X, monument.Location.Z);
        }
        foreach (var destroyable in intent.Destroyables ?? []) At(destroyable.Anchor.X, destroyable.Anchor.Z);
        foreach (var core in intent.Cores ?? []) At(core.Anchor.X, core.Anchor.Z);
        foreach (var point in intent.ControlPoints ?? []) At(point.Anchor.X, point.Anchor.Z);
        foreach (var post in FlagPosts(intent)) At(post.At.X, post.At.Z);
        return [.. cells.Distinct()];
    }

    /// <summary>How many blocks round a goal's structure stay free of cover.</summary>
    public const int GoalClearance = PropCriteria.GoalLeast - 1;

    /// <summary>The columns of every goal's structure and the <see cref="GoalClearance"/> round it, where no cover hides a player.</summary>
    public static Func<int, int, bool> GoalGroundAt(IReadOnlyDictionary<string, Columns> regions) =>
        regions[PlayRegions.Goal].Grown(GoalClearance, Neighbours.Eight).Contains;

    private static Columns GoalStructures(Standing standing)
    {
        var intent = standing.Intent;
        var rects = new List<ColumnRect>();

        foreach (var destroyable in intent.Destroyables ?? [])
        {
            var (width, _, depth) = destroyable.Extent;
            rects.Add(Ground(standing.BoxOf(destroyable), destroyable.Anchor, width, depth));
        }
        foreach (var core in intent.Cores ?? [])
        {
            var (width, depth) = ObjectiveFootprint.Core(core.Size);
            rects.Add(Ground(standing.BoxOf(core), core.Anchor, width, depth));
        }
        foreach (var point in intent.ControlPoints ?? [])
        {
            var (width, depth) = ObjectiveFootprint.ControlPoint(point.Size);
            rects.Add(Ground(standing.PadOf(point), point.Anchor, width, depth));
        }
        foreach (var post in FlagPosts(intent))
            rects.Add(Ground(standing.BannerOf(post), post.At, 1, 1));

        return Columns.Of(rects);

        static ColumnRect Ground(BlockCuboid? stamped, Pt anchor, int width, int depth)
            => stamped is { } box ? box.Footprint : ObjectiveFootprint.Centred(anchor.X, anchor.Z, width, depth);
    }

    /// <summary>How many blocks from a goal's marker a tree, boulder or building stands at least.</summary>
    public const int GoalStandoff = PropCriteria.GoalMarkerLeast;

    /// <summary>How many blocks ahead of a spawn room's door stay clear of props.</summary>
    public const int SpawnApproach = 20;

    /// <summary>How many blocks ahead of a wool room's door stay clear of props.</summary>
    public const int WoolApproach = RoomFloor.AheadReach;

    /// <summary>The <see cref="PlayRegions.DoorApproach"/> of a built map, read from the doors in its record.</summary>
    public static Columns BuiltApproaches(WorldProvenance record) => Columns.Of(RoomFloor.Fronts(record)
        .SelectMany(front => front.Lane(new DoorReach(front.Room.Kind == PieceKinds.Spawn ? SpawnApproach : WoolApproach, 0)).Cells()));

    private static Columns Approaches(Standing standing, RoomShells shells)
    {
        var intent = standing.Intent;
        var rects = new List<ColumnRect>();

        foreach (var spawn in intent.Spawns)
            AddFrontages(rects, RoomFraming.SpawnRoom(spawn, shells.Spawn).Frame, SpawnApproach);
        foreach (var wool in intent.Wools ?? [])
            AddFrontages(rects, RoomFraming.WoolFrame(wool, shells.Wool, standing.DoorsOf(wool)), WoolApproach);

        return Columns.Of(rects);
    }

    // One frontage rect per doored face: the face's full width, `reach` blocks outward. Per face rather than
    // per door, because the approach is the lane in front of the wall, not a corridor the width of the cut.
    // The frame's max bounds are exclusive, so the first column past a +x or +z wall is its MaxX or MaxZ.
    private static void AddFrontages(List<ColumnRect> rects, RoomFrame frame, int reach)
    {
        foreach (var edge in frame.Doors.Select(door => door.Edge).Distinct())
            rects.Add(edge switch
            {
                Side.East => new ColumnRect(frame.MaxX, frame.MinZ, frame.MaxX + reach, frame.MaxZ),
                Side.West => new ColumnRect(frame.MinX - reach, frame.MinZ, frame.MinX, frame.MaxZ),
                Side.South => new ColumnRect(frame.MinX, frame.MaxZ, frame.MaxX, frame.MaxZ + reach),
                _ => new ColumnRect(frame.MinX, frame.MinZ - reach, frame.MaxX, frame.MinZ),
            });
    }

    /// <summary>The columns no tree, boulder or building rests on: a goal's own ground and its marker's <see cref="GoalStandoff"/> square.</summary>
    public static Func<int, int, bool> GoalClearanceAt(IReadOnlyDictionary<string, Columns> regions) =>
        regions[PlayRegions.Goal].Grown(GoalClearance, Neighbours.Eight)
            .Union(regions[PlayRegions.GoalMarker].Grown(GoalStandoff - 1, Neighbours.Eight)).Contains;

    // Every place a flag stands: a post is a goal as a capture point is, held by whoever stands at it.
    private static IEnumerable<FlagPostIntent> FlagPosts(MapIntent intent)
        => (intent.Flags ?? []).SelectMany(flag => flag.Posts);

    /// <summary>Where every placed tree stands, copies included, and how far its crown reaches.</summary>
    public static IReadOnlyList<(int X, int Z, double Radius)> TreeFootprints(string layoutJson)
    {
        var symmetry = SymmetryOf(layoutJson);
        return [.. PropsOf(layoutJson).Where(prop => PlacedProp.PieceOf(prop) == PieceKinds.Tree)
            .Select(tree => (Tree: (IPointPlacement)tree, Radius: TreeRecipe.CanopyRadius(BuiltOf(tree))))
            .SelectMany(at => symmetry.Images(at.Tree.ToFrame()).Select(copy => (copy.Origin.X, copy.Origin.Z, at.Radius)))];
    }

    private static Stamp BuiltOf(PlacedProp tree) => tree is RecipeProp stated ? StatedRecipe.Build(stated.Style) : TreeRecipe.Build(new(((TreeProp)tree).Style, tree.Seed));

    /// <summary>The cells the trees, boulders, objects and buildings stand on, copies included.</summary>
    public static IReadOnlyList<Column> DecorCells(string layoutJson)
    {
        var carries = SymmetryOf(layoutJson).Images(default).ToList();
        return [.. PropsOf(layoutJson).Select(StandsOn)
            .SelectMany(cells => carries.SelectMany(carry => cells.Select(cell => (Column)carry.ToMap(cell))))];
    }

    private static List<Column> StandsOn(PlacedProp prop) => prop switch
    {
        TreeProp or BoulderProp or RecipeProp => [((IPointPlacement)prop).ToFrame().Origin],
        HouseProp house when house.Plan() is { } plan => [.. plan.Cells],
        _ => [],
    };
}
