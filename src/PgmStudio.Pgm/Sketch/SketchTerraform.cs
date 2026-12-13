using PgmStudio.Geom;
using PgmStudio.Geom.Relief;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Sketch;

/// <summary>
/// Runs a layout's modifier stack (<see cref="SketchModifierJson"/>) over the ground its layers built.
///
/// <para>The ground of a column is its highest segment among the layers that are terrain: a thing stands on
/// the ground and a layer seated on it follows it, so neither is moved. The stack carries the heights as doubles
/// from one modifier to the next and rounds once at the end; a top lowered below its segment's floor stops at
/// the floor.</para>
///
/// <para>A column of a mesh's outline takes a share of each modifier's change by its distance from held ground
/// (<see cref="FadeIn"/>), so the stack moves a mesh in the open and leaves it where it meets a road or a
/// flat.</para>
///
/// <para>A held column is never moved: one under a play room that holds, under a shape stating <c>relief_scope:
/// hold</c>, under a shape standing at a <c>level</c> height, or one a held line's lofted side raised or cut.
/// Every other play room rides, and one stating a
/// height stands at it (<see cref="SketchRasterizer.RoomRelations"/>). A shape standing a stated amount over the ground rides the
/// stack: a <c>drape</c> moves each column by the change the stack made to the ground there, so a wall climbs the
/// hill raised under it, and a <c>raise</c>, <c>sink</c> or <c>relief_scope: ride</c> shape moves by the median
/// change under it, so it stays one flat thing standing proud (<see cref="SketchRasterizer.StackRelations"/>).
/// One modifier can leave named shapes out of its own run (<see cref="ModifierMaskJson.Leaves"/>).</para>
///
/// <para>A river, a lake and a coast wet the columns they cut. The stack answers those as <see cref="Run"/>'s result:
/// each wet cell as a <see cref="WetColumn"/>, the height its water surface stands at in the same unit as a
/// column's top, so water fills the blocks under it, and the modifier whose water it is. A cell whose ground a
/// later modifier raised to the surface or above is dry and not listed.</para>
/// </summary>
internal static class SketchTerraform
{
    /// <summary>Applies every enabled modifier, in list order, to <paramref name="segments"/> in place, and
    /// answers the water the stack made: each wet cell and the height its surface stands at. A layout with no
    /// modifier makes no water and moves nothing but a room stating a height. Given <paramref name="changed"/>, it is filled
    /// with one count per modifier in list order: the columns whose rounded top that modifier's own run changed,
    /// zero for one switched off or unknown. Given <paramref name="moves"/>, it is filled with one entry per
    /// modifier that ran, in list order: its place in the list, its id and, per column whose rounded top its own run changed, the courses
    /// between the top it found and the top it left (the lower of the two to one under the higher). The last
    /// entry's top it left is the stack's own, with the banks raised to their water and the riders moved. Given
    /// <paramref name="rooms"/>, it takes the courses each play room stating a height raised or cut.</summary>
    public static Dictionary<(int X, int Z), WetColumn> Run(SketchLayout? state, List<ColumnSegment> segments,
                                                      IReadOnlyList<string> axes, double centreX, double centreZ,
                                                      IReadOnlySet<(int X, int Z)> lofted,
                                                      List<int>? changed = null,
                                                      List<(int At, string Id, Dictionary<(int X, int Z), (int Floor, int TopCourse)> Courses)>? moves = null,
                                                      Dictionary<(int X, int Z), (int Floor, int TopCourse)>? rooms = null)
    {
        var wet = RunStack(state, segments, axes, centreX, centreZ, lofted, changed, moves);
        StandRooms(state, segments, rooms);
        return wet;
    }

