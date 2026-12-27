using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Build.Change;
using PgmStudio.Build.Solve;
using PgmStudio.Build.Reading;
using PgmStudio.Fields.Random;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using DrawnShape = PgmStudio.Build.Lay.DrawnShape;

namespace PgmStudio.Build.Lay;

/// <summary>Turns a sketch layout into the solid block columns of the finished world.</summary>
public static class SketchRasterizer
{
    /// <summary>The unit of the piece the play rooms stating a height are laid as.</summary>
    public const string RoomsStage = "rooms";

    /// <summary>The finished world's solid (x,z) footprint (primary + opted-in group mirror copies).</summary>
    public static List<Column> Rasterize(string layoutJson)
        => RasterizeColumns(layoutJson).Select(c => new Column(c.X, c.Z)).Distinct().ToList();

    /// <summary>As <see cref="Rasterize"/>, but each cell also carries its column span <c>[YFloor, YTop]</c>
    /// and the layer that drew it. Height never affects membership — the footprint is identical to
    /// <see cref="Rasterize"/>, and a cell on two layers answers once per layer.</summary>
    public static List<ColumnSegment> RasterizeColumns(string layoutJson)
        => RasterizeColumns(SketchImages.Parse(layoutJson));

    internal static List<ColumnSegment> RasterizeColumns(SketchImages sketch) => [.. Built(sketch).Segments];

    /// <summary>Every wet cell the modifiers made, with the height of its water surface and the modifier it belongs to.</summary>
    public static IReadOnlyDictionary<Column, WetColumn> WaterOf(string layoutJson) => WaterOf(SketchImages.Parse(layoutJson));

    internal static IReadOnlyDictionary<Column, WetColumn> WaterOf(SketchImages sketch) => Built(sketch).Water;

    private sealed record BuiltColumns(
        List<ColumnSegment> Segments, Dictionary<Column, WetColumn> Water,
        IReadOnlyList<GroundMove> Stages,
        IReadOnlyList<(int Stood, int Modifiers, int Fixed, int Entries, int Enclosed)> Cuts,
        IReadOnlyList<IReadOnlyList<Enclosure>> Enclosures);

    /// <summary>Every move that made the ground, in the order they ran.</summary>
    public static IReadOnlyList<GroundMove> GroundHistory(string layoutJson) => GroundHistory(SketchImages.Parse(layoutJson));

    internal static IReadOnlyList<GroundMove> GroundHistory(SketchImages sketch) => Built(sketch).Stages;

    /// <summary>The stages of <see cref="GroundHistory(string)"/>, each with what it cut and the last with the record and the columns.</summary>
    public static IReadOnlyList<GroundStage> GroundStages(string layoutJson) => GroundStages(SketchImages.Parse(layoutJson));

    internal static IReadOnlyList<GroundStage> GroundStages(SketchImages sketch)
    {
        var built = Built(sketch);
        var held = sketch.Layers.Where(layer => layer.OfPiece || layer.SeatsOnGround)
                               .Select(layer => layer.Id!)
                               .Concat(built.Enclosures.SelectMany(copies => copies[0].Layers)).ToHashSet(StringComparer.Ordinal);
        return GroundStage.Replayed(built.Stages, built.Segments, held);
    }

    /// <summary>Where the document is cut to stop the ground after <paramref name="stage"/>, or null for a name the history lacks.</summary>
    internal static (int Stood, int Modifiers, int Fixed, int Entries, int Enclosed)? CutAfter(SketchImages sketch, string stage)
    {
        var built = Built(sketch);
        for (var at = 0; at < built.Stages.Count; at++)
            if (built.Stages[at].Name == stage) return built.Cuts[at];
        return null;
    }

    private static BuiltColumns Built(SketchImages sketch) => Columns.Of(sketch.Document, () => ColumnsOf(sketch));

    private static readonly Remembered<BuiltColumns> Columns = new(capacity: 8);

    private static BuiltColumns ColumnsOf(SketchImages sketch)
    {
        var (output, drawn, first, stood, lofted, drawnBy, shapes) = LaidLayers(sketch);
        var history = new List<GroundMove> { new(GroundKinds.Shapes) { Courses = Courses(drawn), Owned = Stacked(drawn, drawnBy), Drawn = shapes } };
        var moves = new List<(int At, string Id, List<(Column Cell, CourseSet Before, CourseSet After)> Columns)>();
        var water = SketchTerraform.Run(sketch, output, lofted, moves: moves);
        var cuts = new List<(int Stood, int Modifiers, int Fixed, int Entries, int Enclosed)> { (0, 0, 0, 0, 0) };
        var entries = 0;
        foreach (var stage in first)
        {
            history.Add(stage);
            if (stage.Part is not null) entries++;
            cuts.Add((0, 0, 0, entries, 0));
        }
        foreach (var stage in stood)
        {
            history.Add(stage);
            cuts.Add((cuts.Count - first.Count, 0, 0, entries, 0));
        }
        foreach (var move in moves)
        {
            history.Add(new GroundMove(GroundKinds.Modifier, new PieceId(PieceKinds.Modifier, move.Id, 0)).Between(move.Columns));
            cuts.Add((stood.Count, move.At + 1, 0, entries, 0));
        }
        var modifiers = sketch.Modifiers.Count;
        var fixedCount = 0;
        foreach (var fixedStage in GroundFixes.Run(sketch, output, history, water.Keys.ToHashSet(),
                                                   moves.SelectMany(move => move.Columns.Select(column => column.Cell)).ToHashSet()))
        {
            history.Add(fixedStage);
            cuts.Add((stood.Count, modifiers, ++fixedCount, entries, 0));
        }
        var unseated = Courses(output);
        var (settled, cutBy) = Seat(sketch, output);
        var segments = Hang(sketch, settled, drawnBy);
        var seated = Courses(segments);
        var seat = new GroundMove(GroundKinds.Seat).Between(unseated.Keys.Union(seated.Keys)
            .Select(cell => (cell, unseated.GetValueOrDefault(cell), seated.GetValueOrDefault(cell))));
        if (seat.Courses.Count > 0 || seat.Removed.Count > 0)
        {
            var stacks = Stacked(segments.Where(run => seat.Courses.ContainsKey(run.Cell)), drawnBy);
            var pieces = sketch.Layers.Where(layer => layer.OfPiece).Select(layer => layer.Piece!).Distinct(StringComparer.Ordinal)
                .ToDictionary(id => id, id => new PieceId(sketch.KindOf(id), id, 0), StringComparer.Ordinal);
            history.Add(seat with
            {
                CutFor = cutBy.Where(cut => seat.Removed.ContainsKey(cut.Key)).ToDictionary(cut => cut.Key,
                    cut => pieces.TryGetValue(cut.Value, out var piece) ? piece : drawnBy.GetValueOrDefault((cut.Value, cut.Key.X, cut.Key.Z), GroundPieces.Rest)),
                Owned = stacks.ToDictionary(stack => stack.Key, stack => (IReadOnlyList<ColumnPiece>)
                    [.. stack.Value.Select(run => run with { Courses = run.Courses.Intersect(seat.Courses[stack.Key]) })
                                   .Where(run => !run.Courses.IsEmpty)]),
            });
            cuts.Add(cuts[^1]);
        }
        var floorMoves = new List<FloorMove>();
        var enclosures = EnclosuresOf(sketch, floorMoves: floorMoves);
        foreach (var stage in Enclosure.Lay(segments, enclosures))
        {
            history.Add(stage);
            cuts.Add((stood.Count, modifiers, fixedCount, entries, cuts[^1].Enclosed + 1));
        }
        foreach (var lane in floorMoves.GroupBy(move => move.Modifier))
        {
            history.Add(new GroundMove(GroundKinds.Modifier, new PieceId(PieceKinds.Modifier, lane.Key, 0))
                .Between(lane.Select(move => (move.Cell, CourseSet.Span(1, move.Before - 1), CourseSet.Span(1, move.After - 1)))));
            cuts.Add(cuts[^1]);
        }
        return new BuiltColumns(segments, water, history, cuts, enclosures);
    }

    private const int LevelBeforeMouth = 3;

    private readonly record struct FloorMove(string Modifier, string Layer, Column Cell, int Before, int After);

    private static List<IReadOnlyList<Enclosure>> EnclosuresOf(SketchImages sketch, List<int>? changed = null,
        List<FloorMove>? floorMoves = null)
    {
        var all = new List<IReadOnlyList<Enclosure>>();
        foreach (var layer in sketch.Layers)
        {
            // A floor is the shape's ground as the layer's algebra leaves it, so a hole a subtract cuts in it lies
            // outside the outline and the surround stands in it.
            var cuts = Subtractions(layer.Layout, sketch);
            var stated = layer.Shapes.Where(EnclosureReader.Is)
                .Select(shape => (shape, (IReadOnlyDictionary<Column, int>)RasterShape(shape)
                    .Where(cell => !Subtracted(cuts, shape, (cell.X, cell.Z)))
                    .GroupBy(cell => new Column(cell.X, cell.Z)).ToDictionary(cell => cell.Key, cell => cell.First().Top)))
                .Where(member => member.Item2.Count > 0).ToList();
            if (stated.Count == 0) continue;
            var rooms = layer.Shapes.Where(shape => shape.Role == StructuralRoles.WoolRoom && shape.Clearance is not null)
                .Select(shape => ((IReadOnlyCollection<Column>)RoomCells(shape), shape.Clearance!.Value)).ToList();
            var baseY = (int)Math.Round(layer.BaseY);
            var statedHigh = stated.ToDictionary(member => member.shape, member => member.Item2.Values.Max());
            var moved = new List<(string Modifier, Column Cell, int Before, int After)>();
            if (sketch.Modifiers.Any(modifier => ModifierGrounds.Of(modifier).OnFloors))
            {
                var held = EnclosureReader.Of(layer.Id!, baseY, stated, rooms).SelectMany(hall => hall.Entries)
                    .SelectMany(entry => Geom.Columns.Of(entry.Frame.ToMap(new ColumnRect(0, -LevelBeforeMouth, entry.Width, 0))))
                    .Concat(rooms.SelectMany(room => room.Item1.SelectMany(cell => cell.Within(LevelBeforeMouth).CellsAlongZ())))
                    .ToHashSet();
                var shaped = SketchTerraform.ShapeFloors(sketch,
                    [.. stated.Select(member => (member.shape.Id,
                        (IReadOnlyDictionary<Column, int>)member.Item2.ToDictionary(cell => cell.Key, cell => cell.Value + baseY),
                        baseY + (int)Math.Round(Math.Max(0, member.shape.Floor ?? 0))))],
                    held, changed, floorMoves is null ? null : (modifier, cell, before, after) => moved.Add((modifier, cell, before, after)));
                stated = [.. stated.Select(member => (member.shape,
                    (IReadOnlyDictionary<Column, int>)member.Item2.Keys.ToDictionary(cell => cell, cell => shaped[cell] - baseY)))];
            }
            foreach (var enclosure in EnclosureReader.Of(layer.Id!, baseY, stated, rooms, statedHigh))
            {
                var copies = sketch.Of(layer, enclosure);
                all.Add(copies);
                if (floorMoves is null) continue;
                foreach (var (copy, image) in sketch.Carried(layer, enclosure))
                    floorMoves.AddRange(moved.Select(move => new FloorMove(move.Modifier, layer.Id!, image.ToMap(move.Cell), move.Before, move.After))
                        .Where(move => copy.Floor.ContainsKey(move.Cell)));
            }
        }
        return all;
    }

    // The blocks a room's rectangle covers.
    private static List<Column> RoomCells(SketchShape room) =>
        [.. RegionSpan.Cells(new Rectangle(room.MinX ?? 0, room.MinZ ?? 0, room.MaxX ?? 0, room.MaxZ ?? 0))];