    /// <summary>Puts each play room stating a height at that height, whatever the drawn ground and the stack left
    /// under it. Given <paramref name="moved"/>, it takes the courses between the top found and the top left
    /// per column whose top changed.</summary>
    private static void StandRooms(SketchLayout? state, List<ColumnSegment> segments,
                                   Dictionary<(int X, int Z), (int Floor, int TopCourse)>? moved)
    {
        var (_, _, stated) = SketchRasterizer.RoomRelations(state);
        if (stated.Count == 0) return;
        foreach (var (cell, index) in TopsOf(state, segments))
            if (stated.TryGetValue(cell, out var top))
            {
                var found = segments[index].YTop;
                segments[index] = segments[index] with { YTop = Math.Max(segments[index].YFloor, top) };
                var left = segments[index].YTop;
                if (moved is not null && found != left) moved[cell] = (Math.Min(found, left), Math.Max(found, left) - 1);
            }
    }

    /// <summary>The index of each column's ground: its highest segment among the layers that are terrain.</summary>
    internal static Dictionary<(int X, int Z), int> TopsOf(SketchLayout? state, List<ColumnSegment> segments)
    {
        var terrain = SketchLayout.Stack(state).Where(layer => !layer.OfThing && !layer.SeatsOnGround)
                                  .Select(layer => layer.Id!).ToHashSet(StringComparer.Ordinal);
        var topOf = new Dictionary<(int X, int Z), int>();
        for (var index = 0; index < segments.Count; index++)
        {
            var segment = segments[index];
            if (!terrain.Contains(segment.Layer)) continue;
            if (!topOf.TryGetValue(segment.Cell, out var held) || Higher(segment, segments[held])) topOf[segment.Cell] = index;
        }
        return topOf;
    }

    private static Dictionary<(int X, int Z), WetColumn> RunStack(SketchLayout? state, List<ColumnSegment> segments,
                                                                  IReadOnlyList<string> axes, double centreX, double centreZ,
                                                                  IReadOnlySet<(int X, int Z)> lofted,
                                                                  List<int>? changed,
                                                                  List<(int At, string Id, Dictionary<(int X, int Z), (int Floor, int TopCourse)> Courses)>? moves)
    {
        var wet = new Dictionary<(int X, int Z), WetColumn>();
        moves?.Clear();
        changed?.Clear();
        changed?.AddRange(new int[state?.Modifiers?.Count ?? 0]);
        if (state?.Modifiers is not { Count: > 0 } modifiers) return wet;
        var steps = new List<(int At, SketchModifierJson Modifier, ModifierSpec Spec)>();
        for (var at = 0; at < modifiers.Count; at++)
            if (!modifiers[at].Off && SpecOf(modifiers[at], axes, centreX, centreZ) is { } spec)
                steps.Add((at, modifiers[at], spec));
        if (steps.Count == 0) return wet;

        var topOf = TopsOf(state, segments);
        var (holding, riders) = SketchRasterizer.StackRelations(state);
        holding.UnionWith(lofted);
        var moving = topOf.Where(entry => !holding.Contains(entry.Key)).ToArray();
        if (moving.Length == 0) return wet;

        var xs = moving.Select(entry => entry.Key.X + 0.5).ToArray();
        var zs = moving.Select(entry => entry.Key.Z + 0.5).ToArray();
        var heights = moving.Select(entry => (double)segments[entry.Value].YTop).ToArray();
        var before = (double[])heights.Clone();
        var surfaces = new double[moving.Length];
        Array.Fill(surfaces, double.NaN);
        var owners = new int[moving.Length];
        var weights = FadeIn(moving, holding, SketchRasterizer.MeshCells(state));
        var previous = changed is null && moves is null && weights is null ? null : (double[])heights.Clone();
        var leftCells = SketchRasterizer.ShapeCells(state, steps.SelectMany(step => step.Modifier.Mask.Leaves ?? [])
                                                                  .ToHashSet(StringComparer.Ordinal));
        var beforeLast = moves is null ? null : new double[heights.Length];
        foreach (var step in steps)
        {
            if (beforeLast is not null) Array.Copy(previous!, beforeLast, heights.Length);
            Apply(step.Spec, heights, xs, zs, surfaces, owners, step.At, LeftOut(step.Modifier.Mask.Leaves, leftCells, moving));
            if (previous is null) continue;
            if (weights is not null)
                for (var at = 0; at < heights.Length; at++)
                    if (weights[at] < 1 && double.IsFinite(heights[at]) && double.IsFinite(previous[at]))
                        heights[at] = previous[at] + (heights[at] - previous[at]) * weights[at];
            if (changed is not null) changed[step.At] = Moved(previous, heights);
            moves?.Add((step.At, step.Modifier.Id ?? $"modifier {step.At}", MovedCourses(previous, heights, moving)));
            Array.Copy(heights, previous, heights.Length);
        }

        HoldWater(moving, heights, surfaces, owners, owner => modifiers[owner].Op == ModifierOps.River);

        var changeAt = new Dictionary<(int X, int Z), double>(moving.Length);
        for (var at = 0; at < moving.Length; at++)
            if (double.IsFinite(heights[at])) changeAt[moving[at].Key] = heights[at] - before[at];

        // A rider's columns take the ground's change rather than their own run through the stack.
        var shifted = new Dictionary<(int X, int Z), double>();
        foreach (var (mode, cells) in riders)
        {
            var under = cells.Where(changeAt.ContainsKey).ToList();
            if (under.Count == 0) continue;
            var median = under.Select(cell => changeAt[cell]).Order().ElementAt(under.Count / 2);
            foreach (var cell in under) shifted[cell] = mode == HeightModes.Drape ? changeAt[cell] : median;
        }

        for (var at = 0; at < moving.Length; at++)
        {
            var (cell, index) = moving[at];
            var change = shifted.TryGetValue(cell, out var ride) ? ride : changeAt.GetValueOrDefault(cell);
            if (change != 0)
            {
                var segment = segments[index];
                segments[index] = segment with
                {
                    YTop = Math.Max(segment.YFloor, (int)Math.Floor(segment.YTop + change + 0.5)),
                };
            }
            if (double.IsFinite(surfaces[at]) && segments[index].YTop < surfaces[at])
                wet[cell] = new WetColumn((int)Math.Floor(surfaces[at]), modifiers[owners[at]].Id);
        }

        // The stack settles once, after its last modifier: banks are raised to their water and riders moved. The
        // last modifier's entry holds the courses from the ground it found to the ground the stack left.
        if (moves is { Count: > 0 })
        {
            var left = moving.Select(entry => (double)segments[entry.Value].YTop).ToArray();
            for (var at = 0; at < left.Length; at++)
                if (!double.IsFinite(heights[at])) left[at] = double.NaN;
            moves[^1] = moves[^1] with { Courses = MovedCourses(beforeLast!, left, moving) };
        }
        return wet;
    }

    /// <summary>The distance from held ground within which a mesh's column takes none of a modifier's change, in
    /// blocks.</summary>
    internal const double FadeFrom = 3;

    /// <summary>The distance from held ground from which a mesh's column takes all of a modifier's change, in
    /// blocks.</summary>
    internal const double FadeTo = 10;

    /// <summary>The share of each modifier's change every moving column takes, by position in the moving set:
    /// for a column of a mesh's outline, nought within <see cref="FadeFrom"/> of a held column and one from
    /// <see cref="FadeTo"/>, and one for every other column. Null where no column takes less than all.</summary>
    private static double[]? FadeIn(KeyValuePair<(int X, int Z), int>[] moving, HashSet<(int X, int Z)> holding,
                                    HashSet<(int X, int Z)> mesh)
    {
        if (mesh.Count == 0 || holding.Count == 0) return null;
        var reach = (int)Math.Ceiling(FadeTo);
        var weights = new double[moving.Length];
        var faded = false;
        for (var at = 0; at < moving.Length; at++)
        {
            weights[at] = 1;
            var (x, z) = moving[at].Key;
            if (!mesh.Contains((x, z))) continue;
            var nearest = FadeTo;
            for (var dx = -reach; dx <= reach; dx++)
                for (var dz = -reach; dz <= reach; dz++)
                    if (dx * dx + dz * dz < nearest * nearest && holding.Contains((x + dx, z + dz)))
                        nearest = Math.Sqrt(dx * dx + dz * dz);
            weights[at] = Math.Clamp((nearest - FadeFrom) / (FadeTo - FadeFrom), 0, 1);
            faded |= weights[at] < 1;
        }
        return faded ? weights : null;
    }