    /// <summary>Every enclosure the layout's ground holds, each followed by its images, in the order they are laid.</summary>
    public static IReadOnlyList<Enclosure> Enclosures(string layoutJson) => Enclosures(SketchImages.Parse(layoutJson));

    internal static IReadOnlyList<Enclosure> Enclosures(SketchImages sketch) =>
        sketch.Layers.Any(layer => layer.Shapes.Any(EnclosureReader.Is)) ? [.. Built(sketch).Enclosures.SelectMany(copies => copies)] : [];

    /// <summary>Per layer and column of a hall's floor, the modifier that last raised it.</summary>
    internal static IReadOnlyDictionary<(string Layer, Column Cell), string> FloorRaisers(SketchImages sketch)
    {
        var moves = new List<FloorMove>();
        EnclosuresOf(sketch, floorMoves: moves);
        var raisedBy = new Dictionary<(string Layer, Column Cell), string>();
        foreach (var move in moves.Where(move => move.After > move.Before)) raisedBy[(move.Layer, move.Cell)] = move.Modifier;
        return raisedBy;
    }

    /// <summary>The drawn enclosures of a layout, in the order they are laid.</summary>
    internal static IReadOnlyList<Enclosure> DrawnEnclosures(SketchImages sketch) =>
        [.. Built(sketch).Enclosures.Select(copies => copies[0])];

    private static IReadOnlyDictionary<Column, IReadOnlyList<ColumnPiece>> Stacked(
        IEnumerable<ColumnSegment> runs, IReadOnlyDictionary<(string Layer, int X, int Z), PieceId> drawnBy)
    {
        var stacks = new Dictionary<Column, List<ColumnPiece>>();
        foreach (var run in runs)
        {
            if (run.YTop <= run.YFloor || !drawnBy.TryGetValue((run.Layer, run.X, run.Z), out var owner)) continue;
            if (!stacks.TryGetValue((run.X, run.Z), out var stack)) stacks[(run.X, run.Z)] = stack = [];
            stack.Add(new ColumnPiece(owner, CourseSet.Span(run.YFloor, run.LastY)));
        }
        return stacks.ToDictionary(stack => stack.Key, stack => (IReadOnlyList<ColumnPiece>)stack.Value);
    }

    /// <summary>Per column of <paramref name="tops"/>, every course of the runs laid there but the one it names.</summary>
    internal static Dictionary<Column, CourseSet> Beside(IReadOnlyList<ColumnSegment> segments,
                                                                 IEnumerable<KeyValuePair<Column, int>> tops)
    {
        var named = tops.ToDictionary(top => top.Key, top => top.Value);
        var beside = new Dictionary<Column, CourseSet>();
        for (var index = 0; index < segments.Count; index++)
        {
            var run = segments[index];
            if (run.YTop <= run.YFloor || !named.TryGetValue(run.Cell, out var top) || top == index) continue;
            beside[run.Cell] = beside.GetValueOrDefault(run.Cell).Union(CourseSet.Span(run.YFloor, run.LastY));
        }
        return beside;
    }

    /// <summary>A run moved from before to after, removing only courses the other runs of its column leave.</summary>
    internal static (Column Cell, CourseSet Before, CourseSet After) Moved(
        Column cell, CourseSet before, CourseSet after, CourseSet others) =>
        (cell, before, after.Union(others.Intersect(before.Except(after))));

    /// <summary>Per column, every course of the solid runs laid there; a run's top is exclusive.</summary>
    public static Dictionary<Column, CourseSet> Courses(IEnumerable<ColumnSegment> runs)
    {
        var courses = new Dictionary<Column, CourseSet>();
        foreach (var run in runs)
        {
            if (run.YTop <= run.YFloor) continue;
            var laid = CourseSet.Span(run.YFloor, run.LastY);
            courses[(run.X, run.Z)] = courses.TryGetValue((run.X, run.Z), out var seen) ? seen.Union(laid) : laid;
        }
        return courses;
    }