    /// <summary>Settles the stack's water. A body is one modifier's water at one surface, so a River's reaches are
    /// bodies of their own and its falls stand. Where two bodies meet at different surfaces the lower takes the
    /// higher, as far as its own wet columns reach, unless the higher is a River reach above that River's lowest,
    /// which falls into the water it meets. Then every dry column beside water is raised to that water's surface, so
    /// no water stands over its bank where a later modifier or a second body cut the bank lower. A column that takes
    /// a neighbour's surface takes its modifier with it.</summary>
    private static void HoldWater(KeyValuePair<(int X, int Z), int>[] moving, double[] heights, double[] surfaces,
                                  int[] owners, Func<int, bool> flowing)
    {
        var indexOf = new Dictionary<(int X, int Z), int>(moving.Length);
        for (var at = 0; at < moving.Length; at++) indexOf[moving[at].Key] = at;
        bool Wet(int at) => double.IsFinite(surfaces[at]) && heights[at] < surfaces[at];

        var reach = (double[])surfaces.Clone();
        var body = (int[])owners.Clone();
        var lowest = new Dictionary<int, double>();
        for (var at = 0; at < moving.Length; at++)
            if (Wet(at) && flowing(body[at]))
                lowest[body[at]] = Math.Min(lowest.GetValueOrDefault(body[at], double.PositiveInfinity), reach[at]);
        bool Falls(int from, int to) => body[from] == body[to]
            ? reach[from] != reach[to]
            : lowest.TryGetValue(owners[from], out var floor) && surfaces[from] > floor;

        var queue = new PriorityQueue<int, double>();
        for (var at = 0; at < moving.Length; at++)
            if (Wet(at)) queue.Enqueue(at, -surfaces[at]);
        if (queue.Count == 0) return;
        while (queue.TryDequeue(out var at, out var priority))
        {
            if (-priority < surfaces[at]) continue;
            var (x, z) = moving[at].Key;
            foreach (var (dx, dz) in Sides)
                if (indexOf.TryGetValue((x + dx, z + dz), out var beside) && Wet(beside) && surfaces[beside] < surfaces[at]
                    && !Falls(at, beside))
                {
                    surfaces[beside] = surfaces[at];
                    owners[beside] = owners[at];
                    queue.Enqueue(beside, -surfaces[beside]);
                }
        }

        var raised = new double[moving.Length];
        for (var at = 0; at < moving.Length; at++)
        {
            raised[at] = heights[at];
            if (Wet(at)) continue;
            var (x, z) = moving[at].Key;
            for (var dx = -1; dx <= 1; dx++)
                for (var dz = -1; dz <= 1; dz++)
                    if (indexOf.TryGetValue((x + dx, z + dz), out var beside) && Wet(beside))
                        raised[at] = Math.Max(raised[at], surfaces[beside]);
        }
        Array.Copy(raised, heights, heights.Length);
    }

    private static readonly IReadOnlyList<(int Dx, int Dz)> Sides = Column.Steps(Neighbours.Four);

    /// <summary>The columns, by position in the moving set, that a modifier naming <paramref name="leaves"/>
    /// leaves alone; null where it names none that stand on moving ground.</summary>
    private static bool[]? LeftOut(List<string>? leaves, Dictionary<string, HashSet<(int X, int Z)>> cellsOf,
                                   KeyValuePair<(int X, int Z), int>[] moving)
    {
        if (leaves is not { Count: > 0 }) return null;
        var cells = leaves.Where(cellsOf.ContainsKey).SelectMany(id => cellsOf[id]).ToHashSet();
        if (cells.Count == 0) return null;
        var left = moving.Select(entry => cells.Contains(entry.Key)).ToArray();
        return left.Any(flag => flag) ? left : null;
    }

    /// <summary>Runs one step over the heights, with the columns flagged in <paramref name="left"/> taken out of
    /// the run altogether: the operation neither moves them nor reads them. A column the step wets takes the
    /// step's surface in place of what an earlier step wrote and is owned by <paramref name="owner"/>, the
    /// step's position in the stack.</summary>
    private static void Apply(ModifierSpec spec, double[] heights, double[] xs, double[] zs, double[] surfaces,
                              int[] owners, int owner, bool[]? left)
    {
        var kept = left is null ? Enumerable.Range(0, heights.Length).ToArray()
                                : Enumerable.Range(0, heights.Length).Where(at => !left[at]).ToArray();
        var keptHeights = kept.Select(at => heights[at]).ToArray();
        var keptSurfaces = new double[kept.Length];
        Array.Fill(keptSurfaces, double.NaN);
        Modifiers.Apply(spec, keptHeights, kept.Select(at => xs[at]).ToArray(), kept.Select(at => zs[at]).ToArray(),
                        keptSurfaces, kept.Select(at => surfaces[at]).ToArray());
        for (var at = 0; at < kept.Length; at++)
        {
            heights[kept[at]] = keptHeights[at];
            if (double.IsNaN(keptSurfaces[at])) continue;
            surfaces[kept[at]] = keptSurfaces[at];
            owners[kept[at]] = owner;
        }
    }

    /// <summary>How many columns a step changed by a whole block once rounded.</summary>
    private static int Moved(double[] before, double[] after)
    {
        var moved = 0;
        for (var at = 0; at < before.Length; at++)
            if (double.IsFinite(before[at]) && double.IsFinite(after[at])
                && Math.Floor(before[at] + 0.5) != Math.Floor(after[at] + 0.5)) moved++;
        return moved;
    }

    /// <summary>Per column a step moved by a whole block once rounded, the courses between the top it found and
    /// the top it left: from the lower of the two to one under the higher.</summary>
    private static Dictionary<(int X, int Z), (int Floor, int TopCourse)> MovedCourses(
        double[] before, double[] after, KeyValuePair<(int X, int Z), int>[] cells)
    {
        var courses = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
        for (var at = 0; at < before.Length; at++)
        {
            if (!double.IsFinite(before[at]) || !double.IsFinite(after[at])) continue;
            var (found, left) = ((int)Math.Floor(before[at] + 0.5), (int)Math.Floor(after[at] + 0.5));
            if (found != left) courses[cells[at].Key] = (Math.Min(found, left), Math.Max(found, left) - 1);
        }
        return courses;
    }

    private static bool Higher(ColumnSegment segment, ColumnSegment other) =>
        segment.YTop > other.YTop || (segment.YTop == other.YTop && segment.YFloor < other.YFloor);

    /// <summary>A modifier's mask outlines, fanned as the modifier is; none for a modifier that states too little
    /// to draw.</summary>
    internal static IReadOnlyList<MaskArea> AreasOf(SketchModifierJson modifier, IReadOnlyList<string> axes,
                                                    double centreX, double centreZ) =>
        SpecOf(modifier, axes, centreX, centreZ) is { Areas: { Count: > 0 } areas } ? areas : [];

    /// <summary>The <paramref name="cells"/> within <paramref name="width"/> blocks of any of
    /// <paramref name="areas"/>: inside one, or that far past its rim; a board mask is near every cell.</summary>
    internal static HashSet<(int X, int Z)> Near(IReadOnlyList<MaskArea> areas, IEnumerable<(int X, int Z)> cells,
                                                 double width)
    {
        var near = new HashSet<(int X, int Z)>();
        if (areas.Count == 0) return near;
        foreach (var cell in cells)
        {
            double x = cell.X + 0.5, z = cell.Z + 0.5;
            if (areas.Any(area => (area.E(x, z) - 1) * area.Scale <= width)) near.Add(cell);
        }
        return near;
    }