    /// <summary>How many columns each modifier of a layout moved, in list order; one switched off or unknown moved none.</summary>
    public static IReadOnlyList<(string Id, int Columns)> ModifierChanges(string layoutJson)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var changed = new List<int>();
        var laid = LaidLayers(sketch);
        SketchTerraform.Run(sketch, laid.Segments, laid.Lofted, changed);
        if (changed.Count == 0) changed.AddRange(new int[sketch.Modifiers.Count]);
        EnclosuresOf(sketch, changed);
        return [.. sketch.Modifiers.Select((modifier, at) => (modifier.Id, changed[at]))];
    }

    private static (List<ColumnSegment> Segments, List<ColumnSegment> Drawn, List<GroundMove> First, List<GroundMove> Stood,
                    HashSet<Column> Lofted, Dictionary<(string Layer, int X, int Z), PieceId> DrawnBy, List<DrawnShape> Shapes)
        LaidLayers(SketchImages sketch)
    {
        var firstSteps = FirstSteps(sketch);
        var stack = sketch.Layers;
        var rastered = new List<Rastering?>();
        var shapes = new List<DrawnShape>();
        foreach (var layer in stack)
        {
            var read = new List<(SketchShape Shape, int Group, int Image, List<(int X, int Z, int Floor, int Top)> Runs)>();
            rastered.Add(Rastered(layer.Layout, sketch, read));
            shapes.AddRange(Drawn(layer.Id!, (int)Math.Round(layer.BaseY), shapes.Select(shape => shape.Half).DefaultIfEmpty(-1).Max() + 1, read));
        }
        var (firstOn, laidBy) = FirstOn(firstSteps, sketch, rastered);
        var layers = stack.Select((layer, at) =>
            (Layer: layer, Ground: RasterizeLayout(layer.Layout ?? new SketchShapes(), sketch, firstOn[at], rastered[at]))).ToList();
        var firstMoves = firstSteps.Select(_ => new List<Move>()).ToList();
        var stoodMoves = new List<(string Name, SketchShape Shape, List<Move> Moves, HashSet<Column> Sides)>();
        var output = new List<ColumnSegment>();
        var drawn = layers.Any(layer => layer.Ground.Drawn is not null) ? new List<ColumnSegment>() : output;
        var stood = new List<GroundMove>();
        var names = StandingStages(sketch);
        var lofted = new HashSet<Column>();
        var drawnBy = new Dictionary<(string Layer, int X, int Z), PieceId>();
        foreach (var (layer, ground) in layers)
        {
            int by = (int)Math.Round(layer.BaseY);
            Lay(ground, output);
            if (!ReferenceEquals(drawn, output)) Lay(ground.Drawn ?? ground, drawn);
            foreach (var (cell, owner) in (ground.Drawn ?? ground).Owners)
                drawnBy[(layer.Id!, cell.X, cell.Z)] = new PieceId(PieceKinds.Shape, owner.Shape, owner.Image);
            void Lay(LayerGround laid, List<ColumnSegment> into)
            {
                foreach (var kv in laid.Cells)
                    into.Add(new ColumnSegment(kv.Key.X, kv.Key.Z,
                                               kv.Value.Floor + by, kv.Value.Top + by, layer.Id!));
                foreach (var run in laid.Beneath)
                    into.Add(new ColumnSegment(run.X, run.Z, run.Floor + by, run.Top + by, layer.Id!));
            }
            foreach (var ((cellLayer, x, z), step) in laidBy)
                if (cellLayer == layer.Id && ground.Cells.TryGetValue((x, z), out var now)
                    && (ground.Drawn ?? ground).Cells.TryGetValue((x, z), out var was) && was.Top != now.Top)
                    firstMoves[step].Add(new Move(layer.Id!, (x, z), (was.Floor + by, was.Top + by), (now.Floor + by, now.Top + by)));
            foreach (var (shape, moved, sides) in ground.Stood)
            {
                if (SideLoft.Is(shape) && Holds(shape)) lofted.UnionWith(moved.Select(column => column.Cell));
                stoodMoves.Add((names[stoodMoves.Count], shape, [.. moved.Select(column =>
                    new Move(layer.Id!, column.Cell, (column.Was.Floor + by, column.Was.Top + by), (column.Now.Floor + by, column.Now.Top + by)))], sides));
            }
        }
        var standing = drawn.GroupBy(run => run.Cell).Where(runs => runs.Skip(1).Any()).ToDictionary(runs => runs.Key,
            runs => runs.GroupBy(run => run.Layer).ToDictionary(own => own.Key, own => Courses(own)[runs.Key]));
        var firsts = firstSteps.Select((first, at) => first.Step.Between(Columns(firstMoves[at]))).ToList();
        foreach (var (name, shape, moves, sides) in stoodMoves)
            stood.Add(new GroundMove(ShapeMesh.Is(shape) ? GroundKinds.Mesh : GroundLaying.Of(shape), new PieceId(PieceKinds.Shape, shape.Id!, 0))
                      { Name = name, Hold = HoldOf(shape), Sides = sides }.Between(Columns(moves)));
        return (output, drawn, firsts, stood, lofted, drawnBy, shapes);

        List<(Column Cell, CourseSet Before, CourseSet After)> Columns(List<Move> moves) => moves.ConvertAll(move =>
        {
            var (was, now) = (CourseSet.Span(move.Was.Floor, move.Was.Top - 1), CourseSet.Span(move.Now.Floor, move.Now.Top - 1));
            if (!standing.TryGetValue(move.Cell, out var layers)) return (move.Cell, was, now);
            layers[move.Layer] = layers.GetValueOrDefault(move.Layer).Except(was).Union(now);
            return Moved(move.Cell, was, now, layers.Where(other => other.Key != move.Layer)
                .Aggregate(default(CourseSet), (all, other) => all.Union(other.Value)));
        });
    }

    private readonly record struct Move(string Layer, Column Cell, (int Floor, int Top) Was, (int Floor, int Top) Now);

    /// <summary>The places of a layer's standing shapes in the order they settle: the meshes last but for <see cref="OnMeshes"/>.</summary>
    internal static List<int> SettleOrder(IReadOnlyList<SketchShape> shapes, Fold fold)
    {
        var standing = Enumerable.Range(0, shapes.Count).Where(order => IsErected(shapes[order])).ToList();
        var onMeshes = OnMeshes(shapes, fold);
        return [.. standing.OrderBy(order => onMeshes.Contains(order) ? 2 : ShapeMesh.Is(shapes[order]) ? 1 : 0)];
    }

    private static HashSet<int> OnMeshes(IReadOnlyList<SketchShape> shapes, Fold fold)
    {
        var measured = Enumerable.Range(0, shapes.Count).Where(order => StandingMode(shapes[order]) is { } mode && mode != HeightModes.Level).ToList();
        var meshes = shapes.Where(shape => IsErected(shape) && ShapeMesh.Is(shape)).ToList();
        if (measured.Count == 0 || meshes.Count == 0) return [];
        var under = meshes.SelectMany(CellsOf).Select(cell => fold.Canonical(cell.X, cell.Z)).ToHashSet();
        return [.. measured.Where(order => CellsOf(shapes[order]).Any(cell => under.Contains(fold.Canonical(cell.X, cell.Z))))];
    }

    /// <summary>The name of the move that lays each standing shape, in the order they settle.</summary>
    internal static IReadOnlyList<string> StandingStages(SketchImages sketch) =>
        GroundMove.Counted(sketch.Layers.SelectMany(layer =>
            SettleOrder(layer.Layout?.Shapes ?? [], sketch.Fold).Select(order => GroundMove.NameOf(PieceKinds.Shape, layer.Layout!.Shapes![order].Id!))));

    /// <summary>How each play room meets the modifiers: held at its ground, at a stated height, or riding with the change.</summary>
    internal static (HashSet<Column> Held, List<HashSet<Column>> Riding)
        RoomRelations(SketchImages sketch)
    {
        var held = new HashSet<Column>();
        var riding = new Dictionary<string, HashSet<Column>>(StringComparer.Ordinal);
        foreach (var layer in sketch.Layers)
            foreach (var (shape, region) in Rooms(layer.Shapes))
            {
                var cells = CellsOf(shape).ToList();
                if (RoomHolds(region)) held.UnionWith(cells);
                else
                {
                    if (!riding.TryGetValue(region.Id, out var together)) riding[region.Id] = together = [];
                    together.UnionWith(cells);
                }
            }
        return (held, [.. riding.Values]);
    }

    /// <summary>Each play room shape of one layer with the region it reads: a wing reads its region, and a
    /// region itself.</summary>
    private static IEnumerable<(SketchShape Shape, SketchShape Region)> Rooms(IReadOnlyList<SketchShape> shapes)
    {
        var rooms = shapes.Where(shape => shape.Role is not null).ToList();
        var regions = rooms.Where(shape => shape.Role != StructuralRoles.Building)
                           .GroupBy(shape => shape.Id).ToDictionary(group => group.Key, group => group.First());
        foreach (var shape in rooms)
            yield return (shape, shape.Role == StructuralRoles.Building && regions.TryGetValue(RegionOf(shape.Id), out var own) ? own : shape);
    }

    /// <summary>Whether a room's region is held: it states a height, or <c>relief_scope: hold</c>.</summary>
    private static bool RoomHolds(SketchShape region) => region.Height is not null || region.ReliefScope == ReliefScopes.Hold;

    /// <summary>The steps laid on the drawn ground before any standing shape: held rooms, then each enclosure's treads and plates.</summary>
    internal static IReadOnlyList<FirstStep> FirstSteps(SketchImages sketch)
    {
        var baseOf = new Dictionary<string, int>(StringComparer.Ordinal);
        var rooms = new Dictionary<(string Layer, int X, int Z), int?>();
        foreach (var layer in sketch.Layers)
        {
            var by = (int)Math.Round(layer.BaseY);
            baseOf[layer.Id!] = by;
            foreach (var (shape, region) in Rooms(layer.Shapes))
                if (RoomHolds(region))
                {
                    int? top = region.Height is { } height ? Column.CourseNearest((region.Floor ?? 0) + height) - by : null;
                    foreach (var cell in sketch.Further.SelectMany(image => CellsOf(sketch.Of(shape, image))))
                        rooms.TryAdd((layer.Id!, cell.X, cell.Z), top);
                    foreach (var cell in CellsOf(shape)) rooms[(layer.Id!, cell.X, cell.Z)] = top;
                }
        }
        var steps = new List<FirstStep>();
        if (rooms.Count > 0)
            steps.Add(new FirstStep(new GroundMove(GroundKinds.Room, new PieceId(PieceKinds.Room, RoomsStage, 0)) { Hold = GroundHold.Place }, rooms));
        var placed = rooms.Keys.ToHashSet();
        foreach (var copies in EnclosuresOf(sketch))
        {
            var drawn = copies[0];
            var by = baseOf.GetValueOrDefault(drawn.Layer);
            var treads = new Dictionary<(string Layer, int X, int Z), int?>();
            var plates = new Dictionary<(string Layer, int X, int Z), int?>();
            foreach (var entry in copies.SelectMany(copy => copy.Entries))
                foreach (var (cell, top) in entry.Flight.Where(tread => !entry.Passage.ContainsKey(tread.Key)).Concat(entry.Cheeks))
                    treads[(drawn.Layer, cell.X, cell.Z)] = top - by;
            foreach (var entry in copies.SelectMany(copy => copy.Entries))
                foreach (var (cell, top) in entry.Place)
                    if (!placed.Contains((drawn.Layer, cell.X, cell.Z))) plates[(drawn.Layer, cell.X, cell.Z)] = top - by;
            foreach (var key in plates.Keys.Concat(placed)) treads.Remove(key);
            placed.UnionWith(plates.Keys);
            foreach (var (part, hold, tops) in new[] { (StampParts.Treads, GroundHold.Structure, treads), (StampParts.Plates, GroundHold.Place, plates) })
                if (tops.Count > 0 && drawn.Laid.Contains(part))
                    steps.Add(new FirstStep(drawn.MoveOf(part) with { Hold = hold }, tops));
        }
        return steps;
    }

    private static (List<Dictionary<Column, int?>> On, Dictionary<(string Layer, int X, int Z), int> LaidBy) FirstOn(
        IReadOnlyList<FirstStep> steps, SketchImages sketch, IReadOnlyList<Rastering?> rastered)
    {
        var stack = sketch.Layers;
        var on = stack.Select(_ => new Dictionary<Column, int?>()).ToList();
        var laidBy = new Dictionary<(string Layer, int X, int Z), int>();
        var index = stack.Select((layer, at) => (layer.Id!, at)).ToDictionary(entry => entry.Item1, entry => entry.at, StringComparer.Ordinal);
        var terrain = stack.Select(layer => !layer.OfPiece && !layer.SeatsOnGround).ToList();
        for (var step = 0; step < steps.Count; step++)
            foreach (var ((layer, x, z), top) in steps[step].Tops)
            {
                if (!index.TryGetValue(layer, out var at)) continue;
                on[at].TryAdd((x, z), null);
                if (top is not { } laid) continue;
                var world = laid + (int)Math.Round(stack[at].BaseY);
                var lays = steps[step].Step.Kind == GroundKinds.Room ? TopTerrain(sketch, rastered, terrain, (x, z)) ?? at : at;
                on[lays][(x, z)] = world - (int)Math.Round(stack[lays].BaseY);
                laidBy[(stack[lays].Id!, x, z)] = step;
            }
        return (on, laidBy);
    }

    private static int? TopTerrain(SketchImages sketch, IReadOnlyList<Rastering?> rastered, IReadOnlyList<bool> terrain, Column cell)
    {
        var stack = sketch.Layers;
        int? best = null;
        (int Top, int Floor) highest = default;
        for (var at = 0; at < stack.Count; at++)
        {
            if (!terrain[at] || rastered[at] is not { } drawn) continue;
            var met = new[] { drawn.Cells }.Concat(drawn.Images).Where(half => half.ContainsKey(cell)).Select(half => half[cell]).ToList();
            if (met.Count == 0) continue;
            var column = met.MaxBy(half => half.Top);
            var by = (int)Math.Round(stack[at].BaseY);
            var here = (Top: column.Top + by, Floor: column.Floor + by);
            if (best is null || here.Top > highest.Top || (here.Top == highest.Top && here.Floor < highest.Floor))
                (best, highest) = (at, here);
        }
        return best;
    }

    /// <summary>The region a room's wing belongs to: its id with <c>-building</c> and any count after it taken
    /// off.</summary>
    private static string RegionOf(string wingId)
    {
        var at = wingId.LastIndexOf("-building", StringComparison.Ordinal);
        return at < 0 ? wingId : wingId[..at];
    }

    /// <summary>The columns the modifier stack never moves, and the riders that keep their form over the ground with their columns.</summary>
    internal static (HashSet<Column> Held, List<(string Mode, HashSet<Column> Cells)> Riders)
        StackRelations(SketchImages sketch)
    {
        var (held, riding) = RoomRelations(sketch);
        foreach (var step in FirstSteps(sketch)) held.UnionWith(step.Tops.Keys.Select(cell => new Column(cell.X, cell.Z)));
        var riders = riding.Select(cells => (ReliefScopes.Ride, cells)).ToList();
        foreach (var layer in sketch.Layers)
        {
            var stated = layer.Shapes.Where(shape => Holds(shape) || RideMode(shape) is not null);
            foreach (var (shape, copy) in sketch.Of(layer, stated))
            {
                if (RideMode(shape) is { } mode) riders.Add((mode, [.. CellsOf(copy)]));
                else held.UnionWith(CellsOf(copy));
            }
        }
        return (held, riders);
    }

    /// <summary>The columns of every mesh's outline, its symmetry images included as <see cref="StackRelations"/>
    /// counts them.</summary>
    internal static HashSet<Column> MeshCells(SketchImages sketch)
    {
        var ids = sketch.Layers.SelectMany(layer => layer.Shapes).Where(shape => IsErected(shape) && ShapeMesh.Is(shape))
                                      .Select(shape => shape.Id).ToHashSet(StringComparer.Ordinal);
        return ids.Count == 0 ? [] : [.. ShapeCells(sketch, ids).Values.SelectMany(cells => cells)];
    }

    /// <summary>The columns of each named shape and its symmetry images, with no entry for an unknown id.</summary>
    internal static Dictionary<string, HashSet<Column>> ShapeCells(SketchImages sketch, IReadOnlySet<string> ids)
    {
        var cells = new Dictionary<string, HashSet<Column>>(StringComparer.Ordinal);
        foreach (var layer in sketch.Layers)
            foreach (var (shape, copy) in sketch.Of(layer, layer.Shapes.Where(shape => ids.Contains(shape.Id))))
            {
                if (!cells.TryGetValue(shape.Id, out var own)) cells[shape.Id] = own = [];
                own.UnionWith(CellsOf(copy));
            }
        return cells;
    }

    /// <summary>The columns each shape covers, each symmetry image and each subtracting shape listed apart.</summary>
    public static IReadOnlyList<(string Layer, string Shape, string Operation, Geom.Columns Columns)> ShapeOutlines(string layoutJson)
    {
        var outlines = new List<(string, string, string, Geom.Columns)>();
        var sketch = SketchImages.Parse(layoutJson);
        foreach (var layer in sketch.Layers)
            foreach (var (shape, copy) in sketch.Of(layer, layer.Shapes))
                if (Geom.Columns.Of(CellsOf(copy)) is { IsEmpty: false } covered)
                    outlines.Add((layer.Id!, shape.Id, shape.Operation, covered));
        return outlines;
    }

    private static bool Holds(SketchShape shape)
        => shape.Role is null && shape.Operation != ShapeOperations.Subtract
           && (shape.ReliefScope == ReliefScopes.Hold
               || SketchSolids.Is(shape) && shape.ReliefScope is not (ReliefScopes.Ride or ReliefScopes.Follow)
               || StandingMode(shape) == HeightModes.Level);

    /// <summary>What holds a standing shape's ground: a line where it is an erected polyline that holds, a structure
    /// where it is a solid, a place where it is any other holding shape, and nothing where it does not hold.</summary>
    private static GroundHold HoldOf(SketchShape shape)
        => !Holds(shape) ? GroundHold.None
           : IsErected(shape) && shape.Type == ShapeKinds.Polyline ? GroundHold.Line
           : SketchSolids.Is(shape) ? GroundHold.Structure
           : GroundHold.Place;

    private static string? RideMode(SketchShape shape)
    {
        if (shape.Role is not null || shape.Operation == ShapeOperations.Subtract || shape.ReliefScope == ReliefScopes.Hold) return null;
        if (shape.ReliefScope == ReliefScopes.Ride) return ReliefScopes.Ride;
        return StandingMode(shape) is { } mode && mode != HeightModes.Level ? mode : null;
    }

    /// <summary>The columns one shape covers as drawn, without its symmetry images.</summary>
    public static Geom.Columns CoveredBy(SketchShape shape) => Geom.Columns.Of(CellsOf(shape));

    internal static IEnumerable<Column> CellsOf(SketchShape shape)
        => shape.Image is { } image && !SketchSolids.Is(shape) ? image.Cells()
         : shape.DrawnOnceOn is { } fold ? SketchImages.DrawnOnce(ShapeOf(shape), fold)
         : ShapeOf(shape).Cells();

    private static (List<ColumnSegment> Segments, Dictionary<Column, string> CutBy) Seat(SketchImages sketch, List<ColumnSegment> segments)
    {
        var layers = sketch.Layers;
        var seated = layers.Where(layer => layer.SeatsOnGround).ToList();
        if (seated.Count == 0) return (segments, []);

        var wholes = seated.Select(layer => layer.Whole).ToHashSet(StringComparer.Ordinal);
        var pieceOf = layers.Where(layer => wholes.Contains(layer.Whole)).ToDictionary(layer => layer.Id!, layer => layer.Whole, StringComparer.Ordinal);
        var measured = seated.Select(layer => layer.Id!).ToHashSet(StringComparer.Ordinal);
        var drawn = layers.Where(layer => layer.OfPiece).Select(layer => layer.Id!).ToHashSet(StringComparer.Ordinal);

        var groundTop = new Dictionary<Column, int>();
        foreach (var segment in segments)
            if (!pieceOf.ContainsKey(segment.Layer))
                groundTop[segment.Cell] = Math.Max(groundTop.GetValueOrDefault(segment.Cell, int.MinValue),
                                                   segment.YTop);

        var footprint = new Dictionary<string, HashSet<Column>>(StringComparer.Ordinal);
        var lowest = new Dictionary<string, int>(StringComparer.Ordinal);
        var startsAt = new Dictionary<(string Piece, Column Cell), int>();
        var feet = new HashSet<(string Piece, Column Cell, int YFloor)>();
        foreach (var segment in segments)
        {
            if (!pieceOf.TryGetValue(segment.Layer, out var piece)) continue;
            if (!footprint.TryGetValue(piece, out var cells)) footprint[piece] = cells = [];
            cells.Add(segment.Cell);
            var key = (piece, segment.Cell);
            startsAt[key] = Math.Min(startsAt.GetValueOrDefault(key, int.MaxValue), segment.YFloor);
            if (!measured.Contains(segment.Layer)) continue;
            lowest[piece] = Math.Min(lowest.GetValueOrDefault(piece, int.MaxValue), segment.YFloor);
            feet.Add((piece, segment.Cell, segment.YFloor));
        }

        var drop = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var piece in lowest.Keys)
        {
            var rests = footprint[piece].Where(cell => feet.Contains((piece, cell, lowest[piece]))).ToList();
            var under = rests.Where(groundTop.ContainsKey).Select(cell => groundTop[cell]).ToList();
            if (under.Count == 0) continue;                       // nothing to seat on — SK16 says so
            drop[piece] = under.Min() - 1 - lowest[piece];
        }
        if (drop.Count == 0) return (segments, []);

        var cutTo = new Dictionary<Column, int>();
        var cutBy = new Dictionary<Column, string>();
        foreach (var (piece, cells) in footprint)
        {
            if (!drop.TryGetValue(piece, out var moved)) continue;
            foreach (var cell in cells)
            {
                var floor = Math.Min(lowest[piece], startsAt[(piece, cell)]) + moved;
                if (floor < cutTo.GetValueOrDefault(cell, int.MaxValue)) (cutTo[cell], cutBy[cell]) = (floor, piece);
            }
        }

        var settled = new List<ColumnSegment>(segments.Count);
        foreach (var segment in segments)
        {
            if (pieceOf.TryGetValue(segment.Layer, out var piece))
            {
                var moved = drop.GetValueOrDefault(piece, 0);
                settled.Add(segment with { YFloor = segment.YFloor + moved, YTop = segment.YTop + moved });
                continue;
            }
            if (drawn.Contains(segment.Layer) || !cutTo.TryGetValue(segment.Cell, out var top) || segment.YTop <= top)
            {
                settled.Add(segment);
                continue;
            }
            if (segment.YFloor < top) settled.Add(segment with { YTop = top });
        }
        return (settled, cutBy);
    }

    private static List<ColumnSegment> Hang(SketchImages sketch, List<ColumnSegment> segments, IReadOnlyDictionary<(string Layer, int X, int Z), PieceId> drawnBy)
    {
        var layers = sketch.Layers;
        var hung = layers.Where(layer => layer.Underside is not null).ToList();
        if (hung.Count == 0) return segments;

        var pieces = layers.Where(layer => layer.OfPiece).Select(layer => layer.Id!).ToHashSet(StringComparer.Ordinal);
        var ground = segments.Where(segment => !pieces.Contains(segment.Layer))
                             .ToLookup(segment => segment.Cell);
        var lowered = new Dictionary<(string Layer, int X, int Z), int>();
        foreach (var layer in hung)
        {
            var spec = layer.Underside!;
            var meshes = layer.Shapes.Where(ShapeMesh.Is).Select(shape => shape.Id).ToHashSet(StringComparer.Ordinal);
            var tops = new Dictionary<Column, int>();
            foreach (var segment in segments.Where(segment => segment.Layer == layer.Id))
                tops[segment.Cell] = Math.Max(tops.GetValueOrDefault(segment.Cell, int.MinValue), segment.YTop);

            var sheer = layer.Shapes.Where(shape => spec.Sheer?.Contains(shape.Id) == true);
            var floors = Underside.Floors(tops, SheerSide(sketch.Of(layer, sheer).Select(one => one.Copy), tops), spec, sketch.Fold);
            foreach (var segment in segments.Where(segment => segment.Layer == layer.Id))
            {
                var floor = drawnBy.TryGetValue((segment.Layer, segment.X, segment.Z), out var owner) && meshes.Contains(owner.Unit)
                    ? floors[segment.Cell] : Math.Min(segment.YFloor, floors[segment.Cell]);
                var below = ground[segment.Cell].Where(other => other.Layer != layer.Id && other.YTop <= segment.YFloor)
                                                .Select(other => other.YTop).DefaultIfEmpty(int.MinValue).Max();
                if (below != int.MinValue && Underside.Rests(floor, below)) floor = below;
                lowered[(layer.Id!, segment.X, segment.Z)] = floor;
            }
        }
        return [.. segments.Select(segment =>
            lowered.TryGetValue((segment.Layer, segment.X, segment.Z), out var floor) ? segment with { YFloor = floor } : segment)];
    }

    private static HashSet<Column> SheerSide(IEnumerable<SketchShape> sheer, Dictionary<Column, int> footprint)
    {
        var air = new HashSet<Column>();
        foreach (var shape in sheer)
            foreach (var cell in CellsOf(shape).Where(footprint.ContainsKey))
                air.UnionWith(cell.Beside().Where(beside => !footprint.ContainsKey(beside)));
        return air;
    }

    /// <summary>The columns of every shape marked <see cref="SketchShape.KeepClear"/>, over all layers and symmetry images.</summary>
    public static HashSet<Column> KeepClearCells(string layoutJson)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var kept = new HashSet<Column>();
        foreach (var layer in sketch.Layers)
        {
            if (layer.Layout is not { } layout) continue;
            var marked = layout.Shapes.Where(shape => shape.KeepClear).ToList();
            if (marked.Count == 0) continue;
            var only = new SketchShapes { Shapes = marked, Groups = layout.Groups };
            foreach (var cell in RasterizeLayout(only, sketch).Cells.Keys)
                kept.Add(cell);
        }
        return kept;
    }

    /// <summary>The group of the uppermost grouped shape over each cell, absent where none covers it.</summary>
    public static Dictionary<Column, string> GroupOwners(string layoutJson)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var groupOfShape = GroupsOfShapes(sketch);
        var owners = new Dictionary<Column, string>();
        foreach (var ((layer, x, z), owner) in TerrainOwners(sketch))
            if (groupOfShape.TryGetValue((layer, owner.Shape), out var groupId)) owners[(x, z)] = groupId;
        return owners;
    }

    /// <summary>The built top of each column half a block up, as one height field per group whose shape forms it.</summary>
    public static Dictionary<string, HeightField> BuiltSurfaces(string layoutJson)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var groupOfShape = GroupsOfShapes(sketch);
        var owners = TerrainOwners(sketch);

        var tops = new Dictionary<Column, (int Top, string Layer)>();
        foreach (var column in RasterizeColumns(sketch))
            if (!tops.TryGetValue((column.X, column.Z), out var held) || column.YTop > held.Top)
                tops[(column.X, column.Z)] = (column.YTop, column.Layer);

        var cellsOfGroup = new Dictionary<string, List<(int X, int Z, int Top)>>(StringComparer.Ordinal);
        foreach (var ((x, z), (top, layer)) in tops)
        {
            if (!owners.TryGetValue((layer, x, z), out var owner)) continue;
            if (!groupOfShape.TryGetValue((layer, owner.Shape), out var groupId)) continue;
            if (!cellsOfGroup.TryGetValue(groupId, out var cells)) cellsOfGroup[groupId] = cells = [];
            cells.Add((x, z, top));
        }

        var surfaces = new Dictionary<string, HeightField>(StringComparer.Ordinal);
        foreach (var (groupId, cells) in cellsOfGroup)
        {
            var land = Geom.Columns.Of(cells.Select(cell => new Column(cell.X, cell.Z)));
            var blocks = new int[land.Bounds.Area];
            var continuous = new double[land.Bounds.Area];
            foreach (var (x, z, top) in cells)
            {
                blocks[land.Bounds.IndexOf((x, z))] = top;
                continuous[land.Bounds.IndexOf((x, z))] = top + 0.5;
            }
            surfaces[groupId] = new HeightField(land, continuous, blocks);
        }
        return surfaces;
    }

    private static Dictionary<(string Layer, string Shape), string> GroupsOfShapes(SketchImages sketch)
    {
        var groupOfShape = new Dictionary<(string Layer, string Shape), string>();
        foreach (var layer in sketch.Layers)
            foreach (var group in layer.Groups)
                foreach (var shapeId in group.ShapeIds)
                    if (group.Id is { } groupId) groupOfShape[(layer.Id!, shapeId)] = groupId;
        return groupOfShape;
    }

    private static Dictionary<(string Layer, int X, int Z), (string Shape, int Image)> TerrainOwners(SketchImages sketch)
        => ShapeScopeOwners(sketch, shape => shape.Role is null, sharesCrossings: true).ToDictionary(cell => cell.Key, cell => cell.Value[0]);

    /// <summary>The image that lays the ground of each cell on each layer, the cells of enclosures among them.</summary>
    /// <param name="layoutJson">The layout document.</param>
    public static Dictionary<(string Layer, int X, int Z), int> GroundImages(string layoutJson)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var images = TerrainOwners(sketch).ToDictionary(owned => owned.Key, owned => owned.Value.Image);
        foreach (var copies in Enclosures(sketch).GroupBy(enclosure => enclosure.PartsLayer))
            foreach (var (image, copy) in copies.Index())
                foreach (var (layer, (x, z)) in copy.PieceCells)
                    images.TryAdd((layer, x, z), image);
        return images;
    }

    /// <summary>The owners of each cell among the shapes that state a theme or a material.</summary>
    /// <param name="layoutJson">The layout document.</param>
    public static Dictionary<(string Layer, int X, int Z), IReadOnlyList<(string Shape, int Image)>> ShapeThemeOwners(string layoutJson)
        => ShapeScopeOwners(layoutJson, shape => shape.Theme is not null || shape.Material is not null, sharesCrossings: true);

    private readonly record struct ScopeClaim(string Shape, int Image, long Area, bool Standing, int Top);

    private sealed class CellClaims
    {
        public int Unscoped = int.MinValue;
        public readonly List<ScopeClaim> Scopes = [];

        public IEnumerable<(string Shape, int Image)> Showing(Func<int, int, bool>? comesFirst)
        {
            var left = Scopes.ToList();
            while (left.Count > 0)
            {
                var surface = left.Where(claim => !claim.Standing).Aggregate(Unscoped, (top, claim) => Math.Max(top, claim.Top));
                ScopeClaim? shows = null;
                foreach (var claim in left)
                    if ((claim.Standing || claim.Top == surface) && (shows is not { } held || claim.Area < held.Area
                            || claim.Shape == held.Shape && comesFirst?.Invoke(claim.Image, held.Image) == true))
                        shows = claim;
                if (shows is not { } owner) yield break;
                yield return (owner.Shape, owner.Image);
                left.RemoveAll(claim => claim.Shape == owner.Shape);
            }
        }
    }

    /// <summary>The shapes that own each cell and their images there: first the one that shows, then the one under it.</summary>
    /// <param name="layoutJson">The layout document.</param>
    /// <param name="isScope">Whether a shape can own a cell.</param>
    /// <param name="sharesCrossings">True splits the cells a shape shares with its own image evenly.</param>
    public static Dictionary<(string Layer, int X, int Z), IReadOnlyList<(string Shape, int Image)>> ShapeScopeOwners(
        string layoutJson, Func<SketchShape, bool> isScope, bool sharesCrossings = false)
        => ShapeScopeOwners(SketchImages.Parse(layoutJson), isScope, sharesCrossings);

    internal static Dictionary<(string Layer, int X, int Z), IReadOnlyList<(string Shape, int Image)>> ShapeScopeOwners(
        SketchImages sketch, Func<SketchShape, bool> isScope, bool sharesCrossings = false)
    {
        var fold = sketch.Fold;
        var claimed = new Dictionary<(string Layer, int X, int Z), CellClaims>();
        var layerId = "";
        bool ComesFirst(int x, int z, int image, int held) => image != held && fold.AuthoredCell(x, z, image).CompareTo(fold.AuthoredCell(x, z, held)) < 0;

        void Claim(SketchShape shape, int image)
        {
            if (shape.Operation is ShapeOperations.Subtract or ShapeOperations.Enclose) return;
            var standing = IsErected(shape) || shape.Role is not null;
            var scopes = isScope(shape);
            var cells = RasterShape(shape).ToList();
            foreach (var (x, z, top, _) in cells)
            {
                if (!claimed.TryGetValue((layerId, x, z), out var here)) claimed[(layerId, x, z)] = here = new CellClaims();
                if (scopes) here.Scopes.Add(new ScopeClaim(shape.Id, image, cells.Count, standing, top));
                else if (!standing) here.Unscoped = Math.Max(here.Unscoped, top);
            }
        }

        foreach (var layer in sketch.Layers)
        {
            // A cell contested on one layer goes to the shape that forms its surface, and among those to the
            // smallest area; a cell covered on two layers is not contested at all, because each layer shows
            // its own surface.
            layerId = layer.Id!;
            var shapes = layer.Shapes;
            foreach (var s in shapes) Claim(s, 0);                          // primary footprint

            var metas = layer.Groups;
            if (metas.Count == 0)
            {
                foreach (var image in sketch.Further)
                    foreach (var s in shapes) Claim(sketch.Of(s, image), image);
            }
            else
            {
                var byId = shapes.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
                foreach (var meta in metas.Where(m => m.Mirrors))
                    foreach (var id in meta.ShapeIds.Where(byId.ContainsKey))
                        foreach (var image in sketch.Further)
                            Claim(sketch.Of(byId[id], image), image);
            }
        }
        var owners = new Dictionary<(string Layer, int X, int Z), IReadOnlyList<(string Shape, int Image)>>(claimed.Count);
        foreach (var (at, claims) in claimed)
            if (claims.Showing(sharesCrossings ? (image, held) => ComesFirst(at.X, at.Z, image, held) : null).ToList() is { Count: > 0 } showing)
                owners[at] = showing;
        return owners;
    }

    private sealed record LayerGround(Dictionary<Column, (int Top, int Floor)> Cells, List<(int X, int Z, int Floor, int Top)> Beneath)
    {
        public LayerGround? Drawn { get; init; }
        public IReadOnlyDictionary<Column, (string Shape, int Image)> Owners { get; init; } = new Dictionary<Column, (string Shape, int Image)>();
        public IReadOnlyList<(SketchShape Shape, List<(Column Cell, (int Floor, int Top) Was, (int Floor, int Top) Now)> Moved, HashSet<Column> Sides)> Stood { get; init; } = [];
    }

    private readonly record struct Settling(int Shape, int Half, Column Cell, int Was, int Now, bool Claims, bool Side = false);

    private const int FirstStepShape = -1;

    private sealed record LayerHalf(Dictionary<Column, (int Top, int Floor)> Cells, HashSet<Column>? Claimed,
                                    Dictionary<Column, string> Owners, int Image);

    private sealed record Rastering(Dictionary<Column, (int Top, int Floor)> Cells, HashSet<Column> Claimed,
                                    List<(int X, int Z, int Floor, int Top)> Spare,
                                    List<(Dictionary<Column, (int Top, int Floor)> Cells, HashSet<Column> Claimed,
                                          Dictionary<Column, string> Owners)> Copies, Dictionary<Column, string> Owners)
    {
        public IEnumerable<Dictionary<Column, (int Top, int Floor)>> Images { get; init; } = [];
    }

    private static IEnumerable<DrawnShape> Drawn(string layer, int by, int halves,
        IEnumerable<(SketchShape Shape, int Group, int Image, List<(int X, int Z, int Floor, int Top)> Runs)> drawn) =>
        drawn.Select(one => new DrawnShape(layer, halves + one.Group, new PieceId(PieceKinds.Shape, one.Shape.Id, one.Image),
            one.Shape.Operation == ShapeOperations.Subtract,
            Courses(one.Runs.Select(run => new ColumnSegment(run.X, run.Z, run.Floor + by, run.Top + by, layer)))));

    private static Rastering? Rastered(SketchShapes? layout, SketchImages sketch,
        List<(SketchShape Shape, int Group, int Image, List<(int X, int Z, int Floor, int Top)> Runs)>? drawn = null)
    {
        if (layout?.Shapes is not { Count: > 0 } shapes) return null;
        var spare = new List<(int X, int Z, int Floor, int Top)>();
        var owners = new Dictionary<Column, string>();
        void Keep(IEnumerable<SketchShape> group, int at, int image) =>
            drawn?.AddRange(AsRead(group).Select(shape => (shape, at, image, RunsOf(shape))));
        var cuts = Subtractions(layout, sketch);
        var cells = RasterGroup(shapes, cuts, out var claimed, spare, owners);
        Keep(shapes, 0, 0);
        var copies = new List<(Dictionary<Column, (int Top, int Floor)> Cells, HashSet<Column> Claimed,
                               Dictionary<Column, string> Owners)>();
        var metas = layout.Groups ?? [];
        if (metas.Count == 0)
        {
            var solved = new SolvedHalf(sketch.Fold);
            var own = drawn?.ToList() ?? [];
            foreach (var image in solved.Further)
                drawn?.AddRange(own.Select(one => (one.Shape, image, image, one.Runs.ConvertAll(run =>
                {
                    var (x, z) = solved.On((run.X, run.Z), image);
                    return (x, z, run.Floor, run.Top);
                }))));
            return new Rastering(cells, claimed, spare, copies, owners)
            {
                Images = solved.Further.Select(image => cells.ToDictionary(cell => solved.On(cell.Key, image), cell => cell.Value))
                             .ToList(),
            };
        }
        var orderOf = new Dictionary<string, int>();
        for (var order = shapes.Count - 1; order >= 0; order--) orderOf[shapes[order].Id] = order;
        foreach (var meta in metas.Where(m => m.Mirrors))
        {
            var groupShapes = meta.ShapeIds.Where(orderOf.ContainsKey).Select(id => orderOf[id]).ToList();
            foreach (var image in sketch.Further)
            {
                var mirroredOwners = new Dictionary<Column, string>();
                var mirrored = groupShapes.Select(order => sketch.Of(shapes[order], image)).ToList();
                copies.Add((RasterGroup(mirrored, cuts, out var mirroredClaims, spare, mirroredOwners), mirroredClaims, mirroredOwners));
                Keep(mirrored, copies.Count, image);
            }
        }
        return new Rastering(cells, claimed, spare, copies, owners) { Images = copies.Select(copy => copy.Cells).ToList() };
    }

    // One layer → its solid (x,z) cells with layer-local columns (primary + opted-in group mirror copies).
    private static LayerGround RasterizeLayout(
        SketchShapes layout, SketchImages sketch,
        IReadOnlyDictionary<Column, int?>? first = null, Rastering? rastered = null)
    {
        first ??= new Dictionary<Column, int?>();
        var shapes = layout?.Shapes ?? [];
        if (shapes.Count == 0) return new LayerGround([], []);

        rastered ??= Rastered(layout, sketch)!;
        var solved = new SolvedHalf(sketch.Fold);
        var copyAt = 0;
        var (spare, claimed) = (rastered.Spare, rastered.Claimed);
        var drawn = new LayerHalf(rastered.Cells, claimed, rastered.Owners, 0);
        var halves = new List<LayerHalf> { drawn };
        var metas = layout?.Groups ?? [];
        var settled = new List<Settling>();
        void LayFirst(Dictionary<Column, (int Top, int Floor)> cells, int half)
        {
            foreach (var (cell, top) in first)
                if (top is { } laid && cells.TryGetValue(cell, out var column) && Math.Max(column.Floor, laid) is var now && now != column.Top)
                {
                    settled.Add(new Settling(FirstStepShape, half, cell, column.Top, now, Claims: false));
                    cells[cell] = (now, column.Floor);
                }
        }
        LayFirst(drawn.Cells, 0);

        // Erected shapes go on after the ordinary ground, which is the whole of what makes them erected: a shape
        // that declares how its top is decided is one meant to stand OUT of the ground rather than be part of
        // it, and it can only stand out of ground that already exists.
        var sides = new Dictionary<int, List<SideColumn>>();
        var images = new List<(int Order, int Half)>();
        var closed = first.Keys.ToHashSet();
        var onMeshes = OnMeshes(shapes, sketch.Fold);
        var copiesOnMeshes = new List<(SketchShape Shape, int Order, int Half)>();
        Erect(drawn.Cells, [.. shapes.Select((shape, order) => (shape, order)).Where(one => !onMeshes.Contains(one.order))],
              claimed, closed, settled, half: 0, sketch.Fold, sides);

        if (metas.Count == 0)
        {
            // No group metadata (hand-authored): mirror the whole primary footprint (height is invariant).
            var primarySpare = spare.ToList();
            var primarySettled = settled.ToList();
            foreach (var image in solved.Further)
            {
                var mirrored = new Dictionary<Column, (int Top, int Floor)>();
                var mirroredOwners = new Dictionary<Column, string>();
                foreach (var (k, v) in drawn.Cells) mirrored[solved.On(k, image)] = v;
                foreach (var (k, owner) in drawn.Owners) mirroredOwners[solved.On(k, image)] = owner;
                foreach (var run in primarySpare)
                {
                    var (x, z) = solved.On((run.X, run.Z), image);
                    spare.Add((x, z, run.Floor, run.Top));
                }
                settled.AddRange(primarySettled.Select(found => found with
                {
                    Half = halves.Count, Claims = false,
                    Cell = solved.On(found.Cell, image),
                }));
                images.AddRange(Enumerable.Range(0, shapes.Count).Select(order => (order, halves.Count)));
                halves.Add(new LayerHalf(mirrored, null, mirroredOwners, halves.Count));
            }
        }
        else
        {
            var orderOf = new Dictionary<string, int>();
            for (var order = shapes.Count - 1; order >= 0; order--) orderOf[shapes[order].Id] = order;
            foreach (var meta in metas.Where(m => m.Mirrors))
            {
                var groupShapes = meta.ShapeIds.Where(orderOf.ContainsKey).Select(id => orderOf[id]).ToList();
                foreach (var image in sketch.Further)
                {
                    var mirrored = groupShapes.Select(order => (Shape: sketch.Of(shapes[order], image), order)).ToList();
                    var (copy, mirroredClaims, copyOwners) = rastered.Copies[copyAt++];
                    LayFirst(copy, halves.Count);
                    // The image gets the same pass over it the primary got, and in the same order: an erected
                    // shape is settled against the ground under its own footprint.
                    Erect(copy, [.. mirrored.Where(one => !onMeshes.Contains(one.order))], mirroredClaims, closed, settled, half: halves.Count, sketch.Fold);
                    copiesOnMeshes.AddRange(mirrored.Where(one => onMeshes.Contains(one.order)).Select(one => (one.Shape, one.order, halves.Count)));
                    images.AddRange(groupShapes.Select(order => (order, halves.Count)));
                    halves.Add(new LayerHalf(copy, mirroredClaims, copyOwners, image));
                }
            }

            CopySides(order => !onMeshes.Contains(order));
        }
        LayMeshes(shapes, halves, images, closed, settled, metas.Count == 0, solved, onMeshes);
        foreach (var order in onMeshes.Order()) ErectOnMeshes(order);

        void CopySides(Func<int, bool> of)
        {
            foreach (var (order, half) in images.Where(one => of(one.Order) && sides.ContainsKey(one.Order)).OrderBy(one => one.Order))
                foreach (var seated in sides[order])
                {
                    var image = halves[half];
                    var cell = solved.On(seated.Cell, image.Image);
                    if (image.Claimed!.Contains(cell) || closed.Contains(cell) || !halves.Any(other => other.Cells.ContainsKey(cell))) continue;
                    if (!image.Cells.TryGetValue(cell, out var column)) image.Cells[cell] = column = Met(halves, cell);
                    if (seated.Top == column.Top) continue;
                    settled.Add(new Settling(order, half, cell, column.Top, seated.Top, Claims: false, Side: true));
                    image.Cells[cell] = (seated.Top, column.Floor);
                }
        }

        void ErectOnMeshes(int order)
        {
            var copies = copiesOnMeshes.Where(one => one.Order == order).Prepend((Shape: shapes[order], Order: order, Half: 0)).ToList();
            var under = copies.SelectMany(one => CellsOf(one.Shape)).Distinct().ToDictionary(cell => cell, cell => Met(halves, cell).Top);
            var kept = settled.Where(found => found.Shape > order && !ShapeMesh.Is(shapes[found.Shape])).Select(found => found.Cell).Concat(closed).ToHashSet();
            var before = settled.Count;
            foreach (var (shape, _, half) in copies)
                Erect(halves[half].Cells, [(shape, order)], halves[half].Claimed!, kept, settled, half, sketch.Fold, half == 0 ? sides : null, under);
            if (metas.Count > 0)
            {
                CopySides(one => one == order);
                return;
            }
            foreach (var found in settled.Skip(before).ToList())
                foreach (var half in Enumerable.Range(1, halves.Count - 1))
                {
                    var cell = solved.On(found.Cell, half);
                    if (!halves[half].Cells.TryGetValue(cell, out var column)) continue;
                    settled.Add(found with { Half = half, Cell = cell, Was = column.Top, Claims = false });
                    halves[half].Cells[cell] = (found.Now, column.Floor);
                }
        }

        var cells = new Dictionary<Column, (int Top, int Floor)>();
        foreach (var half in halves)
            foreach (var cell in half.Cells.Keys)
                if (!cells.ContainsKey(cell)) cells[cell] = Met(halves, cell);
        if (!shapes.Any(IsErected) && settled.Count == 0) return new LayerGround(cells, Settle(cells, spare)) { Owners = OwnersOf(halves, cells.Keys) };

        // The standing shapes' stages, read off the settled halves: every settling is taken back, which leaves
        // the ground the drawn shapes alone made, and then put on again one shape at a time, each column it
        // touched met afresh, so a stage holds what the shape changed in the layer rather than in one half.
        var spareAt = spare.ToLookup(run => (run.X, run.Z), run => (run.Floor, run.Top));
        (int Top, int Floor) Standing(Column cell)
        {
            var top = Joined(Met(halves, cell), spareAt[cell])[^1];
            return (top.Top, top.Floor);
        }

        var laid = new LayerGround(new Dictionary<Column, (int Top, int Floor)>(cells), []);
        laid = laid with { Beneath = Settle(laid.Cells, spare) };

        for (var at = settled.Count - 1; at >= 0; at--)
        {
            var found = settled[at];
            var half = halves[found.Half];
            half.Cells[found.Cell] = (found.Was, half.Cells[found.Cell].Floor);
            if (found.Claims) half.Claimed!.Remove(found.Cell);
        }
        var touched = settled.Select(found => found.Cell).ToHashSet();
        foreach (var cell in touched) cells[cell] = Met(halves, cell);
        var before = new LayerGround(cells, Settle(cells, spare)) { Owners = OwnersOf(halves, cells.Keys) };
        var standing = touched.ToDictionary(cell => cell, cell => before.Cells[cell]);

        var stood = new List<(SketchShape Shape, List<(Column Cell, (int Floor, int Top) Was, (int Floor, int Top) Now)> Moved, HashSet<Column> Sides)>();
        var settledBy = settled.ToLookup(found => found.Shape);
        foreach (var order in SettleOrder(shapes, sketch.Fold))
        {
            var moved = new List<(Column Cell, (int Floor, int Top) Was, (int Floor, int Top) Now)>();
            foreach (var found in settledBy[order])
            {
                var half = halves[found.Half];
                half.Cells[found.Cell] = (found.Now, half.Cells[found.Cell].Floor);
                if (found.Claims) half.Claimed!.Add(found.Cell);
            }
            foreach (var cell in settledBy[order].Select(found => found.Cell).Distinct())
            {
                var (was, now) = (standing[cell], Standing(cell));
                if (was != now) moved.Add((cell, (was.Floor, was.Top), (now.Floor, now.Top)));
                standing[cell] = now;
            }
            var lofted = settledBy[order].Where(found => found.Side).Select(found => found.Cell).ToHashSet();
            lofted.ExceptWith(settledBy[order].Where(found => !found.Side).Select(found => found.Cell));
            stood.Add((shapes[order], moved, lofted));
        }
        return laid with { Drawn = before, Stood = stood };
    }

    private static void LayMeshes(IReadOnlyList<SketchShape> shapes, List<LayerHalf> halves,
                                  List<(int Order, int Half)> images, HashSet<Column> closed,
                                  List<Settling> settled, bool copied, SolvedHalf solved, HashSet<int> onMeshes)
    {
        var meshes = Enumerable.Range(0, shapes.Count).Where(order => IsErected(shapes[order]) && ShapeMesh.Is(shapes[order])).ToList();
        if (meshes.Count == 0) return;

        var drawn = halves[0];
        var above = onMeshes.Select(order => shapes[order].Id).ToHashSet(StringComparer.Ordinal);
        var laid = new HashSet<Column>(settled.Select(found => found.Cell));
        laid.UnionWith(closed);
        for (var at = 0; at < halves.Count; at++)
            if (halves[at].Claimed is not null) laid.UnionWith(ClaimedBelow(halves[at]));
            else if (copied)
                laid.UnionWith(ClaimedBelow(drawn).Select(cell => solved.On(cell, at)));

        IEnumerable<Column> ClaimedBelow(LayerHalf half) =>
            half.Claimed!.Where(cell => !(half.Owners.TryGetValue(cell, out var owner) && above.Contains(owner)));

        var overMesh = shapes.Where(EnclosureReader.Is).Concat(onMeshes.Select(order => shapes[order])).SelectMany(CellsOf).ToHashSet();
        var waiting = meshes.ToDictionary(order => order, order => CellsOf(shapes[order])
            .SelectMany(cell => images.Where(image => image.Order == order).Select(image => solved.On(cell, halves[image.Half].Image)).Prepend(cell))
            .Where(cell => !laid.Contains(cell)).ToHashSet());
        foreach (var order in meshes)
        {
            var shape = shapes[order];
            var floor = Math.Max(0, (int)Math.Round(shape.Floor ?? 0));
            waiting.Remove(order);
            var own = new Dictionary<Column, int>();
            foreach (var cell in CellsOf(shape))
                if (drawn.Cells.ContainsKey(cell) && !laid.Contains(cell)
                    && (Met(halves, cell).Top <= floor + 1 || overMesh.Contains(cell)))
                    own[cell] = Math.Min(Met(halves, cell).Top, floor + 1) - 1;
            var mine = images.Where(image => image.Order == order).Select(image => (image.Half, halves[image.Half].Image)).ToList();
            var beyond = new HashSet<Column>();
            foreach (var (_, image) in mine)
                foreach (var cell in own.Keys) beyond.Add(solved.On(cell, image));

            int? Staying(Column cell) =>
                own.ContainsKey(cell) || beyond.Contains(cell) || waiting.Values.Any(cells => cells.Contains(cell)) ? null
                : !halves.Any(half => half.Cells.ContainsKey(cell)) ? null
                : Met(halves, cell).Top - 1;
            var courses = ShapeMesh.Courses(
                own, Staying, beyond,
                [.. shape.Points!.Select(point => (point[0], point[1], floor + point[2] - 1))],
                [.. mine.Select(one => one.Item2).Distinct()
                        .Select(image => (Func<double, double, (double X, double Z)>)((x, z) => solved.On(x, z, image)))]);

            foreach (var (cell, course) in courses.OrderBy(column => column.Key.X).ThenBy(column => column.Key.Z))
            {
                var column = drawn.Cells[cell];
                if (course + 1 <= Math.Max(column.Top, own[cell] + 1)) continue;
                settled.Add(new Settling(order, 0, cell, column.Top, course + 1, Claims: false));
                drawn.Cells[cell] = (course + 1, column.Floor);
                foreach (var (half, image) in mine)
                {
                    var copy = solved.On(cell, image);
                    if (!halves[half].Cells.TryGetValue(copy, out var standing) || standing.Top >= course + 1) continue;
                    settled.Add(new Settling(order, half, copy, standing.Top, course + 1, Claims: false));
                    halves[half].Cells[copy] = (course + 1, standing.Floor);
                }
            }
            laid.UnionWith(settled.Select(found => found.Cell));
        }
    }

    private static (int Top, int Floor) Met(List<LayerHalf> halves, (int, int) cell) => halves[MetOn(halves, cell)].Cells.GetValueOrDefault(cell);

    private static int MetOn(List<LayerHalf> halves, (int, int) cell)
    {
        var drawnClaims = halves[0].Claimed!.Contains(cell);
        var found = halves[0].Cells.TryGetValue(cell, out var held);
        var on = 0;
        for (var at = 1; at < halves.Count; at++)
        {
            var half = halves[at];
            if (!half.Cells.TryGetValue(cell, out var column)) continue;
            var imageClaims = half.Claimed?.Contains(cell) ?? false;
            var bothOrNeither = imageClaims == (half.Claimed is not null && drawnClaims);
            if (!found || (bothOrNeither ? Wins(column, held) : imageClaims)) (held, on) = (column, at);
            found = true;
        }
        return on;
    }

    private static Dictionary<Column, (string Shape, int Image)> OwnersOf(List<LayerHalf> halves, IEnumerable<Column> cells)
    {
        var owners = new Dictionary<Column, (string Shape, int Image)>();
        foreach (var cell in cells)
        {
            var met = halves[MetOn(halves, cell)];
            if (met.Owners.TryGetValue(cell, out var shape)) owners[cell] = (shape, met.Image);
            else if (halves.FirstOrDefault(half => half.Owners.ContainsKey(cell)) is { } other) owners[cell] = (other.Owners[cell], other.Image);
        }
        return owners;
    }

    /// <summary>A column's spans once its spare ones are joined to its top span where they overlap or touch,
    /// lowest first: the last is the column's top span.</summary>
    private static List<(int Floor, int Top)> Joined((int Top, int Floor) top, IEnumerable<(int Floor, int Top)> spare)
    {
        var joined = new List<(int Floor, int Top)>();
        foreach (var span in spare.Append((top.Floor, top.Top)).OrderBy(span => span.Floor).ThenBy(span => span.Top))
            if (joined.Count > 0 && span.Floor <= joined[^1].Top)
                joined[^1] = (joined[^1].Floor, Math.Max(joined[^1].Top, span.Top));
            else joined.Add(span);
        return joined;
    }

    /// <summary>The spans under each column's top one, once the spare spans a column collected are joined where
    /// they overlap or touch. A column the algebra removed has none, and the top span of one whose spare joined it
    /// is the join.</summary>
    private static List<(int X, int Z, int Floor, int Top)> Settle(
        Dictionary<Column, (int Top, int Floor)> cells, List<(int X, int Z, int Floor, int Top)> spare)
    {
        var beneath = new List<(int X, int Z, int Floor, int Top)>();
        foreach (var column in spare.Where(run => cells.ContainsKey((run.X, run.Z))).GroupBy(run => (run.X, run.Z)))
        {
            var joined = Joined(cells[column.Key], column.Select(run => (run.Floor, run.Top)));
            cells[column.Key] = (joined[^1].Top, joined[^1].Floor);
            foreach (var span in joined.Take(joined.Count - 1)) beneath.Add((column.Key.Item1, column.Key.Item2, span.Floor, span.Top));
        }
        return beneath;
    }

    /// <summary>Whether a shape says how its top is decided, by one of <see cref="HeightModes"/>, by frames,
    /// by lofted sides or by a mesh's points. Anything else
    /// — including a word a later build knows and this one does not — is ordinary ground, which places terrain
    /// an author drew rather than terrain nobody asked for.</summary>
    internal static bool IsErected(SketchShape shape)
        => shape.Role is null && shape.Operation != ShapeOperations.Subtract && !SketchSolids.Is(shape)
           && (HeightModes.All.Contains(shape.HeightMode?.ToLowerInvariant()) || ShapeLoft.Is(shape) || SideLoft.Is(shape)
               || ShapeMesh.Is(shape));

    /// <summary>The word a standing shape's top is measured by, or null for a mesh and for ordinary ground.</summary>
    internal static string? StandingMode(SketchShape shape)
        => !IsErected(shape) || ShapeMesh.Is(shape) ? null
         : shape.HeightMode?.ToLowerInvariant() is { } mode && HeightModes.All.Contains(mode) ? mode : HeightModes.Level;

    private static void Erect(Dictionary<Column, (int Top, int Floor)> cells, List<(SketchShape Shape, int Order)> shapes,
                              HashSet<Column> claimed, HashSet<Column> closed, List<Settling> settled, int half,
                              Fold fold,
                              Dictionary<int, List<SideColumn>>? sides = null, IReadOnlyDictionary<Column, int>? standing = null)
    {
        foreach (var (shape, order) in shapes)
        {
            if (StandingMode(shape) is not { } mode) continue;

            var covered = RasterShape(shape).Select(cell => new Column(cell.X, cell.Z))
                                            .Where(cell => cells.ContainsKey(cell) && !closed.Contains(cell)).ToList();
            if (covered.Count == 0 && !(sides is not null && SideLoft.Is(shape))) continue;

            // The shape's OWN surface, whatever it is — a flat plate, a plane tilted through two vertices, or
            // a triangulation of per-vertex anchors. The word says what that surface is measured FROM; it does
            // not say the surface is flat, and reading one number here is what silently levelled a tilted
            // polygon the moment it was erected.
            var surface = HeightFn(shape, fold);
            var floor = Math.Max(0, (int)Math.Round(shape.Floor ?? 0));

            // What a relative mode measures from, read BEFORE any of it is moved: the middle of the ground the
            // shape covers for raise and sink, which makes a monolith one thing standing proud, and the ground
            // at the cell itself for drape, which lays a wall over the hillside.
            var under = standing ?? covered.ToDictionary(cell => cell, cell => cells[cell].Top);
            var ground = covered.Select(cell => under[cell]).OrderBy(height => height).ToList();
            var median = mode == HeightModes.Level || ground.Count == 0 ? floor : ground[ground.Count / 2];
            int Datum(Column cell) => mode == HeightModes.Drape ? under[cell] : median;
            var rise = mode == HeightModes.Sink ? -1 : 1;

            // Ties go one way, always. The surface is sampled at the cell's centre, so a ramp at one
            // course a cell — the most natural gradient there is — lands EVERY sample exactly on a half,
            // and .NET's default rounding is to-even: the courses come out as a beat of noughts and twos
            // rather than as a stair of ones, and a two-block rise costs a placed block to climb. Rounding
            // ties away from zero moves only the samples that were on a tie, and moves them all alike.
            int Stated(Column cell) =>
                Datum(cell) + rise * Math.Max(1, (int)Math.Floor(surface(cell.Centre[0], cell.Centre[1])));

            // The skirt: how far in from its own outline the shape eases back into the ground it meets, so it
            // sits IN the terrain rather than on it. Zero is a sheer face, which is right for a plinth and
            // wrong for a landform — an unskirted mesa drops seventeen blocks in one cell.
            var skirt = Math.Max(0, shape.Skirt ?? 0);
            var depth = skirt > 0 ? InwardDepth(covered, cells) : null;

            foreach (var cell in covered)
            {
                var column = cells[cell];
                var top = Stated(cell);
                if (depth is not null && depth.TryGetValue(cell, out var reach) && reach.Depth <= skirt)
                {
                    // Linear from the ground just outside at the outline to the shape's own surface a skirt
                    // in. Linear rather than eased on purpose: the result is a talus slope of one constant
                    // grade, which is a thing the readback can measure and a player can read.
                    var t = reach.Depth / (double)(skirt + 1);
                    top = (int)Math.Round(reach.Ground + (top - reach.Ground) * t);
                }
                cells[cell] = (Math.Max(column.Floor + 1, top), column.Floor);
                // A shape that says how its top is decided has claimed the column as surely as an override
                // add has: the settled top is not the shape's stated one, so a merge that re-reads the
                // stated top — a group's own reflection, most of all — must not win it back.
                settled.Add(new Settling(order, half, cell, column.Top, cells[cell].Top, claimed.Add(cell)));
            }

            if (sides is not null && SideLoft.Is(shape))
            {
                sides[order] = LoftSides(shape, cells, closed.Count == 0 ? claimed : [.. claimed, .. closed], [.. covered]);
                foreach (var seated in sides[order])
                {
                    settled.Add(new Settling(order, half, seated.Cell, cells[seated.Cell].Top, seated.Top, Claims: false, Side: true));
                    cells[seated.Cell] = (seated.Top, seated.Floor);
                }
            }
        }
    }

    private readonly record struct SideColumn(Column Cell, int Top, int Floor);

    private static List<SideColumn> LoftSides(SketchShape shape, Dictionary<Column, (int Top, int Floor)> cells,
                                              HashSet<Column> claimed, HashSet<Column> band)
    {
        var centreline = Centreline.Of([.. shape.Vertices!.Select(vertex => new[] { vertex[0], vertex[1] })]);
        var rng = new Rng(shape.Seed ?? 0);
        int? Top(Column cell) => cells.TryGetValue(cell, out var column) ? column.Top - 1 : null;

        var sides = new List<List<Shape>>();
        foreach (var (side, left) in new[] { (shape.Sides!.Left, true), (shape.Sides.Right, false) })
        {
            if (side is null) continue;
            sides.Add(SideLoft.Rungs(centreline, Math.Abs(shape.Radius ?? 0), left, side, rng, Top,
                                     claimed.Contains, band.Contains));
        }
        var lofted = SideLoft.Columns(sides);

        int? Lowest(Column gap, int closed)
        {
            if (band.Contains(gap) || lofted.ContainsKey(gap) || claimed.Contains(gap) || !cells.ContainsKey(gap)) return null;
            var around = gap.Beside().ToList();
            var courses = around.Where(lofted.ContainsKey).Select(near => lofted[near]).ToList();
            return courses.Count > 0 && around.Count(near => lofted.ContainsKey(near) || band.Contains(near)) >= closed
                ? courses.Min() : null;
        }
        var beside = band.SelectMany(cell => cell.Beside())
            .Distinct().Select(gap => (Gap: gap, Course: band.Contains(gap) ? null : Lowest(gap, closed: 2)))
            .Where(found => found.Course is not null).ToList();
        foreach (var (gap, course) in beside) lofted[gap] = course!.Value;

        var open = new Queue<Column>(lofted.Keys.OrderBy(cell => cell.X).ThenBy(cell => cell.Z));
        while (open.TryDequeue(out var cell))
            foreach (var gap in cell.Beside())
            {
                if (Lowest(gap, closed: 3) is not { } course) continue;
                lofted[gap] = course;
                open.Enqueue(gap);
            }

        var seated = new List<SideColumn>();
        foreach (var (cell, course) in lofted.OrderBy(column => column.Key.X).ThenBy(column => column.Key.Z))
        {
            if (claimed.Contains(cell) || !cells.TryGetValue(cell, out var column)) continue;
            var top = course + 1;
            var rim = cell.Within(SideLoft.SeatReach).CellsAlongZ()
                .Where(near => claimed.Contains(near) && !band.Contains(near) && cell.DistanceTo(near) <= SideLoft.SeatReach)
                .Select(near => (Column?)near).MinBy(near => cell.DistanceTo(near!.Value));
            if (rim is { } seat)
            {
                var weight = (cell.DistanceTo(seat) - 0.5) / SideLoft.SeatReach;
                top = (int)Math.Round(cells[seat].Top * (1 - weight) + top * weight, MidpointRounding.AwayFromZero);
            }
            top = Math.Max(column.Floor + 1, top);
            if (top != column.Top) seated.Add(new SideColumn(cell, top, column.Floor));
        }
        return seated;
    }

    private static Dictionary<Column, (int Depth, int Ground)> InwardDepth(
        List<Column> covered, Dictionary<Column, (int Top, int Floor)> cells)
    {
        var inside = new HashSet<Column>(covered);
        var reach = new Dictionary<Column, (int Depth, int Ground)>();
        var queue = new Queue<Column>();

        foreach (var cell in covered)
            foreach (var outside in cell.Beside())
            {
                if (inside.Contains(outside)) continue;
                // A boundary cell eases from the ground it meets, or — over the void — from its own floor,
                // since there is no terrain out there to embed into.
                var ground = cells.TryGetValue(outside, out var column) ? column.Top : cells[cell].Floor;
                if (!reach.TryGetValue(cell, out var known) || ground < known.Ground)
                    reach[cell] = (1, ground);
            }

        foreach (var cell in reach.Keys) queue.Enqueue(cell);
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            var here = reach[cell];
            foreach (var next in cell.Beside())
            {
                if (!inside.Contains(next)) continue;
                if (reach.ContainsKey(next)) continue;
                reach[next] = (here.Depth + 1, here.Ground);
                queue.Enqueue(next);
            }
        }
        return reach;
    }

    /// <summary>Every layer naming a stated piece, and the layers of each enclosure; every other layer is ground.</summary>
    public static HashSet<string> PieceLayers(SketchImages sketch) =>
        [.. sketch.Layers.Where(layer => layer.OfPiece).Select(layer => layer.Id!),
         .. DrawnEnclosures(sketch).SelectMany(enclosure => enclosure.Layers)];

    /// <summary>Every stated piece with its kind and layers, then one structure for each enclosure.</summary>
    public static IReadOnlyList<DrawnPiece> DrawnPieces(string layoutJson) => DrawnPieces(SketchImages.Stated(layoutJson));

    internal static IReadOnlyList<DrawnPiece> DrawnPieces(SketchImages sketch) =>
        [.. sketch.PieceIds.Select(id => new DrawnPiece(id, sketch.KindOf(id),
                [.. sketch.Layers.Where(layer => layer.Piece == id).Select(layer => layer.Id!)])),
         .. DrawnEnclosures(sketch).Select(enclosure => enclosure.Drawn)];

    // ── 4-step set algebra over a shape group, carrying each cell's column ─────────────────────────
    // The cells an override add claimed come back beside the columns, because "the column is its own, floor
    // and all" has to survive being merged with another mass: between two masses the taller column wins,
    // which is right for two masses meeting and wrong for a claim meeting ordinary ground.
    private static Dictionary<Column, (int Top, int Floor)> RasterGroup(
        IEnumerable<SketchShape> shapes, (HashSet<Column> Plain, HashSet<Column> Overriding) cuts, out HashSet<Column> claimed,
        List<(int X, int Z, int Floor, int Top)>? spare = null, Dictionary<Column, string>? owners = null)
    {
        Dictionary<Column, (int Top, int Floor)> add = [], oadd = [];
        Dictionary<Column, string> addBy = [], oaddBy = [];
        var (sub, osub) = cuts;
        var solids = new List<SketchShape>();
        foreach (var s in shapes)
        {
            if (s.Role is not null) continue;   // structural annotation — not terrain, never rasterized
            if (s.Operation == ShapeOperations.Subtract) continue;
            if (SketchSolids.Is(s)) solids.Add(s);
            else
            {
                var (dict, by) = s.Override ? (oadd, oaddBy) : (add, addBy);
                foreach (var c in RasterShape(s))
                    if (MergeCell(dict, (c.X, c.Z), (c.Top, c.Floor))) by[(c.X, c.Z)] = s.Id;
            }
        }
        // A solid joins the ground it stands in: where a run overlaps or touches the column's span the two are one
        // mass, so a sphere bedded in a hill does not cut a hollow under itself, and where it stands apart both
        // stay, the higher as the column's span and the other as a spare. Laid after the ordinary adds so the
        // answer is the board's and not the list's.
        spare ??= [];
        foreach (var s in solids)
            foreach (var run in SketchSolids.Runs(s))
                if (Absorb(s.Override ? oadd : add, spare, run)) (s.Override ? oaddBy : addBy)[(run.X, run.Z)] = s.Id;
        // ((adds − subs) ∪ override-adds) − override-subs; height = the tallest add on each cell.
        var result = new Dictionary<Column, (int Top, int Floor)>(add);
        foreach (var k in sub) result.Remove(k);
        // An override add overwrites the column — and where it stands in ground, takes the ground under its
        // floor with it. A wall traced along a lip with its floor a few courses under the bed is the case: the
        // column is the wall from its own floor up and the ground below that, not a wall over a shaft to
        // bedrock. Only a column whose ordinary span reaches the override's floor is ground it stands in; a
        // deck drawn above the ground's top keeps the air beneath it, because that gap was drawn.
        foreach (var (k, v) in oadd)
            result[k] = result.TryGetValue(k, out var ground) && ground.Floor < v.Floor && ground.Top >= v.Floor
                ? (v.Top, ground.Floor)
                : v;
        foreach (var k in osub) result.Remove(k);
        claimed = [.. oadd.Keys.Where(result.ContainsKey)];
        if (owners is not null)
            foreach (var cell in result.Keys)
                if (oaddBy.TryGetValue(cell, out var over) && oadd.ContainsKey(cell)) owners[cell] = over;
                else if (addBy.TryGetValue(cell, out var under)) owners[cell] = under;
        return result;
    }

    private static IEnumerable<SketchShape> AsRead(IEnumerable<SketchShape> shapes) =>
        shapes.Where(shape => shape.Role is null)
              .OrderBy(shape => (shape.Override, shape.Operation == ShapeOperations.Subtract, SketchSolids.Is(shape)));

    private static List<(int X, int Z, int Floor, int Top)> RunsOf(SketchShape shape) =>
        SketchSolids.Is(shape) && shape.Operation != ShapeOperations.Subtract
            ? [.. SketchSolids.Runs(shape)]
            : [.. RasterShape(shape).Select(cell => (cell.X, cell.Z, cell.Floor, cell.Top))];

    private static (HashSet<Column> Plain, HashSet<Column> Overriding) Subtractions(SketchShapes? layout, SketchImages sketch)
    {
        HashSet<Column> plain = [], overriding = [];
        var solved = new SolvedHalf(sketch.Fold);
        var ids = (layout?.Groups ?? []).Where(group => group.Mirrors).SelectMany(group => group.ShapeIds).ToHashSet(StringComparer.Ordinal);
        foreach (var shape in (layout?.Shapes ?? []).Where(shape => shape.Role is null && shape.Operation == ShapeOperations.Subtract))
        {
            var set = shape.Override ? overriding : plain;
            var drawn = Cells(shape);
            set.UnionWith(drawn);
            if (layout!.Groups is not { Count: > 0 }) set.UnionWith(solved.Further.SelectMany(image => drawn.Select(cell => solved.On(cell, image))));
            else if (ids.Contains(shape.Id)) set.UnionWith(sketch.Further.SelectMany(image => Cells(sketch.Of(shape, image))));
        }
        return (plain, overriding);

        static List<Column> Cells(SketchShape shape) => [.. RasterShape(shape).Select(cell => new Column(cell.X, cell.Z))];
    }

    private static bool Subtracted((HashSet<Column> Plain, HashSet<Column> Overriding) cuts, SketchShape shape, (int, int) cell) =>
        cuts.Overriding.Contains(cell) || (!shape.Override && cuts.Plain.Contains(cell));

    // Taller surface wins where add shapes overlap (carrying that surface's floor), and at one height the
    // DEEPER column wins. Two masses meeting at the same top is the ordinary case — a deck drawn over the
    // ground it crosses, a pad laid on the plateau it sits on — and a strict `>` leaves it to whichever shape
    // the merge happened to see first, which is not the same shape on the two halves of a mirrored board: the
    // primary half compares an authored shape against another authored shape, the mirrored half compares an
    // image against what is already there. Lindenkreuz's viaduct and the island it lands on both top out at
    // y20, and the seam came out solid to bedrock on one face and a four-course deck over void on the other,
    // cell by cell. Reading the floor makes the merge commutative, so the answer is the board's and not the
    // list's.
    private static bool MergeCell(Dictionary<Column, (int Top, int Floor)> d, (int, int) k, (int Top, int Floor) v)
    {
        if (d.TryGetValue(k, out var ex) && !Wins(v, ex)) return false;
        d[k] = v;
        return true;
    }

    private static bool Wins((int Top, int Floor) column, (int Top, int Floor) over) =>
        column.Top > over.Top || (column.Top == over.Top && column.Floor < over.Floor);

    // A solid's run joins the span it overlaps or touches. Clear of it the higher is the column's span and the
    // lower is kept as a spare, because a layer holds a solid wherever it stands and a stack in one layer is
    // what a solid is allowed to make.
    private static bool Absorb(Dictionary<Column, (int Top, int Floor)> d,
                               List<(int X, int Z, int Floor, int Top)> spare, (int X, int Z, int Floor, int Top) run)
    {
        var cell = (run.X, run.Z);
        if (!d.TryGetValue(cell, out var held)) d[cell] = (run.Top, run.Floor);
        else if (run.Floor <= held.Top && held.Floor <= run.Top)
        {
            d[cell] = (Math.Max(run.Top, held.Top), Math.Min(run.Floor, held.Floor));
            return run.Top >= held.Top;
        }
        else if (run.Top > held.Top)
        {
            spare.Add((run.X, run.Z, held.Floor, held.Top));
            d[cell] = (run.Top, run.Floor);
        }
        else
        {
            spare.Add(run);
            return false;
        }
        return true;
    }

    // ── single shape → cells with column (rasterize its ring by block-centre sampling) ────────────
    // Floor = where the shape's base sits (elevation), Height = thickness: a column spans
    // [floor, floor + height]. Invariants (enforced here so finish output is valid even for legacy
    // stored data): floor >= 0 and thickness >= 1 (a shape is never zero-height).
    internal static IEnumerable<(int X, int Z, int Top, int Floor)> RasterShape(SketchShape s)
    {
        // A solid states its own runs; the column's top one is the shape's span, and any under it are laid
        // beside the layer's cells (LayerGround.Beneath).
        if (SketchSolids.Is(s))
        {
            foreach (var run in SketchSolids.Surface(s)) yield return (run.X, run.Z, run.Top, run.Floor);
            yield break;
        }
        var footprint = CellsOf(s);
        int floor = Math.Max(0, (int)Math.Round(s.Floor ?? 0));
        // An erected shape adds its footprint but does NOT decide its own height here — that is settled after
        // the ordinary ground, against the ground it stands on. Contributing its full thickness now would make it part
        // of that ground, so a raise would read its own plate and stand proud of itself.
        if (IsErected(s))
        {
            foreach (var (x, z) in footprint) yield return (x, z, floor + 1, floor);
            yield break;
        }
        var height = HeightFn(s, Fold.None);
        foreach (var cell in footprint)
        {
            // Away from zero, not to even. A cell's thickness is the surface read at its centre, and a
            // quad rising exactly one course a cell reads every centre on a half — so the default
            // round-half-to-even sends them alternately down and up and the flight comes out with a
            // two-block rise in every other tread, which no player walks. Gradient 1 is the only whole
            // ramp that ties on every cell, and it is the one an author states to mean forty-five degrees.
            int thickness = Math.Max(1, (int)Math.Round(height(cell.Centre[0], cell.Centre[1]), MidpointRounding.AwayFromZero));
            yield return (cell.X, cell.Z, floor + thickness, floor);
        }
    }

    /// <summary>How many blocks thick a shape stands over its floor at a place.</summary>
    internal static Func<double, double, double> HeightFn(SketchShape s, Fold fold)
    {
        if (s.Image is { } image) return image.Thickness;
        if (ShapeLoft.Is(s)) return ShapeLoft.Thickness(s, fold);
        var shape = ShapeOf(s);
        var uniform = s.Height ?? 1;
        return (x, z) => shape.HeightAt(x, z) ?? uniform;
    }

    /// <summary>The plan shape a sketch shape is drawn as: its outline, its columns and a solid's body.</summary>
    public static Shape ShapeOf(SketchShape s) => s.Type switch
    {
        ShapeKinds.Polyline => OutlineReader.BandOf(s, PointsOf(s)),
        ShapeKinds.Box or ShapeKinds.Cylinder or ShapeKinds.Sphere => Shape.Of(SketchSolids.BodyOf(s)!),
        ShapeKinds.Polygon =>
            OutlineReader.ShapeOf(new StatedOutline { Type = s.Type, Vertices = PointsOf(s), Controls = s.Controls }) ?? Shape.Area([]),
        _ => OutlineReader.ShapeOf(s) ?? Shape.Area([]),
    };

    private static double[][] PointsOf(SketchShape s)
    {
        var vertices = s.Vertices ?? [];
        if (vertices.Any(vertex => vertex is not { Length: >= 2 })) return [];
        return s.AnchorHeights is { } heights && heights.Length == vertices.Length
            ? [.. vertices.Zip(heights, (vertex, height) => new[] { vertex[0], vertex[1], height })]
            : [.. vertices.Select(vertex => new[] { vertex[0], vertex[1] })];
    }
}