    /// <summary>A carving modifier as the world build cuts it, with its areas fanned as the stack fans them and each
    /// area's stated point floors carried onto its images; null for a modifier that does not carve, is off, or
    /// states too little to draw.</summary>
    internal static CarveSpec? CarveOf(SketchModifierJson modifier, IReadOnlyList<string> axes, double centreX, double centreZ)
    {
        if (modifier.Off) return null;
        CarveOp? op = modifier.Op switch
        {
            ModifierOps.Tunnel => CarveOp.Tunnel,
            ModifierOps.Chamber => CarveOp.Chamber,
            ModifierOps.Shaft => CarveOp.Shaft,
            _ => null,
        };
        if (op is null) return null;
        var areas = new List<MaskArea>();
        var floors = new List<IReadOnlyList<double?>>();
        foreach (var stated in modifier.Mask?.Areas ?? [])
        {
            if (AreaOf(stated) is not { } area) continue;
            IReadOnlyList<double?> pointFloors = [.. (stated.Points ?? []).Select(point => point is { Length: >= 3 } && double.IsFinite(point[2]) ? point[2] : (double?)null)];
            foreach (var image in modifier.Mask?.Mirror == true ? MaskArea.Fanned([area], axes, centreX, centreZ) : [area])
            {
                areas.Add(image);
                floors.Add(pointFloors);
            }
        }
        if (areas.Count == 0) return null;
        return new CarveSpec
        {
            Op = op.Value, Areas = areas, PointFloors = floors, Floor = modifier.Floor, Height = modifier.Height,
            Cover = modifier.Cover, Mouth = modifier.Mouth, Sag = modifier.Sag, Wander = modifier.Wander, Jag = modifier.Jag,
            Weave = modifier.Weave, WeaveWaves = modifier.WeaveWaves, Undulation = modifier.Undulation,
            MaxClimb = modifier.MaxClimb, LevelMouths = modifier.LevelMouths ?? false,
            Brush = modifier.Brush == CarveBrushes.Tube ? CarveBrush.Tube : CarveBrush.Boulder,
            Ladder = modifier.Ladder ?? true, Dress = modifier.Dress ?? true, Seed = modifier.Seed,
        };
    }

    private static ModifierSpec? SpecOf(SketchModifierJson modifier, IReadOnlyList<string> axes, double centreX, double centreZ)
    {
        ModifierOp? op = modifier.Op switch
        {
            ModifierOps.Mound => ModifierOp.Mound,
            ModifierOps.Crater => ModifierOp.Crater,
            ModifierOps.Level => ModifierOp.Level,
            ModifierOps.Noise => ModifierOp.Noise,
            ModifierOps.Ridge => ModifierOp.Ridge,
            ModifierOps.Butte => ModifierOp.Butte,
            ModifierOps.Spire => ModifierOp.Spire,
            ModifierOps.Scarp => ModifierOp.Scarp,
            ModifierOps.Canyon => ModifierOp.Canyon,
            ModifierOps.River => ModifierOp.River,
            ModifierOps.Lake => ModifierOp.Lake,
            ModifierOps.Road => ModifierOp.Road,
            ModifierOps.Gullies => ModifierOp.Gullies,
            ModifierOps.Warp => ModifierOp.Warp,
            ModifierOps.Profile => ModifierOp.Profile,
            ModifierOps.Coast => ModifierOp.Coast,
            ModifierOps.Lumps => ModifierOp.Lumps,
            ModifierOps.Shatter => ModifierOp.Shatter,
            _ => null,
        };
        if (op is null) return null;

        var areas = (modifier.Mask?.Areas ?? []).Select(AreaOf).OfType<MaskArea>().ToList();
        if (modifier.Mask?.Mirror == true) areas = MaskArea.Fanned(areas, axes, centreX, centreZ);

        return new ModifierSpec
        {
            Op = op.Value,
            Mode = modifier.Mode switch
            {
                ModifierModes.Lift => ModifierMode.Lift,
                ModifierModes.Cut => ModifierMode.Cut,
                _ => ModifierMode.Unrestricted,
            },
            Areas = areas,
            Rise = modifier.Rise, Power = modifier.Power, Soft = modifier.Soft, Join = modifier.Join,
            Floor = modifier.Floor, Flat = modifier.Flat, Slope = modifier.Slope, Melt = modifier.Melt,
            Top = modifier.Top, Inner = modifier.Inner, Outer = modifier.Outer,
            Wander = modifier.Wander, Cliff = modifier.Cliff, Talus = modifier.Talus, Apron = modifier.Apron,
            Jag = modifier.Jag, Taper = modifier.Taper, Height = modifier.Height, Side = modifier.Side,
            Depth = modifier.Depth, Bed = modifier.Bed, Wall = modifier.Wall, Ledges = modifier.Ledges,
            Water = modifier.Water, Bank = modifier.Bank, Level = modifier.Level, Shore = modifier.Shore,
            Grade = modifier.Grade, Shoulder = modifier.Shoulder, Count = modifier.Count,
            Sharpness = modifier.Sharpness, Amount = modifier.Amount, Cell = modifier.Cell,
            Sizes = modifier.Sizes?.Select(size => new NoiseSize(size.Cell, size.Octaves, size.Rise)).ToList(),
            Steps = modifier.Steps?.Select(step => new ProfileStep(step.Start, step.End, step.Rise)).ToList(),
            Shelf = modifier.Shelf, Across = RangeOf(modifier.Across), Heights = RangeOf(modifier.Heights),
            Stretch = RangeOf(modifier.Stretch), Angle = modifier.Angle, Tilt = modifier.Tilt, Gap = modifier.Gap,
            Seed = modifier.Seed,
        };
    }

    // A stated [least, most]: one number is both ends, and two are taken in order whichever way they were written.
    private static (double Least, double Most)? RangeOf(double[]? stated) => stated switch
    {
        [var only] when double.IsFinite(only) => (only, only),
        [var first, var second, ..] when double.IsFinite(first) && double.IsFinite(second) =>
            (Math.Min(first, second), Math.Max(first, second)),
        _ => null,
    };

    /// <summary>One outline as the operations measure it, or null where the document states too little to draw
    /// one: an ellipse without a centre or a positive radius, a polygon under three points, a line under two
    /// points or without a positive width.</summary>
    private static MaskArea? AreaOf(MaskAreaJson area)
    {
        switch (area.Kind)
        {
            case MaskKinds.Board:
                return MaskArea.Board;
            case MaskKinds.Ellipse:
                if (area.At is not { Length: >= 2 } at) return null;
                var (radiusX, radiusZ) = (area.Rx ?? area.Rz ?? 0, area.Rz ?? area.Rx ?? 0);
                if (!(radiusX > 0) || !(radiusZ > 0) || !double.IsFinite(at[0]) || !double.IsFinite(at[1])) return null;
                return MaskArea.Ellipse(at[0], at[1], radiusX, radiusZ, area.Angle ?? 0);
            case MaskKinds.Polygon:
                if (area.Points is not { Length: >= 3 } points || points.Any(point => point is not { Length: >= 2 })) return null;
                return MaskArea.Polygon(points.Select(point => (point[0], point[1])));
            case MaskKinds.Line:
                if (area.Points is not { Length: >= 2 } path || path.Any(point => point is not { Length: >= 2 })
                    || !(area.Width > 0) || path.Any(point => !double.IsFinite(point[0]) || !double.IsFinite(point[1])))
                    return null;
                return MaskArea.Line(path.Select(point => (point[0], point[1])), area.Width.Value);
            default:
                return null;
        }
    }
}
