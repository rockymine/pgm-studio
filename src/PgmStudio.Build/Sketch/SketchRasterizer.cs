using PgmStudio.Minecraft.Movement;
using System.Text;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Geom.Relief;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Sketch;

// Rasterizes a sketch layout (the sketch_layout_json blob) into the solid block cells of the finished world
// (docs/tools/sketch.md). Pure: no DOM, no DB. Rasterize yields the (x,z) footprint; RasterizeColumns also
// carries each cell's vertical span [YFloor, YTop], where Floor is the shape's elevation and Height its
// thickness: YTop = base_y + floor + height. Height is a uniform height, or, for a polygon or lasso
// whose anchor_heights line up with its vertices, a per-vertex thickness TIN-interpolated across the
// footprint through Triangulation. Mirrors the JS geometry it must agree with (circle = 64-gon, Bézier = 16
// samples per edge); per-group mirror copies follow the saved group shapeIds.

/// <summary>Two shapes on one layer where the world holds only the upper: <paramref name="Lost"/> is the
/// shape whose ground is not in the built board, <paramref name="Kept"/> the one that replaced it.</summary>
public readonly record struct StackedShapes(string Layer, string Lost, string Kept);

/// <summary>A polyline whose offset band crosses itself, with a cell the crossing covers.</summary>
public readonly record struct LappedStroke(string Layer, string Shape, int X, int Z);

/// <summary>A tilted shape whose climb ends at a drop: which end (<c>high</c> or <c>low</c>), the cell of the
/// last tread the walk was taken from, the course it stands at and how far the ground beyond it falls.</summary>
public readonly record struct FlightEnd(string Layer, string Shape, string End, int X, int Z, int Top, int Drop);

/// <summary>Two layers driven into each other, the deepest they meet, and a column where they do.
/// <see cref="Courses"/> is that depth in blocks and <see cref="Cells"/> counts every column the two contest,
/// so a reader can tell a slab clipping a corner from two drawn through one another.</summary>
public readonly record struct OverlappingLayers(string Lower, string Upper, int Courses, int X, int Z, int Cells);

/// <summary>An add drawn over ground a subtract takes away, and what the algebra does with it.
/// <see cref="Survives"/> says which of the two silences this is: false where the add draws nothing at all,
/// true where it puts the ground back. <see cref="Cells"/> counts the columns the two contest and
/// <see cref="X"/>/<see cref="Z"/> name the northmost of them, so the pair can be flown to.</summary>
public readonly record struct AddOverSubtract(string Add, string AddLayer, string Subtract, string SubtractLayer,
                                              bool Survives, int Cells, int X, int Z);

/// <summary>A mass of standable ground nothing joins to the main one: how many places it holds, and the
/// lowest-then-northmost of them, so it can be flown to and looked at.</summary>
public readonly record struct DetachedMass(int Places, int X, int Z, int Y);

/// <summary>Two shapes on one layer whose ground overlaps, where the taller <see cref="Standing"/> forms the
/// surface and the smaller, shorter <see cref="Hidden"/> states a theme that therefore appears on none of the
/// columns the two share. <see cref="Cells"/> counts those columns and <see cref="X"/>/<see cref="Z"/> name
/// the northmost.</summary>
public readonly record struct ThemeHidden(string Layer, string Standing, string Hidden,
                                          string StandingTheme, string HiddenTheme, int Cells, int X, int Z);

public static class SketchRasterizer
{
    /// <summary>The name of the step the play rooms stating a height are laid as.</summary>
    public const string RoomsStage = "rooms";

    /// <summary>How many blocks two layers may share before they are driven into each other rather than
    /// seamed. One: a layer's span is inclusive of its top, so an upper layer sitting at the lower one's top
    /// shares that course and nothing else.</summary>
    private const int SeamCourses = 1;

    /// <summary>The tallest step, up or down, that counts as the ground joining itself for
    /// <see cref="DetachedMasses"/>. Two, because that is the thinnest slab the rasterizer builds: a layer
    /// stacked on another raises the standing surface by two blocks at least, so a smaller bound would call
    /// every stacked board detached — measured, it shreds `opus5-undercroft` into 41 masses over 7,766
    /// places, and at two the same board is one.</summary>
    private const int JoinedRise = 2;

    /// <summary>The finished world's solid (x,z) footprint (primary + opted-in group mirror copies).</summary>
    public static List<(int X, int Z)> Rasterize(string layoutJson)
        => RasterizeColumns(layoutJson).Select(c => (c.X, c.Z)).Distinct().ToList();

    /// <summary>As <see cref="Rasterize"/>, but each cell also carries its column span <c>[YFloor, YTop]</c>
    /// and the layer that drew it. Height never affects membership — the footprint is identical to
    /// <see cref="Rasterize"/>, and a cell on two layers answers once per layer.</summary>
    public static List<ColumnSegment> RasterizeColumns(string layoutJson)
        => RasterizeColumns(SketchLayout.Parse(layoutJson));

    /// <summary>As above, off a layout already read. What a gate holding the document takes, so a check and
    /// the build it describes rasterize the same board rather than parsing it twice.
    /// <para>The columns are kept for the layouts most recently asked about, keyed on the layout as it
    /// serializes: the build, the layout check and the theme scope each rasterize the board they are handed,
    /// and on a stored map they are all handed the same one. Each caller gets its own list.</para></summary>
    public static List<ColumnSegment> RasterizeColumns(SketchLayout? state) => [.. Built(state).Segments];

    /// <summary>The water the modifier stack made, as each wet cell, the height its surface stands at, in the
    /// unit of a column's top (water fills the blocks under it), and the modifier whose water it is. Asked of the
    /// same build as the columns, so the two cannot disagree; ground a later modifier raised to the surface is dry
    /// and absent.</summary>
    public static IReadOnlyDictionary<(int X, int Z), WetColumn> WaterOf(SketchLayout? state) => Built(state).Water;

    /// <summary>As above, off the layout's JSON.</summary>
    public static IReadOnlyDictionary<(int X, int Z), WetColumn> WaterOf(string layoutJson) => WaterOf(SketchLayout.Parse(layoutJson));

    private sealed record BuiltColumns(
        List<ColumnSegment> Segments, Dictionary<(int X, int Z), WetColumn> Water,
        IReadOnlyList<BuildStep> Stages,
        IReadOnlyList<(int Stood, int Modifiers, int Fixed, int Entries, int Enclosed)> Cuts,
        IReadOnlyList<IReadOnlyList<Enclosure>> Enclosures);

    /// <summary>How the ground was made, stage by stage, as the build record keeps it: <c>shapes</c> — the drawn
    /// layers' solid runs before any standing shape settled and before any modifier, per column the lowest floor
    /// and the highest course — then one stage per standing shape in the order they settle
    /// (<see cref="StandingStages"/>), with the courses its settling raised or cut per column, and then one per
    /// modifier that ran, <c>modifier &lt;id&gt;</c>, with the courses its own run raised or cut per column, then
    /// <c>rooms</c>, where a play room stating a height raised or cut the ground it stands on, then one per fix,
    /// <c>fix &lt;name&gt;</c> (<see cref="GroundFixes"/>), and last one per part of each enclosure,
    /// <c>enclose &lt;id&gt; &lt;part&gt;</c> (<see cref="Enclosure.Parts"/>).
    /// Asked of the same build as the columns, so the two cannot disagree.</summary>
    public static IReadOnlyList<BuildStep> GroundHistory(string layoutJson) => Built(SketchLayout.Parse(layoutJson)).Stages;

    /// <summary>The stages of <see cref="GroundHistory"/> as the <see cref="CheckStation.Ground"/> station reads
    /// them, each with what it cut and the last with the record and the columns
    /// (<see cref="GroundStage.Replayed"/>).</summary>
    public static IReadOnlyList<GroundStage> GroundStages(string layoutJson)
    {
        var state = SketchLayout.Parse(layoutJson);
        var built = Built(state);
        var held = SketchLayout.Stack(state).Where(layer => layer.OfThing || layer.SeatsOnGround)
                               .Select(layer => layer.Id!)
                               .Concat(built.Enclosures.SelectMany(copies => copies[0].Layers)).ToHashSet(StringComparer.Ordinal);
        return GroundStage.Replayed(built.Stages, built.Segments, held);
    }

    /// <summary>Where the document is cut to stop the ground after <paramref name="stage"/>, or null for a name the history lacks.</summary>
    internal static (int Stood, int Modifiers, int Fixed, int Entries, int Enclosed)? CutAfter(SketchLayout? state, string stage)
    {
        var built = Built(state);
        for (var at = 0; at < built.Stages.Count; at++)
            if (built.Stages[at].Stage == stage) return built.Cuts[at];
        return null;
    }

    private static BuiltColumns Built(SketchLayout? state)
        => state is null ? ColumnsOf(null) : Columns.Of(Encoding.UTF8.GetBytes(state.ToJson()), () => ColumnsOf(state));

    private static readonly Remembered<BuiltColumns> Columns = new(capacity: 8);

    private static BuiltColumns ColumnsOf(SketchLayout? state)
    {
        var (cx, cz, axes) = FrameOf(state);
        var (output, drawn, first, stood, lofted, drawnBy) = LaidLayers(state, cx, cz, axes);
        var history = new List<BuildStep> { new(BuildStepKinds.Shapes, BuildStepKinds.Shapes, Courses(drawn)) { Stacks = Stacked(drawn, drawnBy) } };
        var moves = new List<(int At, string Id, List<((int X, int Z) Cell, CourseSet Before, CourseSet After)> Columns)>();
        var water = SketchTerraform.Run(state, output, axes, cx, cz, lofted, moves: moves);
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
            history.Add(BuildStep.Between(StageNames.Of(StageNames.Modifier, move.Id), BuildStepKinds.Modifier, move.Columns));
            cuts.Add((stood.Count, move.At + 1, 0, entries, 0));
        }
        var modifiers = state?.Modifiers?.Count ?? 0;
        var fixedCount = 0;
        foreach (var fixedStage in GroundFixes.Run(state, output, history, water.Keys.ToHashSet(),
                                                   moves.SelectMany(move => move.Columns.Select(column => column.Cell)).ToHashSet()))
        {
            history.Add(fixedStage);
            cuts.Add((stood.Count, modifiers, ++fixedCount, entries, 0));
        }
        var unseated = Courses(output);
        var segments = Hang(state, Seat(state, output), cx, cz, axes);
        var seated = Courses(segments);
        var seat = BuildStep.Between(BuildStepKinds.Seat, BuildStepKinds.Seat, unseated.Keys.Union(seated.Keys)
            .Select(cell => (cell, unseated.GetValueOrDefault(cell), seated.GetValueOrDefault(cell))));
        if (seat.Courses.Count > 0 || seat.Removed.Count > 0)
        {
            var stacks = Stacked(segments.Where(run => seat.Courses.ContainsKey(run.Cell)), drawnBy);
            history.Add(seat with
            {
                Stacks = stacks.ToDictionary(stack => stack.Key, stack => (IReadOnlyList<ColumnClaim>)
                    [.. stack.Value.Select(claim => claim with { Courses = claim.Courses?.Intersect(seat.Courses[stack.Key]) })
                                   .Where(claim => claim.Courses is { IsEmpty: false })]),
            });
            cuts.Add(cuts[^1]);
        }
        var enclosures = EnclosuresOf(state, cx, cz, axes);
        foreach (var stage in Enclosure.Lay(segments, enclosures))
        {
            history.Add(stage);
            cuts.Add((stood.Count, modifiers, fixedCount, entries, cuts[^1].Enclosed + 1));
        }
        return new BuiltColumns(segments, water, history, cuts, enclosures);
    }

    /// <summary>The enclosures a layout states, layer by layer and in document order within one, each with its
    /// images: the drawn enclosure first, then its copy under each of the board's axes where the group of its
    /// first shape mirrors or its layer has no groups. An image holds the drawn enclosure's own cells, each
    /// carried through <see cref="Symmetry.ApplyCell"/>.</summary>
    private static List<IReadOnlyList<Enclosure>> EnclosuresOf(SketchLayout? state, double cx, double cz, IReadOnlyList<string> axes)
    {
        var all = new List<IReadOnlyList<Enclosure>>();
        foreach (var layer in ResolveLayers(state))
        {
            // A floor is the shape's ground as the layer's algebra leaves it, so a hole a subtract cuts in it lies
            // outside the outline and the surround stands in it.
            var cuts = Subtractions(layer.Shapes);
            var stated = layer.Shapes.Where(Enclosure.Is)
                .Select(shape => (shape, (IReadOnlyDictionary<(int X, int Z), int>)RasterShape(shape)
                    .Where(cell => !Subtracted(cuts, shape, (cell.X, cell.Z)))
                    .GroupBy(cell => (cell.X, cell.Z)).ToDictionary(cell => cell.Key, cell => cell.First().Top)))
                .Where(member => member.Item2.Count > 0).ToList();
            if (stated.Count == 0) continue;
            var rooms = layer.Shapes.Where(shape => shape.Role == StructuralRoles.WoolRoom && shape.Clearance is not null)
                .Select(shape => ((IReadOnlyCollection<(int X, int Z)>)RoomCells(shape), shape.Clearance!.Value)).ToList();
            foreach (var enclosure in Enclosure.Of(layer.Id!, (int)Math.Round(layer.BaseY), stated, rooms))
            {
                var mirrors = layer.Groups.Count == 0
                              || layer.Groups.Any(group => group.Mirrors && group.ShapeIds.Contains(enclosure.Id));
                all.Add([enclosure, .. mirrors
                    ? axes.Select(axis => enclosure.Image(cell => Symmetry.ApplyCell(cell.X, cell.Z, axis, cx, cz)))
                    : []]);
            }
        }
        return all;
    }

    // The blocks a room's rectangle covers.
    private static List<(int X, int Z)> RoomCells(SketchShape room) =>
        [.. RegionSpan.Cells(new Rectangle(room.MinX ?? 0, room.MinZ ?? 0, room.MaxX ?? 0, room.MaxZ ?? 0))];

    /// <summary>Every enclosure the layout's ground holds, the drawn ones and their images alike, in the order
    /// they are laid.</summary>
    public static IReadOnlyList<Enclosure> Enclosures(string layoutJson) =>
        [.. Built(SketchLayout.Parse(layoutJson)).Enclosures.SelectMany(copies => copies)];

    /// <summary>Each shape a flight's flat entry plate cuts on the drawn half: the enclosing shape and the edge of its
    /// entry, the shape the cut ground belonged to, how many of its columns are cut, and the most blocks one of them
    /// loses with that column. A mesh's land is the ground a flat entry plate is levelled into, and is not named.</summary>
    public static IEnumerable<(string Shape, int Edge, string Cut, int Columns, int Removed, int X, int Z)> PlacesCuttingShapes(
        SketchLayout? state)
    {
        var built = Built(state);
        if (state is null || built.Enclosures.Count == 0) yield break;
        var owners = ShapeScopeOwners(state.ToJson(), shape => !ShapeMesh.Is(shape));
        foreach (var enclosure in built.Enclosures.Select(copies => copies[0]))
        {
            var stage = enclosure.StageOf(Enclosure.PlatesPart);
            if (built.Stages.FirstOrDefault(made => made.Stage == stage)?.Removed is not { } removed) continue;
            foreach (var entry in enclosure.Entries)
                foreach (var cuts in entry.Place.Keys
                             .Where(cell => removed.ContainsKey(cell)
                                            && owners.TryGetValue((enclosure.Layer, cell.X, cell.Z), out var owner)
                                            && owner.Image == 0)
                             .Select(cell => (Cell: cell, Removed: removed[cell].Count,
                                              Owner: owners[(enclosure.Layer, cell.X, cell.Z)].Shape))
                             .GroupBy(cut => cut.Owner))
                {
                    var most = cuts.OrderByDescending(cut => cut.Removed).ThenBy(cut => cut.Cell.X).ThenBy(cut => cut.Cell.Z).First();
                    yield return (entry.Shape, entry.Edge, cuts.Key, cuts.Count(), most.Removed, most.Cell.X, most.Cell.Z);
                }
        }
    }

    /// <summary>The drawn enclosures of a layout, in the order they are laid.</summary>
    internal static IReadOnlyList<Enclosure> DrawnEnclosures(SketchLayout? state) =>
        [.. Built(state).Enclosures.Select(copies => copies[0])];

    private static IReadOnlyDictionary<(int X, int Z), IReadOnlyList<ColumnClaim>> Stacked(
        IEnumerable<ColumnSegment> runs, IReadOnlyDictionary<(string Layer, int X, int Z), StampId> drawnBy)
    {
        var stacks = new Dictionary<(int X, int Z), List<ColumnClaim>>();
        foreach (var run in runs)
        {
            if (run.YTop <= run.YFloor || !drawnBy.TryGetValue((run.Layer, run.X, run.Z), out var owner)) continue;
            if (!stacks.TryGetValue((run.X, run.Z), out var stack)) stacks[(run.X, run.Z)] = stack = [];
            stack.Add(new ColumnClaim(owner, CourseSet.Span(run.YFloor, run.YTop - 1)));
        }
        return stacks.ToDictionary(stack => stack.Key, stack => (IReadOnlyList<ColumnClaim>)stack.Value);
    }

    /// <summary>Per column of <paramref name="tops"/>, every course of the runs laid there but the one it names.</summary>
    internal static Dictionary<(int X, int Z), CourseSet> Beside(IReadOnlyList<ColumnSegment> segments,
                                                                 IEnumerable<KeyValuePair<(int X, int Z), int>> tops)
    {
        var named = tops.ToDictionary(top => top.Key, top => top.Value);
        var beside = new Dictionary<(int X, int Z), CourseSet>();
        for (var index = 0; index < segments.Count; index++)
        {
            var run = segments[index];
            if (run.YTop <= run.YFloor || !named.TryGetValue(run.Cell, out var top) || top == index) continue;
            beside[run.Cell] = beside.GetValueOrDefault(run.Cell).Union(CourseSet.Span(run.YFloor, run.YTop - 1));
        }
        return beside;
    }

    /// <summary>A run moved from before to after, removing only courses the other runs of its column leave.</summary>
    internal static ((int X, int Z) Cell, CourseSet Before, CourseSet After) Moved(
        (int X, int Z) cell, CourseSet before, CourseSet after, CourseSet others) =>
        (cell, before, after.Union(others.Intersect(before.Except(after))));

    /// <summary>Per column, every course of the solid runs laid there; a run's top is exclusive.</summary>
    public static Dictionary<(int X, int Z), CourseSet> Courses(IEnumerable<ColumnSegment> runs)
    {
        var courses = new Dictionary<(int X, int Z), CourseSet>();
        foreach (var run in runs)
        {
            if (run.YTop <= run.YFloor) continue;
            var laid = CourseSet.Span(run.YFloor, run.YTop - 1);
            courses[(run.X, run.Z)] = courses.TryGetValue((run.X, run.Z), out var seen) ? seen.Union(laid) : laid;
        }
        return courses;
    }

    /// <summary>The carves a layout's stack states, in list order, each as the world build cuts it and named as the
    /// step it is filed under (<see cref="StagedCarve"/>): a Tunnel, a Chamber or a Shaft that is on, its areas
    /// fanned by the symmetry. The column stack passes over them.</summary>
    public static IReadOnlyList<StagedCarve> CarvesOf(SketchLayout? state)
    {
        var (cx, cz, axes) = FrameOf(state);
        var cut = (state?.Modifiers ?? [])
            .Select(modifier => (modifier.Id, Cut: SketchTerraform.CarveOf(modifier, axes, cx, cz)))
            .Where(carve => carve.Cut is not null)
            .ToList();
        var names = StageNames.Counted(cut.Select((carve, at) =>
            StageNames.Of(StageNames.Carve, string.IsNullOrWhiteSpace(carve.Id) ? $"{at + 1}" : carve.Id)));
        return [.. cut.Select((carve, at) => new StagedCarve(names[at], carve.Cut!))];
    }

    /// <summary>The cells of the built ground a paint rule's <c>near</c> holds it to: within its width of the
    /// shape of the one holder it names — a modifier's mask, a line's band or an outline's rim, or a place of
    /// <paramref name="places"/> — on every image the symmetry fans it to, inside and that far past its edge. A
    /// holder naming nothing the map has, or naming both kinds, is near nothing.</summary>
    public static IReadOnlySet<(int X, int Z)> NearCells(SketchLayout? state, PaintNearJson near,
                                                         IReadOnlyDictionary<string, MaskArea> places)
    {
        var (cx, cz, axes) = FrameOf(state);
        IReadOnlyList<MaskArea> areas = (near.Modifier, near.Place) switch
        {
            ({ } modifierId, null) when state?.Modifiers?.FirstOrDefault(entry => entry.Id == modifierId) is { } modifier =>
                SketchTerraform.AreasOf(modifier, axes, cx, cz),
            (null, { } placeId) when places.TryGetValue(placeId, out var place) => MaskArea.Fanned([place], axes, cx, cz),
            _ => [],
        };
        if (areas.Count == 0) return new HashSet<(int X, int Z)>();
        var cells = Built(state).Segments.Select(segment => (segment.X, segment.Z)).ToHashSet();
        return SketchTerraform.Near(areas, cells, Math.Max(0, near.Width));
    }

    /// <summary>How many columns each modifier of <paramref name="state"/> moved, one entry per modifier in list
    /// order: the columns whose rounded top its own run changed, over the ground the modifiers before it left.
    /// A modifier switched off, or one this build does not know, answers zero. One pass over the stack, so the
    /// counts cost a single build of the ground however many modifiers there are.</summary>
    public static IReadOnlyList<(string Id, int Columns)> ModifierChanges(SketchLayout? state)
    {
        var (cx, cz, axes) = FrameOf(state);
        var changed = new List<int>();
        var laid = LaidLayers(state, cx, cz, axes);
        SketchTerraform.Run(state, laid.Segments, axes, cx, cz, laid.Lofted, changed);
        return [.. (state?.Modifiers ?? []).Select((modifier, at) => (modifier.Id, changed[at]))];
    }

    internal static (double Cx, double Cz, IReadOnlyList<string> Axes) FrameOf(SketchLayout? state) =>
        (state?.Setup?.Center?.Cx ?? 0, state?.Setup?.Center?.Cz ?? 0, Symmetry.OrbitAxes(SketchLayout.MirrorModeOf(state)));

    /// <summary>Every layer rasterized in its own Y and shifted by its <c>base_y</c>. A cell may repeat across
    /// layers: a column with a gap (ground and a sky bridge) keeps both segments. A layer repeats a cell only
    /// where a solid it holds meets the column twice (<see cref="LayerGround.Beneath"/>).</summary>
    private static List<ColumnSegment> LayerSegments(SketchLayout? state, double cx, double cz, IReadOnlyList<string> axes) =>
        LaidLayers(state, cx, cz, axes).Segments;

    private static (List<ColumnSegment> Segments, List<ColumnSegment> Drawn, List<BuildStep> First, List<BuildStep> Stood,
                    HashSet<(int X, int Z)> Lofted, Dictionary<(string Layer, int X, int Z), StampId> DrawnBy)
        LaidLayers(SketchLayout? state, double cx, double cz, IReadOnlyList<string> axes)
    {
        var layers = new List<(SketchLayer Layer, LayerGround Ground)>();
        var firstSteps = FirstSteps(state);
        var stack = ResolveLayers(state);
        var rastered = stack.Select(layer => Rastered(layer.Layout, axes, cx, cz)).ToList();
        var (firstOn, laidBy) = FirstOn(firstSteps, stack, rastered);
        for (var at = 0; at < stack.Count; at++)
            layers.Add((stack[at], RasterizeLayout(stack[at].Layout ?? new SketchShapes(), cx, cz, axes, firstOn[at], rastered[at])));
        var firstMoves = firstSteps.Select(_ => new List<Move>()).ToList();
        var stoodMoves = new List<(string Name, SketchShape Shape, List<Move> Moves, HashSet<(int X, int Z)> Sides)>();
        var output = new List<ColumnSegment>();
        var drawn = layers.Any(layer => layer.Ground.Drawn is not null) ? new List<ColumnSegment>() : output;
        var stood = new List<BuildStep>();
        var names = StandingStages(state);
        var lofted = new HashSet<(int X, int Z)>();
        var drawnBy = new Dictionary<(string Layer, int X, int Z), StampId>();
        foreach (var (layer, ground) in layers)
        {
            int by = (int)Math.Round(layer.BaseY);
            Lay(ground, output);
            if (!ReferenceEquals(drawn, output)) Lay(ground.Drawn ?? ground, drawn);
            foreach (var (cell, owner) in (ground.Drawn ?? ground).Owners)
                drawnBy[(layer.Id!, cell.Item1, cell.Item2)] = new StampId(StageNames.Shape, owner.Shape, owner.Image);
            void Lay(LayerGround laid, List<ColumnSegment> into)
            {
                foreach (var kv in laid.Cells)
                    into.Add(new ColumnSegment(kv.Key.Item1, kv.Key.Item2,
                                               kv.Value.Floor + by, kv.Value.Top + by, layer.Id!));
                foreach (var run in laid.Beneath)
                    into.Add(new ColumnSegment(run.X, run.Z, run.Floor + by, run.Top + by, layer.Id!));
            }
            foreach (var ((cellLayer, x, z), step) in laidBy)
                if (cellLayer == layer.Id && ground.Cells.TryGetValue((x, z), out var now)
                    && (ground.Drawn ?? ground).Cells.TryGetValue((x, z), out var was) && was.Top != now.Top)
                    firstMoves[step].Add(new Move((x, z), (was.Floor + by, was.Top + by), (now.Floor + by, now.Top + by)));
            foreach (var (shape, moved, sides) in ground.Stood)
            {
                if (SideLoft.Is(shape) && Holds(shape)) lofted.UnionWith(moved.Select(column => column.Cell));
                stoodMoves.Add((names[stoodMoves.Count], shape, [.. moved.Select(column =>
                    new Move(column.Cell, (column.Was.Floor + by, column.Was.Top + by), (column.Now.Floor + by, column.Now.Top + by)))], sides));
            }
        }
        static IEnumerable<((int X, int Z) Cell, CourseSet Before, CourseSet After)> Columns(List<Move> moves) => moves.Select(move =>
            (move.Cell, CourseSet.Span(move.Was.Floor, move.Was.Top - 1), CourseSet.Span(move.Now.Floor, move.Now.Top - 1)));
        foreach (var (name, shape, moves, sides) in stoodMoves)
            stood.Add(BuildStep.Between(name, ShapeMesh.Is(shape) ? BuildStepKinds.Mesh : GroundLaying.Of(shape), Columns(moves))
                      with { Hold = HoldOf(shape), Sides = sides });
        return (output, drawn, [.. firstSteps.Select((first, at) => BuildStep.Between(first.Step.Stage, first.Step.Kind, Columns(firstMoves[at])))
            .Select((moved, at) => firstSteps[at].Step with { Courses = moved.Courses, Removed = moved.Removed })], stood, lofted, drawnBy);
    }

    private readonly record struct Move((int X, int Z) Cell, (int Floor, int Top) Was, (int Floor, int Top) Now);

    /// <summary>The places, among a layer's shapes, of its standing shapes in the order they settle: document
    /// order, with every mesh after every other.</summary>
    internal static List<int> SettleOrder(IReadOnlyList<SketchShape> shapes)
    {
        var standing = Enumerable.Range(0, shapes.Count).Where(order => IsErected(shapes[order])).ToList();
        return [.. standing.Where(order => !ShapeMesh.Is(shapes[order])), .. standing.Where(order => ShapeMesh.Is(shapes[order]))];
    }

    /// <summary>The stage each standing shape is laid as, in the order they settle: layer by layer, and within a
    /// layer in <see cref="SettleOrder"/>. A stage is <c>shape &lt;id&gt;</c>, counted where an id is stated more than once
    /// (<see cref="StageNames"/>).</summary>
    internal static IReadOnlyList<string> StandingStages(SketchLayout? state) =>
        StageNames.Counted(SketchLayout.Stack(state).SelectMany(layer =>
            SettleOrder(layer.Layout?.Shapes ?? []).Select(order => StageNames.Of(StageNames.Shape, layer.Layout!.Shapes![order].Id!))));

    /// <summary>How each play room meets the stack. A room stating a height — compiled from a plan, or corrected by
    /// an author — stands at it, and one stating <c>relief_scope: hold</c> keeps the ground it was drawn on; both are
    /// held. Every other room rides:
    /// its region and its house's wings move as one by the median change the stack made under them, so its floor
    /// stays level on the ground the modifiers left. A wing reads what its region states.</summary>
    internal static (HashSet<(int X, int Z)> Held, List<HashSet<(int X, int Z)>> Riding, Dictionary<(int X, int Z), int> Stated)
        RoomRelations(SketchLayout? state)
    {
        var held = new HashSet<(int X, int Z)>();
        var riding = new Dictionary<string, HashSet<(int X, int Z)>>(StringComparer.Ordinal);
        var stated = new Dictionary<(int X, int Z), int>();
        foreach (var layer in ResolveLayers(state))
            foreach (var (shape, region) in Rooms(layer.Shapes))
            {
                var cells = CellsOf(shape).ToList();
                if (region.Height is { } height)
                {
                    var top = (int)Math.Floor((region.Floor ?? 0) + height + 0.5);
                    foreach (var cell in cells) stated[cell] = top;
                }
                if (RoomHolds(region)) held.UnionWith(cells);
                else
                {
                    if (!riding.TryGetValue(region.Id, out var together)) riding[region.Id] = together = [];
                    together.UnionWith(cells);
                }
            }
        return (held, [.. riding.Values], stated);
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
    internal static IReadOnlyList<FirstStep> FirstSteps(SketchLayout? state)
    {
        var (cx, cz, axes) = FrameOf(state);
        var baseOf = new Dictionary<string, int>(StringComparer.Ordinal);
        var rooms = new Dictionary<(string Layer, int X, int Z), int?>();
        var stated = RoomRelations(state).Stated;
        foreach (var layer in ResolveLayers(state))
        {
            var by = (int)Math.Round(layer.BaseY);
            baseOf[layer.Id!] = by;
            foreach (var (shape, region) in Rooms(layer.Shapes))
                if (RoomHolds(region))
                    foreach (var cell in CellsOf(shape))
                    {
                        foreach (var axis in axes)
                            rooms.TryAdd((layer.Id!, Symmetry.ApplyCell(cell.X, cell.Z, axis, cx, cz).X,
                                          Symmetry.ApplyCell(cell.X, cell.Z, axis, cx, cz).Z), null);
                        rooms[(layer.Id!, cell.X, cell.Z)] = stated.TryGetValue(cell, out var top) ? top - by : null;
                    }
        }
        var steps = new List<FirstStep>();
        if (rooms.Count > 0)
            steps.Add(new FirstStep(new BuildStep(RoomsStage, BuildStepKinds.Room, new Dictionary<(int X, int Z), CourseSet>())
                { Hold = GroundHold.Place }, rooms));
        var placed = rooms.Keys.ToHashSet();
        foreach (var copies in EnclosuresOf(state, cx, cz, axes))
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
            foreach (var (part, hold, tops) in new[] { (Enclosure.TreadsPart, GroundHold.Structure, treads), (Enclosure.PlatesPart, GroundHold.Place, plates) })
                if (tops.Count > 0 && drawn.Laid.Contains(part))
                    steps.Add(new FirstStep(new BuildStep(drawn.StageOf(part), BuildStepKinds.Enclosure,
                        new Dictionary<(int X, int Z), CourseSet>()) { Hold = hold, Thing = drawn.Id, Part = part }, tops));
        }
        return steps;
    }

    private static (List<Dictionary<(int X, int Z), int?>> On, Dictionary<(string Layer, int X, int Z), int> LaidBy) FirstOn(
        IReadOnlyList<FirstStep> steps, IReadOnlyList<SketchLayer> stack, IReadOnlyList<Rastering?> rastered)
    {
        var on = stack.Select(_ => new Dictionary<(int X, int Z), int?>()).ToList();
        var laidBy = new Dictionary<(string Layer, int X, int Z), int>();
        var index = stack.Select((layer, at) => (layer.Id!, at)).ToDictionary(entry => entry.Item1, entry => entry.at, StringComparer.Ordinal);
        var terrain = stack.Select(layer => !layer.OfThing && !layer.SeatsOnGround).ToList();
        for (var step = 0; step < steps.Count; step++)
            foreach (var ((layer, x, z), top) in steps[step].Tops)
            {
                if (!index.TryGetValue(layer, out var at)) continue;
                on[at].TryAdd((x, z), null);
                if (top is not { } laid) continue;
                var world = laid + (int)Math.Round(stack[at].BaseY);
                var lays = steps[step].Step.Kind == BuildStepKinds.Room ? TopTerrain(stack, rastered, terrain, (x, z)) ?? at : at;
                on[lays][(x, z)] = world - (int)Math.Round(stack[lays].BaseY);
                laidBy[(stack[lays].Id!, x, z)] = step;
            }
        return (on, laidBy);
    }

    private static int? TopTerrain(IReadOnlyList<SketchLayer> stack, IReadOnlyList<Rastering?> rastered, IReadOnlyList<bool> terrain, (int X, int Z) cell)
    {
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
    internal static (HashSet<(int X, int Z)> Held, List<(string Mode, HashSet<(int X, int Z)> Cells)> Riders)
        StackRelations(SketchLayout? state)
    {
        var (held, riding, _) = RoomRelations(state);
        foreach (var step in FirstSteps(state)) held.UnionWith(step.Tops.Keys.Select(cell => (cell.X, cell.Z)));
        var riders = riding.Select(cells => (ReliefScopes.Ride, cells)).ToList();
        var (cx, cz, axes) = FrameOf(state);
        foreach (var layer in ResolveLayers(state))
        {
            var stated = layer.Shapes.Where(shape => Holds(shape) || RideMode(shape) is not null).ToList();
            foreach (var (shape, copy) in WithImages(layer, stated, axes, cx, cz))
            {
                if (RideMode(shape) is { } mode) riders.Add((mode, [.. CellsOf(copy)]));
                else held.UnionWith(CellsOf(copy));
            }
        }
        return (held, riders);
    }

    /// <summary>The columns of every mesh's outline, its symmetry images included as <see cref="StackRelations"/>
    /// counts them.</summary>
    internal static HashSet<(int X, int Z)> MeshCells(SketchLayout? state)
    {
        var ids = ResolveLayers(state).SelectMany(layer => layer.Shapes).Where(shape => IsErected(shape) && ShapeMesh.Is(shape))
                                      .Select(shape => shape.Id).ToHashSet(StringComparer.Ordinal);
        return ids.Count == 0 ? [] : [.. ShapeCells(state, ids).Values.SelectMany(cells => cells)];
    }

    /// <summary>The columns of each named shape, its symmetry images included as <see cref="StackRelations"/>
    /// counts them. A shape id the document does not hold has no entry.</summary>
    internal static Dictionary<string, HashSet<(int X, int Z)>> ShapeCells(SketchLayout? state, IReadOnlySet<string> ids)
    {
        var cells = new Dictionary<string, HashSet<(int X, int Z)>>(StringComparer.Ordinal);
        var (cx, cz, axes) = FrameOf(state);
        foreach (var layer in ResolveLayers(state))
            foreach (var (shape, copy) in WithImages(layer, layer.Shapes.Where(shape => ids.Contains(shape.Id)).ToList(), axes, cx, cz))
            {
                if (!cells.TryGetValue(shape.Id, out var own)) cells[shape.Id] = own = [];
                own.UnionWith(CellsOf(copy));
            }
        return cells;
    }

    /// <summary>The columns every shape on every layer covers, each symmetry image of it apart, as
    /// <see cref="StackRelations"/> counts the images: what a picture outlines to show the shapes a sketch is drawn
    /// from. A subtracting shape is listed too, with its operation.</summary>
    public static IReadOnlyList<(string Layer, string Shape, string Operation, Geom.Columns Columns)> ShapeOutlines(SketchLayout? state)
    {
        var outlines = new List<(string, string, string, Geom.Columns)>();
        var (cx, cz, axes) = FrameOf(state);
        foreach (var layer in ResolveLayers(state))
            foreach (var (shape, copy) in WithImages(layer, layer.Shapes, axes, cx, cz))
                if (Geom.Columns.Of(CellsOf(copy).Select(column => (Column)column)) is { IsEmpty: false } covered)
                    outlines.Add((layer.Id!, shape.Id, shape.Operation, covered));
        return outlines;
    }

    /// <summary>Each shape of <paramref name="shapes"/> paired with itself and then, where its group mirrors or
    /// its layer has no groups, with each of its images under the axes.</summary>
    private static IEnumerable<(SketchShape Shape, SketchShape Copy)> WithImages(
        SketchLayer layer, List<SketchShape> shapes, IReadOnlyList<string> axes, double cx, double cz)
    {
        var mirroring = layer.Groups.Count == 0
            ? shapes
            : shapes.Where(shape => layer.Groups.Any(group => group.Mirrors && group.ShapeIds.Contains(shape.Id))).ToList();
        foreach (var shape in shapes)
        {
            yield return (shape, shape);
            if (!mirroring.Contains(shape)) continue;
            foreach (var axis in axes) yield return (shape, MirrorShape(shape, axis, cx, cz, axes));
        }
    }

    private static bool Holds(SketchShape shape)
        => shape.Role is null && shape.Operation != ShapeOperations.Subtract
           && (shape.ReliefScope == ReliefScopes.Hold
               || SketchSolids.Is(shape) && shape.ReliefScope is not (ReliefScopes.Ride or ReliefScopes.Follow)
               || IsErected(shape) && !ShapeMesh.Is(shape) && ModeOf(shape) == HeightModes.Level);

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
        return IsErected(shape) && !ShapeMesh.Is(shape) && ModeOf(shape) is var mode && mode != HeightModes.Level ? mode : null;
    }

    /// <summary>The columns one shape covers as drawn, without its symmetry images.</summary>
    public static Geom.Columns CoveredBy(SketchShape shape) => Geom.Columns.Of(CellsOf(shape).Select(column => (Column)column));

    private static IEnumerable<(int X, int Z)> CellsOf(SketchShape shape)
        => shape.Image is { } image && !SketchSolids.Is(shape) ? image.Cells()
         : ShapeOf(shape).Cells();

    /// <summary>Every thing that seats on the ground, moved down onto it, and the terrain over its seat
    /// taken out.
    ///
    /// <para>The seat is the <b>lowest</b> solid column under the columns the thing <b>rests on</b> — those
    /// whose own span starts at its lowest course — one course down, so a sculpture settles into a slope
    /// rather than perching on its high corner. Reading the whole shadow instead would seat a thing on
    /// whatever its overhang happens to pass over: a crane's jib reaching out across a harbour would find the
    /// seabed and take the crane down to it. This is the seat the dressing pass already takes for a placed
    /// prop, which reads a prop's resting course for the same
    /// reason. Every footprint column is then cleared from the seated course up, which is what lets a made
    /// thing dig into a bank instead of having the bank stand through it, and the ground outside its
    /// footprint keeps its height.</para>
    ///
    /// <para><b>One seat per thing, never one per layer.</b> A sculpture's column runs are split across
    /// as many layers as its busiest column is deep, and seating each of those on its own footprint would
    /// move them by different amounts and take the thing apart. Layers naming the same <c>prop</c> are seated
    /// together, over the union of what they cover; a layer naming none is its own thing.</para></summary>
    private static List<ColumnSegment> Seat(SketchLayout? state, List<ColumnSegment> segments)
    {
        var layers = ResolveLayers(state);
        var seated = layers.Where(layer => layer.SeatsOnGround).ToList();
        if (seated.Count == 0) return segments;

        var thingOf = seated.ToDictionary(layer => layer.Id!, layer => layer.Whole, StringComparer.Ordinal);

        // The ground every seat is measured against is what the thing is not: terrain, and any thing
        // that states its own absolute height.
        var groundTop = new Dictionary<(int X, int Z), int>();
        foreach (var segment in segments)
            if (!thingOf.ContainsKey(segment.Layer))
                groundTop[segment.Cell] = Math.Max(groundTop.GetValueOrDefault(segment.Cell, int.MinValue),
                                                   segment.YTop);

        // Per thing: the columns it covers, the lowest floor it states over them, and the floor each
        // column's own span starts at — the last is what separates the feet from the overhang.
        var footprint = new Dictionary<string, HashSet<(int X, int Z)>>(StringComparer.Ordinal);
        var lowest = new Dictionary<string, int>(StringComparer.Ordinal);
        var startsAt = new Dictionary<(string Thing, int X, int Z), int>();
        foreach (var segment in segments)
        {
            if (!thingOf.TryGetValue(segment.Layer, out var thing)) continue;
            if (!footprint.TryGetValue(thing, out var cells)) footprint[thing] = cells = [];
            cells.Add(segment.Cell);
            lowest[thing] = Math.Min(lowest.GetValueOrDefault(thing, int.MaxValue), segment.YFloor);
            var key = (thing, segment.Cell.X, segment.Cell.Z);
            startsAt[key] = Math.Min(startsAt.GetValueOrDefault(key, int.MaxValue), segment.YFloor);
        }

        var drop = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (thing, cells) in footprint)
        {
            var rests = cells.Where(cell => startsAt[(thing, cell.X, cell.Z)] == lowest[thing]).ToList();
            var under = rests.Where(groundTop.ContainsKey).Select(cell => groundTop[cell]).ToList();
            if (under.Count == 0) continue;                       // nothing to seat on — SK16 says so
            drop[thing] = under.Min() - 1 - lowest[thing];
        }
        if (drop.Count == 0) return segments;

        // The course each thing's footprint is cleared from, so the bank it digs into stops there.
        var cutTo = new Dictionary<(int X, int Z), int>();
        foreach (var (thing, cells) in footprint)
        {
            if (!drop.TryGetValue(thing, out var moved)) continue;
            var floor = lowest[thing] + moved;
            foreach (var cell in cells)
                cutTo[cell] = Math.Min(cutTo.GetValueOrDefault(cell, int.MaxValue), floor);
        }

        var settled = new List<ColumnSegment>(segments.Count);
        foreach (var segment in segments)
        {
            if (thingOf.TryGetValue(segment.Layer, out var thing))
            {
                var moved = drop.GetValueOrDefault(thing, 0);
                settled.Add(segment with { YFloor = segment.YFloor + moved, YTop = segment.YTop + moved });
                continue;
            }
            if (!cutTo.TryGetValue(segment.Cell, out var top) || segment.YTop <= top)
            {
                settled.Add(segment);
                continue;
            }
            if (segment.YFloor < top) settled.Add(segment with { YTop = top });
        }
        return settled;
    }

    /// <summary>Lowers the floor of every layer that states an <see cref="SketchLayer.Underside"/> to the
    /// underside its columns' tops hang, once the modifiers and the seats have settled those tops.
    ///
    /// <para>A column's floor is the lower of the flat floor its shapes state and the tapered one, so an
    /// underside only ever adds rock beneath the slab. Where the terrain of another layer stands under the
    /// column and the floor would leave <see cref="Underside.Clear"/> blocks or fewer over it, the floor is that
    /// terrain's top instead and the two join. Only terrain layers are rested on: a thing is not ground.
    /// A shape named in <see cref="UndersideSpec.Sheer"/> makes the air beside it, within the layer's footprint,
    /// a sheer side.</para></summary>
    private static List<ColumnSegment> Hang(SketchLayout? state, List<ColumnSegment> segments, double cx, double cz,
                                            IReadOnlyList<string> axes)
    {
        var layers = ResolveLayers(state);
        var hung = layers.Where(layer => layer.Underside is not null).ToList();
        if (hung.Count == 0) return segments;

        var mode = SketchLayout.MirrorModeOf(state);
        var things = layers.Where(layer => layer.OfThing).Select(layer => layer.Id!).ToHashSet(StringComparer.Ordinal);
        var ground = segments.Where(segment => !things.Contains(segment.Layer))
                             .ToLookup(segment => segment.Cell);
        var lowered = new Dictionary<(string Layer, int X, int Z), int>();
        foreach (var layer in hung)
        {
            var spec = layer.Underside!;
            var tops = new Dictionary<(int X, int Z), int>();
            foreach (var segment in segments.Where(segment => segment.Layer == layer.Id))
                tops[segment.Cell] = Math.Max(tops.GetValueOrDefault(segment.Cell, int.MinValue), segment.YTop);

            var floors = Underside.Floors(tops, SheerSide(layer, spec, tops, axes, cx, cz), spec, mode, cx, cz);
            foreach (var segment in segments.Where(segment => segment.Layer == layer.Id))
            {
                var floor = Math.Min(segment.YFloor, floors[segment.Cell]);
                var below = ground[segment.Cell].Where(other => other.Layer != layer.Id && other.YTop <= segment.YFloor)
                                                .Select(other => other.YTop).DefaultIfEmpty(int.MinValue).Max();
                if (below != int.MinValue && Underside.Rests(floor, below)) floor = below;
                lowered[(layer.Id!, segment.X, segment.Z)] = floor;
            }
        }
        return [.. segments.Select(segment =>
            lowered.TryGetValue((segment.Layer, segment.X, segment.Z), out var floor) ? segment with { YFloor = floor } : segment)];
    }

    /// <summary>The air cells beside the named shapes of <paramref name="layer"/>, symmetry images included:
    /// the four neighbours of each of their columns that the layer does not hold.</summary>
    private static HashSet<(int X, int Z)> SheerSide(SketchLayer layer, UndersideSpec spec,
                                                     Dictionary<(int X, int Z), int> footprint,
                                                     IReadOnlyList<string> axes, double cx, double cz)
    {
        var air = new HashSet<(int X, int Z)>();
        if (spec.Sheer is not { Count: > 0 } named) return air;
        var shapes = layer.Shapes.Where(shape => named.Contains(shape.Id)).ToList();
        foreach (var (_, copy) in WithImages(layer, shapes, axes, cx, cz))
            foreach (var (x, z) in CellsOf(copy).Where(footprint.ContainsKey))
                foreach (var (dx, dz) in Neighbours4)
                    if (!footprint.ContainsKey((x + dx, z + dz))) air.Add((x + dx, z + dz));
        return air;
    }

    /// <summary>The columns covered by every shape that says it is not ground to dress
    /// (<see cref="SketchShape.KeepClear"/>), over every layer and through the symmetry fan — what the
    /// dressing pass takes as a keep-out so a road does not repaint a town wall's top course and a channel
    /// does not cut one down to its water line.
    ///
    /// <para>The marked shapes are rasterized on their own, so what comes back is their footprint rather
    /// than what survives the set algebra of the whole layer: a shape that says keep off means the ground it
    /// covers, whatever is later drawn over it. Group membership still decides the fan, so a marked shape on
    /// a mirrored group keeps its images clear too.</para></summary>
    public static HashSet<(int X, int Z)> KeepClearCells(SketchLayout? state)
    {
        var cx = state?.Setup?.Center?.Cx ?? 0;
        var cz = state?.Setup?.Center?.Cz ?? 0;
        var axes = Symmetry.OrbitAxes(SketchLayout.MirrorModeOf(state));

        var kept = new HashSet<(int X, int Z)>();
        foreach (var layer in ResolveLayers(state))
        {
            if (layer.Layout is not { } layout) continue;
            var marked = layout.Shapes.Where(shape => shape.KeepClear).ToList();
            if (marked.Count == 0) continue;
            var only = new SketchShapes { Shapes = marked, Groups = layout.Groups };
            foreach (var cell in RasterizeLayout(only, cx, cz, axes).Cells.Keys)
                kept.Add(cell);
        }
        return kept;
    }

    /// <summary>Maps every cell an add shape covers to the id of the group that shape belongs to, later
    /// layers over earlier ones. A cell no grouped shape covers is absent.</summary>
    public static Dictionary<(int X, int Z), string> GroupOwners(string layoutJson)
    {
        var groupOfShape = GroupsOfShapes(SketchLayout.Parse(layoutJson));
        var owners = new Dictionary<(int X, int Z), string>();
        foreach (var ((layer, x, z), owner) in TerrainOwners(layoutJson))
            if (groupOfShape.TryGetValue((layer, owner.Shape), out var groupId)) owners[(x, z)] = groupId;
        return owners;
    }

    /// <summary>The surface the board builds, as one height field per group: each column's highest top,
    /// gathered under the group whose shape forms it. Ground another group stands on top of — a wall over a
    /// hillside, a deck on its own layer — is that other group's.
    ///
    /// <para>The heights are the build's own columns (<see cref="RasterizeColumns(SketchLayout?)"/>), every layer
    /// stacked, every modifier run and every thing seated. The continuous surface sits half a block above
    /// each top, so a contour at a whole level runs along the edge where the ground first stands at that level
    /// rather than through the middle of the step above it.</para></summary>
    public static Dictionary<string, HeightField> BuiltSurfaces(string layoutJson)
    {
        var state = SketchLayout.Parse(layoutJson);
        var groupOfShape = GroupsOfShapes(state);
        var owners = TerrainOwners(layoutJson);

        var tops = new Dictionary<(int X, int Z), (int Top, string Layer)>();
        foreach (var column in RasterizeColumns(state))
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
            var bounds = ColumnRect.Around(cells.Select(cell => (cell.X, cell.Z)));
            var footprint = new Footprint(bounds.MinX, bounds.MinZ, bounds.Width, bounds.Depth);
            footprint.Add(cells.Select(cell => (cell.X, cell.Z)));
            var blocks = new int[footprint.Cells];
            var continuous = new double[footprint.Cells];
            foreach (var (x, z, top) in cells)
            {
                blocks[footprint.Index(x, z)] = top;
                continuous[footprint.Index(x, z)] = top + 0.5;
            }
            surfaces[groupId] = new HeightField(footprint, continuous, blocks);
        }
        return surfaces;
    }

    /// <summary>Which group each layer's shapes belong to, by layer and shape id.</summary>
    private static Dictionary<(string Layer, string Shape), string> GroupsOfShapes(SketchLayout? state)
    {
        var groupOfShape = new Dictionary<(string Layer, string Shape), string>();
        foreach (var layer in SketchLayout.Stack(state))
            foreach (var group in layer.Groups)
                foreach (var shapeId in group.ShapeIds)
                    if (group.Id is { } groupId) groupOfShape[(layer.Id!, shapeId)] = groupId;
        return groupOfShape;
    }

    /// <summary>The terrain shape forming each column's surface on each layer. Only terrain answers: a
    /// role-tagged shape belongs to no group — an annotation is never added to an island's own ShapeIds — so
    /// letting one own a cell would drop that cell's group rather than report it.</summary>
    private static Dictionary<(string Layer, int X, int Z), (string Shape, int Image)> TerrainOwners(string layoutJson)
        => ShapeScopeOwners(layoutJson, shape => shape.Role is null);

    /// <summary>Maps every cell a <em>painted</em> shape covers, on the layer that covers it, to that shape's
    /// id and the image of it that covers the cell — the scope <c>TerrainThemeScope</c> resolves a cell's
    /// paint through. A shape is painted when it states a theme or a material: the two are one question — what
    /// covers this cell — answered at two grains, so they resolve an overlap through one traversal and by one
    /// rule.</summary>
    public static Dictionary<(string Layer, int X, int Z), (string Shape, int Image)> ShapeThemeOwners(string layoutJson)
        => ShapeScopeOwners(layoutJson, shape => shape.Theme is not null || shape.Material is not null);

    /// <summary>Maps every cell a scoped shape covers, keyed by the layer it covers it on, to that shape's
    /// id and the orbit image that claimed the cell. The primary footprint is image 0; each mirroring group's
    /// copies keep the shape id and are image <c>k</c> for the <c>k</c>-th axis of
    /// <see cref="Symmetry.OrbitAxes"/>, counted from 1 — the same <c>k</c> <see cref="Symmetry.Point"/> takes.
    /// The image is read off the fan, so a shape drawn on the far half of an unmirrored group is image 0 there.
    ///
    /// <para><b>Paint follows the shape that forms the surface.</b> Among the shapes covering a column, only
    /// those reaching its visible top may own the paint on it, and among <em>those</em> the smallest area
    /// wins — the most specific scope. Height first is what stops a shape running <em>under</em> another from
    /// painting a surface it does not form, which is what a tier given an organic edge by the tier below
    /// does; area second is what keeps a patch a scope, since two shapes at one height are a theme scoped to
    /// a patch and the smaller one is the scope. It is the across-layer rule read within one layer: each
    /// surface shows its own paint. A shape stating a <c>height_mode</c> is outside the height test both ways
    /// — it stands in the terrain rather than being it, and the top it settles at is read against the ground under
    /// its own footprint when this runs.</para>
    ///
    /// <para><b>A role-tagged shape is a scope over ground it did not place.</b> It is the plan's own piece —
    /// a spawn, a wool room, the building footprint inside one — drawn over terrain the fused island already
    /// holds, so it says what paints its cells without ever being the surface another shape is measured
    /// against. That is the erected reading exactly, and it is what lets a room's ground be stated: the plinth
    /// the build levels under a footprint is finished by the theme scoped there, and without this there is no
    /// shape to scope one to. Area still decides between it and the island under it, so the room's own
    /// rectangle wins on its own footprint.</para>
    ///
    /// <para><paramref name="isScope"/> says which annotation makes a shape a scope, so paint and planting
    /// resolve through one traversal rather than two that could disagree about which shape owns a contested
    /// cell — and each caller keeps its own rule for what counts, since what makes a shape a paint scope and
    /// what makes it a planting one are not the same question. It is also where a caller reading terrain
    /// rather than paint excludes the annotations. Only add shapes the predicate answers for can own a cell;
    /// subtracts and enclosures are skipped entirely, since an enclosure forms no surface on the layer it is
    /// drawn on: the ground over its roof is that layer's, and its own thing layer is scoped apart. Void cells
    /// that no surface stands on are harmless: a consumer only reads owners where a column is solid.</para></summary>
    public static Dictionary<(string Layer, int X, int Z), (string Shape, int Image)> ShapeScopeOwners(
        string layoutJson, Func<SketchShape, bool> isScope)
    {
        var state = SketchLayout.Parse(layoutJson);
        var cx = state?.Setup?.Center?.Cx ?? 0;
        var cz = state?.Setup?.Center?.Cz ?? 0;
        var axes = Symmetry.OrbitAxes(SketchLayout.MirrorModeOf(state));

        var claimed = new Dictionary<(string Layer, int X, int Z),
                                     (int Ground, string? Owner, int Image, long Area, bool Standing, int Top)>();
        var layerId = "";

        void Claim(SketchShape shape, int image)
        {
            if (shape.Operation is ShapeOperations.Subtract or ShapeOperations.Enclose) return;
            // A shape that says how its top is decided stands IN the terrain rather than being it, and what
            // it settles at is read against the ground under its own footprint — so it is always a candidate
            // and never sets the surface another shape is measured against. A role-tagged shape stands in it
            // the same way for the opposite reason: it places no terrain at all, and the ground it annotates
            // is already there.
            var standing = IsErected(shape) || shape.Role is not null;
            var scopes = isScope(shape);
            var cells = RasterShape(shape).ToList();
            long area = cells.Count;

            foreach (var (x, z, top, _) in cells)
            {
                var key = (layerId, x, z);
                if (!claimed.TryGetValue(key, out var held))
                    held = (Ground: int.MinValue, Owner: null, Image: 0, Area: 0L, Standing: false, Top: int.MinValue);

                if (!standing && top > held.Ground)
                {
                    held.Ground = top;
                    // Only a shape reaching the surface may own the paint on it: one running UNDER another
                    // forms no surface there, and the theme a column wears is the theme of what it shows.
                    if (held.Owner is not null && !held.Standing && held.Top < held.Ground) held.Owner = null;
                }

                // Among the shapes that do reach it, the smallest area still wins — two at one height are a
                // theme scoped to a patch, and the smaller one is the scope.
                if (scopes && (standing || top == held.Ground) && (held.Owner is null || area < held.Area))
                {
                    held.Owner = shape.Id;
                    held.Image = image;
                    held.Area = area;
                    held.Standing = standing;
                    held.Top = top;
                }

                claimed[key] = held;
            }
        }

        foreach (var layer in ResolveLayers(state))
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
                for (var image = 1; image <= axes.Length; image++)
                    foreach (var s in shapes) Claim(MirrorShape(s, axes[image - 1], cx, cz, axes), image);
            }
            else
            {
                var byId = shapes.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
                foreach (var meta in metas.Where(m => m.Mirrors))
                    foreach (var id in meta.ShapeIds.Where(byId.ContainsKey))
                        for (var image = 1; image <= axes.Length; image++)
                            Claim(MirrorShape(byId[id], axes[image - 1], cx, cz, axes), image);
            }
        }
        return claimed.Where(entry => entry.Value.Owner is not null)
                      .ToDictionary(entry => entry.Key, entry => (entry.Value.Owner!, entry.Value.Image));
    }

    // Layers to rasterize, in draw order — read through the document's one stack reader.
    private static IReadOnlyList<SketchLayer> ResolveLayers(SketchLayout? state) => SketchLayout.Stack(state);

    /// <summary>One layer's ground: <see cref="Cells"/> holds each solid column once, as the span the set algebra
    /// settled on, and <see cref="Beneath"/> the spans under that one in the columns where a solid on the layer
    /// stands apart from what else is there — a torus on its edge, whose hole a column passes through, or a
    /// sphere hung over the layer's ground.
    /// <para><see cref="Drawn"/> is the layer before any standing shape settled, the layer itself where none
    /// stands, and <see cref="Stood"/> names each standing shape in document order with the courses its settling
    /// raised or cut per column, its images' columns among them, and the columns only its lofted sides
    /// moved.</para></summary>
    private sealed record LayerGround(Dictionary<(int, int), (int Top, int Floor)> Cells, List<(int X, int Z, int Floor, int Top)> Beneath)
    {
        public LayerGround? Drawn { get; init; }
        public IReadOnlyDictionary<(int, int), (string Shape, int Image)> Owners { get; init; } = new Dictionary<(int, int), (string Shape, int Image)>();
        public IReadOnlyList<(SketchShape Shape, List<((int X, int Z) Cell, (int Floor, int Top) Was, (int Floor, int Top) Now)> Moved, HashSet<(int X, int Z)> Sides)> Stood { get; init; } = [];
    }

    /// <summary>One column a standing shape settled: which shape, by its place among the layer's shapes, on which
    /// of the layer's halves (0 the drawn one, then each image in the order it is met), the top it found and the
    /// top it left, whether the settling is what claimed the column, and whether a lofted side of the shape made
    /// it.</summary>
    private readonly record struct Settling(int Shape, int Half, (int X, int Z) Cell, int Was, int Now, bool Claims, bool Side = false);

    private const int FirstStepShape = -1;

    private sealed record LayerHalf(Dictionary<(int, int), (int Top, int Floor)> Cells, HashSet<(int, int)>? Claimed,
                                    Dictionary<(int, int), string> Owners, int Image);

    private sealed record Rastering(Dictionary<(int, int), (int Top, int Floor)> Cells, HashSet<(int, int)> Claimed,
                                    List<(int X, int Z, int Floor, int Top)> Spare,
                                    List<(Dictionary<(int, int), (int Top, int Floor)> Cells, HashSet<(int, int)> Claimed,
                                          Dictionary<(int, int), string> Owners)> Copies, Dictionary<(int, int), string> Owners)
    {
        public IEnumerable<Dictionary<(int, int), (int Top, int Floor)>> Images { get; init; } = [];
    }

    private static Rastering? Rastered(SketchShapes? layout, IReadOnlyList<string> axes, double cx, double cz)
    {
        if (layout?.Shapes is not { Count: > 0 } shapes) return null;
        var spare = new List<(int X, int Z, int Floor, int Top)>();
        var owners = new Dictionary<(int, int), string>();
        var cells = RasterGroup(shapes, out var claimed, spare, owners);
        var copies = new List<(Dictionary<(int, int), (int Top, int Floor)> Cells, HashSet<(int, int)> Claimed,
                               Dictionary<(int, int), string> Owners)>();
        var metas = layout.Groups ?? [];
        if (metas.Count == 0)
            return new Rastering(cells, claimed, spare, copies, owners)
            {
                Images = axes.Select(axis => cells.ToDictionary(cell => ((int, int))Symmetry.ApplyCell(cell.Key.Item1, cell.Key.Item2, axis, cx, cz), cell => cell.Value))
                             .ToList(),
            };
        var orderOf = new Dictionary<string, int>();
        for (var order = shapes.Count - 1; order >= 0; order--) orderOf[shapes[order].Id] = order;
        foreach (var meta in metas.Where(m => m.Mirrors))
        {
            var groupShapes = meta.ShapeIds.Where(orderOf.ContainsKey).Select(id => orderOf[id]).ToList();
            foreach (var axis in axes)
            {
                var mirroredOwners = new Dictionary<(int, int), string>();
                copies.Add((RasterGroup(groupShapes.Select(order => MirrorShape(shapes[order], axis, cx, cz, axes)), out var mirroredClaims, spare, mirroredOwners),
                            mirroredClaims, mirroredOwners));
            }
        }
        return new Rastering(cells, claimed, spare, copies, owners) { Images = copies.Select(copy => copy.Cells).ToList() };
    }

    // One layer → its solid (x,z) cells with layer-local columns (primary + opted-in group mirror copies).
    private static LayerGround RasterizeLayout(
        SketchShapes layout, double cx, double cz, IReadOnlyList<string> axes,
        IReadOnlyDictionary<(int X, int Z), int?>? first = null, Rastering? rastered = null)
    {
        first ??= new Dictionary<(int X, int Z), int?>();
        var shapes = layout?.Shapes ?? [];
        if (shapes.Count == 0) return new LayerGround([], []);

        rastered ??= Rastered(layout, axes, cx, cz)!;
        var copyAt = 0;
        var (spare, claimed) = (rastered.Spare, rastered.Claimed);
        var drawn = new LayerHalf(rastered.Cells, claimed, rastered.Owners, 0);
        var halves = new List<LayerHalf> { drawn };
        var metas = layout?.Groups ?? [];
        var settled = new List<Settling>();
        void LayFirst(Dictionary<(int, int), (int Top, int Floor)> cells, int half)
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
        var images = new List<(int Order, int Half, string Axis)>();
        var closed = first.Keys.Select(cell => ((int, int))cell).ToHashSet();
        Erect(drawn.Cells, [.. shapes.Select((shape, order) => (shape, order))], claimed, closed, settled, half: 0, axes, cx, cz, sides);

        if (metas.Count == 0)
        {
            // No group metadata (hand-authored): mirror the whole primary footprint (height is invariant).
            var primarySpare = spare.ToList();
            var primarySettled = settled.ToList();
            foreach (var axis in axes)
            {
                var mirrored = new Dictionary<(int, int), (int Top, int Floor)>();
                var mirroredOwners = new Dictionary<(int, int), string>();
                foreach (var (k, v) in drawn.Cells) mirrored[Symmetry.ApplyCell(k.Item1, k.Item2, axis, cx, cz)] = v;
                foreach (var (k, owner) in drawn.Owners) mirroredOwners[Symmetry.ApplyCell(k.Item1, k.Item2, axis, cx, cz)] = owner;
                foreach (var run in primarySpare)
                {
                    var (x, z) = Symmetry.ApplyCell(run.X, run.Z, axis, cx, cz);
                    spare.Add((x, z, run.Floor, run.Top));
                }
                settled.AddRange(primarySettled.Select(found => found with
                {
                    Half = halves.Count, Claims = false,
                    Cell = Symmetry.ApplyCell(found.Cell.X, found.Cell.Z, axis, cx, cz),
                }));
                images.AddRange(Enumerable.Range(0, shapes.Count).Select(order => (order, halves.Count, axis)));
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
                foreach (var axis in axes)
                {
                    var mirrored = groupShapes.Select(order => (Shape: MirrorShape(shapes[order], axis, cx, cz, axes), order)).ToList();
                    var (copy, mirroredClaims, copyOwners) = rastered.Copies[copyAt++];
                    LayFirst(copy, halves.Count);
                    // The image gets the same pass over it the primary got, and in the same order: an erected
                    // shape is settled against the ground under its own footprint.
                    Erect(copy, mirrored, mirroredClaims, closed, settled, half: halves.Count, axes, cx, cz);
                    images.AddRange(groupShapes.Select(order => (order, halves.Count, axis)));
                    halves.Add(new LayerHalf(copy, mirroredClaims, copyOwners, axes.ToList().IndexOf(axis) + 1));
                }
            }

            // A lofted side is derived once, on the drawn half, and an image holds its columns copied: each
            // moves the ground standing at the cell it lands on, whichever half holds that ground.
            foreach (var (order, half, axis) in images.Where(image => sides.ContainsKey(image.Order)).OrderBy(image => image.Order))
                foreach (var seated in sides[order])
                {
                    var cell = Symmetry.ApplyCell(seated.Cell.X, seated.Cell.Z, axis, cx, cz);
                    var image = halves[half];
                    if (image.Claimed!.Contains(cell) || closed.Contains(cell) || !halves.Any(other => other.Cells.ContainsKey(cell))) continue;
                    if (!image.Cells.TryGetValue(cell, out var column)) image.Cells[cell] = column = Met(halves, cell);
                    if (seated.Top == column.Top) continue;
                    settled.Add(new Settling(order, half, cell, column.Top, seated.Top, Claims: false, Side: true));
                    image.Cells[cell] = (seated.Top, column.Floor);
                }
        }
        LayMeshes(shapes, halves, images, closed, settled, metas.Count == 0, axes, cx, cz);

        var cells = new Dictionary<(int, int), (int Top, int Floor)>();
        foreach (var half in halves)
            foreach (var cell in half.Cells.Keys)
                if (!cells.ContainsKey(cell)) cells[cell] = Met(halves, cell);
        if (!shapes.Any(IsErected) && settled.Count == 0) return new LayerGround(cells, Settle(cells, spare)) { Owners = OwnersOf(halves, cells.Keys) };

        // The standing shapes' stages, read off the settled halves: every settling is taken back, which leaves
        // the ground the drawn shapes alone made, and then put on again one shape at a time, each column it
        // touched met afresh, so a stage holds what the shape changed in the layer rather than in one half.
        var spareAt = spare.ToLookup(run => (run.X, run.Z), run => (run.Floor, run.Top));
        (int Top, int Floor) Standing((int, int) cell)
        {
            var top = Joined(Met(halves, cell), spareAt[cell])[^1];
            return (top.Top, top.Floor);
        }

        var laid = new LayerGround(new Dictionary<(int, int), (int Top, int Floor)>(cells), []);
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

        var stood = new List<(SketchShape Shape, List<((int X, int Z) Cell, (int Floor, int Top) Was, (int Floor, int Top) Now)> Moved, HashSet<(int X, int Z)> Sides)>();
        var settledBy = settled.ToLookup(found => found.Shape);
        foreach (var order in SettleOrder(shapes))
        {
            var moved = new List<((int X, int Z) Cell, (int Floor, int Top) Was, (int Floor, int Top) Now)>();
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

    /// <summary>Lays every mesh of a layer, in document order, over the halves as every other shape left them.
    /// A mesh raises the columns of its own outline on the drawn half that hold ground no shape claimed, no
    /// standing shape settled, no held room stands on (<paramref name="closed"/>) and nothing raised over the
    /// mesh's own floor; all other ground stays. Its
    /// columns are computed once and each image holds them copied through <see cref="Symmetry.ApplyCell"/>.
    /// A mesh claims no column, so where the drawn columns and an image's lie over each other the taller
    /// stands.</summary>
    private static void LayMeshes(IReadOnlyList<SketchShape> shapes, List<LayerHalf> halves,
                                  List<(int Order, int Half, string Axis)> images, HashSet<(int, int)> closed,
                                  List<Settling> settled, bool copied, IReadOnlyList<string> axes, double cx, double cz)
    {
        var meshes = Enumerable.Range(0, shapes.Count).Where(order => IsErected(shapes[order]) && ShapeMesh.Is(shapes[order])).ToList();
        if (meshes.Count == 0) return;

        var drawn = halves[0];
        var laid = new HashSet<(int, int)>(settled.Select(found => found.Cell));
        laid.UnionWith(closed);
        for (var at = 0; at < halves.Count; at++)
            if (halves[at].Claimed is { } claims) laid.UnionWith(claims);
            else if (copied)
                laid.UnionWith(drawn.Claimed!.Select(cell => Symmetry.ApplyCell(cell.Item1, cell.Item2, axes[at - 1], cx, cz)));

        // An enclosing shape stands as its floor until the enclosure is laid under the roof, so the land over it
        // is the mesh's.
        var enclosed = shapes.Where(Enclosure.Is).SelectMany(CellsOf).ToHashSet();
        foreach (var order in meshes)
        {
            var shape = shapes[order];
            var floor = Math.Max(0, (int)Math.Round(shape.Floor ?? 0));
            var own = new Dictionary<(int X, int Z), int>();
            foreach (var cell in CellsOf(shape))
                if (drawn.Cells.ContainsKey(cell) && !laid.Contains(cell)
                    && (Met(halves, cell).Top <= floor + 1 || enclosed.Contains(cell)))
                    own[cell] = Math.Min(Met(halves, cell).Top, floor + 1) - 1;
            var mine = images.Where(image => image.Order == order).ToList();
            var beyond = new HashSet<(int X, int Z)>();
            foreach (var (_, _, axis) in mine)
                beyond.UnionWith(own.Keys.Select(cell => Symmetry.ApplyCell(cell.X, cell.Z, axis, cx, cz)));

            int? Staying((int X, int Z) cell) =>
                own.ContainsKey(cell) || beyond.Contains(cell) ? null
                : !halves.Any(half => half.Cells.ContainsKey(cell)) ? null
                : Met(halves, cell).Top - 1;
            var courses = ShapeMesh.Courses(
                own, Staying, beyond,
                [.. shape.Points!.Select(point => (point[0], point[1], floor + point[2] - 1))],
                [.. mine.Select(image => image.Axis).Distinct()
                        .Select(axis => (Func<double, double, (double X, double Z)>)((x, z) => Symmetry.Apply(x, z, axis, cx, cz)))]);

            foreach (var (cell, course) in courses.OrderBy(column => column.Key.X).ThenBy(column => column.Key.Z))
            {
                var column = drawn.Cells[cell];
                if (course + 1 <= Math.Max(column.Top, own[cell] + 1)) continue;
                settled.Add(new Settling(order, 0, cell, column.Top, course + 1, Claims: false));
                drawn.Cells[cell] = (course + 1, column.Floor);
                foreach (var (_, half, axis) in mine)
                {
                    var image = halves[half];
                    var copy = Symmetry.ApplyCell(cell.X, cell.Z, axis, cx, cz);
                    if (!image.Cells.TryGetValue(copy, out var standing) || standing.Top >= course + 1) continue;
                    settled.Add(new Settling(order, half, copy, standing.Top, course + 1, Claims: false));
                    image.Cells[copy] = (course + 1, standing.Floor);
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

    private static Dictionary<(int, int), (string Shape, int Image)> OwnersOf(List<LayerHalf> halves, IEnumerable<(int, int)> cells)
    {
        var owners = new Dictionary<(int, int), (string Shape, int Image)>();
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
        Dictionary<(int, int), (int Top, int Floor)> cells, List<(int X, int Z, int Floor, int Top)> spare)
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

    /// <summary>The word a standing shape's top is measured by: the one it states, and <c>level</c> for a
    /// shape that stands by its <c>frames</c> alone.</summary>
    private static string ModeOf(SketchShape shape)
        => shape.HeightMode?.ToLowerInvariant() is { } mode && HeightModes.All.Contains(mode) ? mode : HeightModes.Level;

    /// <summary>
    /// Applies the shapes that declare how their top is decided, over the ground the ordinary shapes have made.
    ///
    /// <para>A shape without the word is ordinary ground: it draws a landmass, and the modifier stack shapes
    /// that landmass. The words are for the other thing a shape can be — something standing in the terrain
    /// rather than being it, which the modifiers leave alone.</para>
    ///
    /// <para><b>level</b> cuts a flat top at an absolute height, so it reads as a mesa and its faces are
    /// cliffs. <b>raise</b> and <b>sink</b> are relative, and are read at the <b>median</b> of the ground the
    /// shape covers rather than per cell: a monolith standing a fixed amount above every cell under it would
    /// be a blanket following the hillside, where what the word means is one flat-topped thing standing proud
    /// — which is also what keeps its prominence when it is dragged somewhere else on the map. <b>drape</b> is
    /// that blanket on purpose: read per cell, so a field wall or a hedge climbs the hillside it is laid over
    /// instead of digging into its high side and standing as a cliff on its low one.</para>
    /// </summary>
    private static void Erect(Dictionary<(int, int), (int Top, int Floor)> cells, List<(SketchShape Shape, int Order)> shapes,
                              HashSet<(int, int)> claimed, HashSet<(int, int)> closed, List<Settling> settled, int half,
                              IReadOnlyList<string> axes, double cx, double cz,
                              Dictionary<int, List<SideColumn>>? sides = null)
    {
        foreach (var (shape, order) in shapes)
        {
            if (!IsErected(shape) || ShapeMesh.Is(shape)) continue;
            var mode = ModeOf(shape);

            var covered = RasterShape(shape).Select(cell => (cell.X, cell.Z))
                                            .Where(cell => cells.ContainsKey(cell) && !closed.Contains(cell)).ToList();
            if (covered.Count == 0 && !(sides is not null && SideLoft.Is(shape))) continue;

            // The shape's OWN surface, whatever it is — a flat plate, a plane tilted through two vertices, or
            // a triangulation of per-vertex anchors. The word says what that surface is measured FROM; it does
            // not say the surface is flat, and reading one number here is what silently levelled a tilted
            // polygon the moment it was erected.
            var surface = HeightFn(shape, axes, cx, cz);
            var floor = Math.Max(0, (int)Math.Round(shape.Floor ?? 0));

            // What a relative mode measures from, read BEFORE any of it is moved: the middle of the ground the
            // shape covers for raise and sink, which makes a monolith one thing standing proud, and the ground
            // at the cell itself for drape, which lays a wall over the hillside.
            var under = covered.ToDictionary(cell => cell, cell => cells[cell].Top);
            var ground = under.Values.OrderBy(height => height).ToList();
            var median = mode == HeightModes.Level || ground.Count == 0 ? floor : ground[ground.Count / 2];
            int Datum((int X, int Z) cell) => mode == HeightModes.Drape ? under[cell] : median;
            var rise = mode == HeightModes.Sink ? -1 : 1;

            // Ties go one way, always. The surface is sampled at the cell's centre, so a ramp at one
            // course a cell — the most natural gradient there is — lands EVERY sample exactly on a half,
            // and .NET's default rounding is to-even: the courses come out as a beat of noughts and twos
            // rather than as a stair of ones, and a two-block rise costs a placed block to climb. Rounding
            // ties away from zero moves only the samples that were on a tie, and moves them all alike.
            int Stated(int x, int z) =>
                Datum((x, z)) + rise * Math.Max(1, (int)Math.Floor(surface(x + 0.5, z + 0.5)));

            // The skirt: how far in from its own outline the shape eases back into the ground it meets, so it
            // sits IN the terrain rather than on it. Zero is a sheer face, which is right for a plinth and
            // wrong for a landform — an unskirted mesa drops seventeen blocks in one cell.
            var skirt = Math.Max(0, shape.Skirt ?? 0);
            var depth = skirt > 0 ? InwardDepth(covered, cells) : null;

            foreach (var cell in covered)
            {
                var column = cells[cell];
                var top = Stated(cell.X, cell.Z);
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

    /// <summary>One column a polyline's lofted side moved: the top it stands at and the column's floor.</summary>
    private readonly record struct SideColumn((int X, int Z) Cell, int Top, int Floor);

    /// <summary>The columns a polyline's lofted sides move, over the ground as it stands once the line's own
    /// band has settled: raised where the ground stands under the loft and cut where it stands over it. The
    /// lofts move only columns that hold ground, never one an earlier standing shape claimed nor the band's
    /// own. Within <see cref="SideLoft.SeatReach"/> of claimed ground a column is graded toward that ground's
    /// rim.</summary>
    private static List<SideColumn> LoftSides(SketchShape shape, Dictionary<(int, int), (int Top, int Floor)> cells,
                                              HashSet<(int, int)> claimed, HashSet<(int X, int Z)> band)
    {
        var centerline = Centerline.Of([.. shape.Vertices!.Select(vertex => new[] { vertex[0], vertex[1] })]);
        var rng = new Rng(shape.StrokeSeed ?? 0);
        int? Top(int x, int z) => cells.TryGetValue((x, z), out var column) ? column.Top - 1 : null;

        var lofted = new Dictionary<(int X, int Z), int>();
        foreach (var (side, left) in new[] { (shape.Sides!.Left, true), (shape.Sides.Right, false) })
        {
            if (side is null) continue;
            var frames = SideLoft.Frames(centerline, Math.Abs(shape.Radius ?? 0), left, side, rng, Top,
                                         (x, z) => claimed.Contains((x, z)), (x, z) => band.Contains((x, z)));
            foreach (var (cell, course) in SideLoft.Columns(frames))
                if (!lofted.TryGetValue(cell, out var held) || course > held) lofted[cell] = course;
        }

        // A loft runs straight between two frames where the band's edge and the far points' line curve. A
        // column between the band and the loft stands at its lowest lofted neighbour, and so, one after
        // another, does a column closed in on three sides by the loft and the band.
        int? Lowest((int X, int Z) gap, int closed)
        {
            if (band.Contains(gap) || lofted.ContainsKey(gap) || claimed.Contains(gap) || !cells.ContainsKey(gap)) return null;
            var around = Neighbours4.Select(step => (X: gap.X + step.X, Z: gap.Z + step.Z)).ToList();
            var courses = around.Where(lofted.ContainsKey).Select(near => lofted[near]).ToList();
            return courses.Count > 0 && around.Count(near => lofted.ContainsKey(near) || band.Contains(near)) >= closed
                ? courses.Min() : null;
        }
        var beside = band.SelectMany(cell => Neighbours4.Select(step => (X: cell.X + step.X, Z: cell.Z + step.Z)))
            .Distinct().Select(gap => (Gap: gap, Course: band.Contains(gap) ? null : Lowest(gap, closed: 2)))
            .Where(found => found.Course is not null).ToList();
        foreach (var (gap, course) in beside) lofted[gap] = course!.Value;

        var open = new Queue<(int X, int Z)>(lofted.Keys.OrderBy(cell => cell.X).ThenBy(cell => cell.Z));
        while (open.TryDequeue(out var cell))
            foreach (var step in Neighbours4)
            {
                var gap = (X: cell.X + step.X, Z: cell.Z + step.Z);
                if (Lowest(gap, closed: 3) is not { } course) continue;
                lofted[gap] = course;
                open.Enqueue(gap);
            }

        var seated = new List<SideColumn>();
        foreach (var (cell, course) in lofted.OrderBy(column => column.Key.X).ThenBy(column => column.Key.Z))
        {
            if (claimed.Contains(cell) || !cells.TryGetValue(cell, out var column)) continue;
            var top = course + 1;
            ((int X, int Z) Cell, double Distance)? rim = null;
            for (var dx = -SideLoft.SeatReach; dx <= SideLoft.SeatReach; dx++)
                for (var dz = -SideLoft.SeatReach; dz <= SideLoft.SeatReach; dz++)
                {
                    var near = (cell.X + dx, cell.Z + dz);
                    var distance = Math.Sqrt(dx * dx + dz * dz);
                    if (distance > SideLoft.SeatReach || band.Contains(near) || !claimed.Contains(near)) continue;
                    if (rim is null || distance < rim.Value.Distance) rim = (near, distance);
                }
            if (rim is { } seat)
            {
                var weight = (seat.Distance - 0.5) / SideLoft.SeatReach;
                top = (int)Math.Round(cells[seat.Cell].Top * (1 - weight) + top * weight, MidpointRounding.AwayFromZero);
            }
            top = Math.Max(column.Floor + 1, top);
            if (top != column.Top) seated.Add(new SideColumn(cell, top, column.Floor));
        }
        return seated;
    }

    /// <summary>How deep inside a shape each of its cells sits, and the ground height just outside the outline
    /// nearest it. A multi-source sweep out from the boundary, so a cell knows both how far in it is and what
    /// the terrain was doing where it meets it — which is what lets a skirt follow a hillside rather than ease
    /// toward one average.</summary>
    private static Dictionary<(int X, int Z), (int Depth, int Ground)> InwardDepth(
        List<(int X, int Z)> covered, Dictionary<(int, int), (int Top, int Floor)> cells)
    {
        var inside = new HashSet<(int, int)>(covered);
        var reach = new Dictionary<(int X, int Z), (int Depth, int Ground)>();
        var queue = new Queue<(int X, int Z)>();

        foreach (var cell in covered)
            foreach (var (dx, dz) in Neighbours4)
            {
                var outside = (cell.X + dx, cell.Z + dz);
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
            foreach (var (dx, dz) in Neighbours4)
            {
                var next = (cell.X + dx, cell.Z + dz);
                if (!inside.Contains(next)) continue;
                if (reach.ContainsKey(next)) continue;
                reach[next] = (here.Depth + 1, here.Ground);
                queue.Enqueue(next);
            }
        }
        return reach;
    }

    private static readonly IReadOnlyList<(int X, int Z)> Neighbours4 = Column.Steps(Neighbours.Four);

    /// <summary>Every pair of override adds on one layer where one shape's theme lands on none of the ground
    /// it is stated over. Two override adds over a column is not a fault in itself — the taller wins it, which
    /// is what "the tallest add is the height" means — and the paint follows the shape that forms the surface
    /// (<see cref="ShapeThemeOwners"/>), so where the smaller of the two is also the shorter, the taller
    /// shape's own theme is what stands there and the smaller one's is nowhere on the columns they share. A
    /// mound's ring crossing a wall leaves the wall standing to its own courses in its own stone, and the
    /// mound's turf absent from every column of it.
    ///
    /// <para>Only pairs that differ in <em>both</em> theme and stated top are in it: two shapes at one height
    /// are a theme scoped to a patch, which is what scoping is for, and two sharing a theme cannot disagree
    /// about paint. One entry per pair.</para>
    ///
    /// <para><b>The images count.</b> A shape in a mirroring group stands on the board once for every axis
    /// of the orbit, and what a patch contests is as often another patch's <em>reflection</em> as the patch
    /// itself — a dais laid clear of a court on the half it is drawn on lands in the middle of it on the
    /// other. The image carries its shape's theme and top, so it is judged as that shape and reported under
    /// its id.</para></summary>
    public static List<ThemeHidden> ThemesHiddenUnderAnother(SketchLayout? state)
    {
        var found = new List<ThemeHidden>();
        var axes = Symmetry.OrbitAxes(SketchLayout.MirrorModeOf(state));
        double centerX = state?.Setup?.Center?.Cx ?? 0, centerZ = state?.Setup?.Center?.Cz ?? 0;

        foreach (var layer in ResolveLayers(state))
        {
            var fanned = new HashSet<string>(layer.Groups.Where(group => group.Mirrors)
                                                          .SelectMany(group => group.ShapeIds),
                                             StringComparer.Ordinal);
            var adds = layer.Shapes
                .Where(shape => shape.Override && shape.Operation != ShapeOperations.Subtract
                             && shape.Role is null && shape.Theme is { Length: > 0 })
                .Select(shape => (shape.Id, shape.Theme!,
                                  Top: Math.Max(0, (int)Math.Round(shape.Floor ?? 0))
                                     + Math.Max(1, (int)Math.Round(shape.Height ?? 1)),
                                  Cells: Placed(shape, fanned.Contains(shape.Id))))
                .Where(entry => entry.Cells.Count > 0)
                .ToList();

            HashSet<(int X, int Z)> Placed(SketchShape shape, bool mirrors)
            {
                var cells = RasterShape(shape).Select(cell => (cell.X, cell.Z)).ToHashSet();
                if (!mirrors) return cells;
                foreach (var axis in axes)
                    foreach (var (x, z) in cells.ToList())
                    {
                        var (imageX, imageZ) = Symmetry.ApplyCell(x, z, axis, centerX, centerZ);
                        cells.Add((imageX, imageZ));
                    }
                return cells;
            }

            for (var i = 0; i < adds.Count; i++)
            for (var j = i + 1; j < adds.Count; j++)
            {
                var (tall, low) = adds[i].Top >= adds[j].Top ? (adds[i], adds[j]) : (adds[j], adds[i]);
                if (tall.Top == low.Top || tall.Item2 == low.Item2) continue;
                // The smaller shape wins the paint. Where that is the taller one, the two agree.
                if (low.Cells.Count >= tall.Cells.Count) continue;
                var shared = tall.Cells.Where(low.Cells.Contains).ToList();
                if (shared.Count == 0) continue;
                var (x, z) = shared.OrderBy(cell => cell.Z).ThenBy(cell => cell.X).First();
                found.Add(new ThemeHidden(layer.Id ?? "", tall.Id, low.Id, tall.Item2, low.Item2,
                                               shared.Count, x, z));
            }
        }
        return found;
    }

    /// <summary>Every polyline whose band laps itself. The band is offset either side of the centreline into
    /// ONE ring and a ring is filled even-odd, so a winding that crosses its own neighbour cancels there and
    /// the lap builds as void — which is why a spiral has to be drawn as several strokes rather than one.
    /// Read off the ring the rasterizer itself offsets, so a band that clears itself says nothing.</summary>
    public static List<LappedStroke> StrokesLappingThemselves(SketchLayout? state)
    {
        var found = new List<LappedStroke>();
        foreach (var layer in ResolveLayers(state))
            foreach (var shape in layer.Shapes)
            {
                if (shape.Type != ShapeKinds.Polyline || shape.Role is not null) continue;
                var ring = ShapeOf(shape).Outline;
                if (ring.Count < 6) continue;
                if (SelfCrossing(ring) is not { } at) continue;
                found.Add(new LappedStroke(layer.Id ?? "", shape.Id, (int)Math.Floor(at[0]), (int)Math.Floor(at[1])));
            }
        return found;
    }

    private static double[]? SelfCrossing(IReadOnlyList<double[]> ring)
    {
        var n = ring.Count;
        for (var i = 0; i < n; i++)
        {
            var (a, b) = (ring[i], ring[(i + 1) % n]);
            for (var j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1) continue;                 // the closing edge touches the first
                var (c, d) = (ring[j], ring[(j + 1) % n]);
                if (Crosses(a, b, c, d) is { } hit) return hit;
            }
        }
        return null;
    }

    private static double[]? Crosses(double[] a, double[] b, double[] c, double[] d)
    {
        double rx = b[0] - a[0], rz = b[1] - a[1], sx = d[0] - c[0], sz = d[1] - c[1];
        var denominator = rx * sz - rz * sx;
        if (Math.Abs(denominator) < 1e-12) return null;             // parallel, or both degenerate
        var t = ((c[0] - a[0]) * sz - (c[1] - a[1]) * sx) / denominator;
        var u = ((c[0] - a[0]) * rz - (c[1] - a[1]) * rx) / denominator;
        // Strictly inside both segments: a ring's own vertices touch by construction and are not a crossing.
        if (t <= 1e-9 || t >= 1 - 1e-9 || u <= 1e-9 || u >= 1 - 1e-9) return null;
        return [a[0] + t * rx, a[1] + t * rz];
    }

    /// <summary>How far the walk off a lip looks before giving up. It only ever needs to step over cells of
    /// the flight itself — what it tests is the FIRST cell that is not one, because a cell a player falls
    /// into is not made good by ground on the far side of it.</summary>
    private const int ArrivalReach = 6;

    /// <summary>Every tilted shape whose climb ends at a drop, at either end.
    ///
    /// <para>Nothing in the document says a shape is a flight — a stair, a ramp and a bank are all one polygon
    /// with a height per vertex — so what is read here is the tilt itself: a shape whose built cells are not
    /// all at one course has a high end and a low end, and the line between their two centroids is the
    /// direction it runs. From every cell of an end, the walk steps that way up to
    /// <see cref="ArrivalReach"/> cells and asks for ground within one course of the tread. An end where NO
    /// cell finds any is a flight that arrives nowhere: level with the ground beside it for one cell, and then
    /// the drop it just climbed.</para>
    ///
    /// <para>Read against the layer's own merged tops rather than the shape's raster, because what a flight
    /// arrives on is whatever the layer holds there — the plateau it is cut into, the landing drawn beside it,
    /// or nothing.</para></summary>
    public static List<FlightEnd> FlightsEndingAtADrop(SketchLayout? state)
    {
        var found = new List<FlightEnd>();
        // Read across the whole stack, not one layer. What a flight arrives on is whatever the board holds
        // there at its own course — a rampart walk on the layer above the stair that climbs to it, a gallery
        // floor under the deck it rises through — and a per-layer reading calls every one of those a drop.
        var tops = TopsOfEveryLayer(state);
        if (tops.Count == 0) return found;
        foreach (var layer in ResolveLayers(state))
        {
            // A shape's raster is in its layer's own frame and the stack above is in the world's, so the
            // flight is lifted onto the board before the two are compared.
            var shift = (int)Math.Round(layer.BaseY);
            foreach (var shape in layer.Shapes)
            {
                if (shape.Role is not null || shape.Operation == ShapeOperations.Subtract || IsErected(shape)) continue;
                if (shape.AnchorHeights is not { Length: > 1 } anchors) continue;
                if (anchors.Max() - anchors.Min() < 2) continue;         // not a climb worth the name

                var cells = RasterShape(shape)
                    .Select(c => (c.X, c.Z, Top: c.Top + shift, c.Floor)).ToList();
                if (cells.Count < 4) continue;
                var (low, high) = (cells.Min(c => c.Top), cells.Max(c => c.Top));
                if (high - low < 2) continue;

                var mine = cells.ToDictionary(c => (c.X, c.Z), c => c.Top);
                // A stroke says where it runs, so it is not inferred. Its ends are the two ends of its own
                // centreline and the direction at each is that line's tangent — which a band's cells cannot
                // give: a ribbon is level across its width and, on a coil, almost level along it too, so the
                // steepest neighbour is noise and the walk leaves the ramp sideways.
                var ends = EndsOfStroke(shape);
                foreach (var (end, rising) in new[] { ("high", true), ("low", false) })
                {
                    if (ends is { } stroke)
                    {
                        var (at, along) = rising ? stroke.High : stroke.Low;
                        var lipCells = cells
                            .Where(c => Math.Abs(c.X + 0.5 - at.X) <= 2 && Math.Abs(c.Z + 0.5 - at.Z) <= 2)
                            .Select(c => (Tread: c, Step: along)).ToList();
                        if (lipCells.Count == 0) continue;
                        if (Arrival(lipCells, mine, tops) is { } strokeMiss)
                            found.Add(new FlightEnd(layer.Id ?? "", shape.Id, end,
                                                    strokeMiss.X, strokeMiss.Z, strokeMiss.Top, strokeMiss.Drop));
                        continue;
                    }
                    // The lip of an end: the treads at its extreme course that have no more flight in front
                    // of them. A tread with another of its own shape ahead has not ended anywhere, and
                    // walking from one lands on the flight rather than on what the flight arrives at.
                    //
                    // Where "ahead" points is read PER TREAD, from the shape's own surface: the direction a
                    // player was walking as they reached that cell is the steepest climb into it from a
                    // neighbour of the same shape. A curved ribbon has no single bearing — the line between
                    // its two ends runs across the chord rather than along the ramp — so a global direction
                    // walks a spiral off its own side and calls the ground beside it a drop.
                    var edge = cells.Where(c => rising ? c.Top >= high - 1 : c.Top <= low + 1);
                    var lip = new List<((int X, int Z, int Top, int Floor) Tread, (int X, int Z) Step)>();
                    foreach (var tread in edge)
                        if (Travel(tread, mine, rising) is { } step
                            && !mine.ContainsKey((tread.X + step.X, tread.Z + step.Z)))
                            lip.Add((tread, step));
                    if (lip.Count == 0) continue;
                    if (Arrival(lip, mine, tops) is { } miss)
                        found.Add(new FlightEnd(layer.Id ?? "", shape.Id, end,
                                                miss.X, miss.Z, miss.Top, miss.Drop));
                }
            }
        }

        // An entry's flight states where it runs, and what it arrives on is the ground as built: the flat
        // place the build levels past its outer end, where land lies there.
        var built = Built(state);
        if (built.Enclosures.Count == 0) return found;
        var stands = new Dictionary<(int, int), List<int>>();
        foreach (var run in built.Segments)
        {
            if (!stands.TryGetValue(run.Cell, out var stack)) stands[run.Cell] = stack = [];
            stack.Add(run.YTop);
        }
        foreach (var enclosure in built.Enclosures.Select(copies => copies[0]).Where(drawn => drawn.Laid.Contains(Enclosure.FlightsPart)))
            foreach (var entry in enclosure.Entries.Where(entry => entry.Flight.Count > 0))
            {
                var treads = entry.Flight.ToDictionary(tread => ((int, int))tread.Key, tread => tread.Value);
                var lip = entry.Head.Select(cell => ((cell.X, cell.Z, entry.Flight[cell], 0), entry.Out)).ToList();
                if (Arrival(lip, treads, stands) is { } miss)
                    found.Add(new FlightEnd(enclosure.Layer, entry.Shape, entry.Rise > 0 ? "high" : "low",
                                            miss.X, miss.Z, miss.Top, miss.Drop));
            }
        return found;
    }

    /// <summary>Each flat entry plate on the drawn half whose rim meets ground at a step no walk takes
    /// (<see cref="Step"/>): the enclosing shape and the edge of its entry, how many block edges of the rim do,
    /// and the largest step with the cell beyond it. The rim is every edge between a plate cell and a column holding
    /// ground that no part of the enclosure writes; the step is taken from the plate's top to the ground as built.</summary>
    public static IEnumerable<(string Shape, int Edge, int Edges, int Step, int X, int Z)> PlatesAtADrop(SketchLayout? state)
    {
        var built = Built(state);
        if (state is null || built.Enclosures.Count == 0) yield break;
        var stands = new Dictionary<(int X, int Z), List<int>>();
        foreach (var run in built.Segments)
        {
            if (!stands.TryGetValue(run.Cell, out var stack)) stands[run.Cell] = stack = [];
            stack.Add(run.YTop);
        }
        foreach (var enclosure in built.Enclosures.Select(copies => copies[0]).Where(drawn => drawn.Laid.Contains(Enclosure.FlightsPart)))
        {
            var touched = enclosure.Touched.ToHashSet();
            foreach (var entry in enclosure.Entries.Where(entry => entry.Place.Count > 0))
            {
                var drops = (from edge in BlockEdge.Leaving(entry.Place.Keys.Select(cell => (Column)cell), column => touched.Contains(column))
                             let rise = Step.Across(edge, entry.Place[edge.Inside], stands)
                             where rise is { } height && !Step.IsWalked(height)
                             select (Cell: ((int X, int Z))edge.Outside, Step: rise!.Value)).ToList();
                if (drops.Count == 0) continue;
                var worst = drops.OrderByDescending(drop => drop.Step).ThenBy(drop => drop.Cell.X).ThenBy(drop => drop.Cell.Z).First();
                yield return (entry.Shape, entry.Edge, drops.Count, worst.Step, worst.Cell.X, worst.Cell.Z);
            }
        }
    }

    /// <summary>The lip tread whose walk found the deepest drop, or null where any of them arrives on ground
    /// within one course. One answer per end: a lip with a way off it somewhere is a flight that arrives, and
    /// only a lip with none at all is the finding — a flight is not obliged to be steppable off along its
    /// whole width, only to have somewhere a player who walked up it can stand.</summary>
    private static (int X, int Z, int Top, int Drop)? Arrival(
        List<((int X, int Z, int Top, int Floor) Tread, (int X, int Z) Step)> lip,
        Dictionary<(int, int), int> own, Dictionary<(int, int), List<int>> tops)
    {
        (int X, int Z, int Top, int Drop)? worst = null;
        foreach (var (tread, step) in lip)
        {
            var reached = false;
            var fall = 0;
            for (var k = 1; k <= ArrivalReach; k++)
            {
                var cell = (tread.X + step.X * k, tread.Z + step.Z * k);
                if (own.ContainsKey(cell)) continue;                      // a cell of the flight itself
                var here = tops.GetValueOrDefault(cell) ?? [0];
                reached = Step.IsWalked(Step.Of(tread.Top, here));
                if (!reached) fall = tread.Top - here.Max();
                break;                                                    // the first cell off is the answer
            }
            if (reached) return null;                                     // this end has somewhere to go
            if (worst is null || fall > worst.Value.Drop) worst = (tread.X, tread.Z, tread.Top, fall);
        }
        return worst;
    }

    /// <summary>Where a stroke's two ends are and which way it runs at each — the centreline's own endpoints
    /// and tangents, taken off the same spline the band was offset from, so the walk follows the ramp rather
    /// than the raster. Null for anything that is not a graded polyline.</summary>
    private static (((double X, double Z) At, (int X, int Z) Along) High,
                    ((double X, double Z) At, (int X, int Z) Along) Low)? EndsOfStroke(SketchShape s)
    {
        if (s.Type != ShapeKinds.Polyline || s.Vertices is not { Length: >= 2 } drawn) return null;
        if (s.AnchorHeights is not { } anchors || anchors.Length != drawn.Length) return null;
        var line = Centerline.Of([.. drawn.Select(v => new[] { v[0], v[1] })]);
        if (line.Count < 2) return null;

        var last = line.Count - 1;
        var startsHigh = anchors[0] > anchors[^1];
        // Outward at each end: away from the point beside it, so the walk continues off the stroke.
        var atStart = (line[0][0], line[0][1]);
        var atEnd   = (line[last][0], line[last][1]);
        var outStart = Compass(line[0][0] - line[1][0], line[0][1] - line[1][1]);
        var outEnd   = Compass(line[last][0] - line[last - 1][0], line[last][1] - line[last - 1][1]);
        if (outStart is not { } fromStart || outEnd is not { } fromEnd) return null;
        return startsHigh ? ((atStart, fromStart), (atEnd, fromEnd))
                          : ((atEnd, fromEnd), (atStart, fromStart));
    }

    /// <summary>A vector as one of the eight steps a cell walk can take.</summary>
    private static (int X, int Z)? Compass(double dx, double dz)
    {
        var length = Math.Sqrt(dx * dx + dz * dz);
        if (length < 1e-6) return null;
        var step = (Math.Abs(dx) / length < 0.383 ? 0 : Math.Sign(dx),
                    Math.Abs(dz) / length < 0.383 ? 0 : Math.Sign(dz));
        return step == (0, 0) ? null : step;
    }

    /// <summary>Which way a player was walking as they reached this tread, read off the shape's own surface:
    /// of the eight neighbours belonging to the same shape, the one the climb into the tread is steepest
    /// from. Continuing that way is walking on. Null where no neighbour of the shape is lower (for a high
    /// end) or higher (for a low one), which is a tread at neither end of anything.</summary>
    private static (int X, int Z)? Travel((int X, int Z, int Top, int Floor) tread,
                                          Dictionary<(int, int), int> own, bool rising)
    {
        (int X, int Z)? best = null;
        var steepest = 0.0;
        for (var dx = -1; dx <= 1; dx++)
        for (var dz = -1; dz <= 1; dz++)
        {
            if (dx == 0 && dz == 0) continue;
            if (!own.TryGetValue((tread.X - dx, tread.Z - dz), out var behind)) continue;
            // Per cell walked, not per neighbour: a diagonal step covers √2 cells for the same climb, so a
            // flight running down an axis reads as running down that axis rather than cornering off it. That
            // matters, because what a flight has to arrive on is what is in front of a player walking up it
            // — ground reachable by turning at the lip is the plateau it was cut into, not a landing.
            var climb = (rising ? tread.Top - behind : behind - tread.Top)
                        / (dx != 0 && dz != 0 ? Math.Sqrt(2) : 1);
            if (climb <= steepest) continue;
            (steepest, best) = (climb, (dx, dz));
        }
        return best;
    }

    /// <summary>Every course the board stands at, cell by cell — one entry per layer that holds the cell,
    /// each already shifted into world Y. A stacked column is several somewheres rather than one, so a walk
    /// asking whether it can step off here has to be able to see all of them.</summary>
    private static Dictionary<(int, int), List<int>> TopsOfEveryLayer(SketchLayout? state)
    {
        var tops = new Dictionary<(int, int), List<int>>();
        foreach (var layer in ResolveLayers(state))
        {
            var shift = (int)Math.Round(layer.BaseY);
            var here = new Dictionary<(int, int), int>();
            foreach (var shape in layer.Shapes)
            {
                if (shape.Role is not null || shape.Operation == ShapeOperations.Subtract) continue;
                foreach (var (x, z, top, _) in RasterShape(shape))
                    if (!here.TryGetValue((x, z), out var held) || top > held) here[(x, z)] = top;
            }
            foreach (var (cell, top) in here)
            {
                if (!tops.TryGetValue(cell, out var stack)) tops[cell] = stack = [];
                stack.Add(top + shift);
            }
        }
        return tops;
    }

    /// <summary>A shape whose ground the world does not hold, and the one that took its place: two adds on
    /// one layer covering a cell with spans that do not touch, where the taller replaces the shorter outright.
    /// One entry per pair, whatever the number of cells they contest.
    ///
    /// <para>A layer holds one span per column, so this is the shape of a stack drawn where a stack cannot
    /// go. Overlapping spans are not this — two adds at one floor with different thicknesses are ordinary
    /// ground, and the taller winning is what "height is the tallest add" means.</para></summary>
    public static List<StackedShapes> StackedInOneLayer(SketchLayout? state)
    {
        var found = new List<StackedShapes>();
        foreach (var layer in ResolveLayers(state))
        {
            // Only an add places ground of its own; a subtract takes it away and a role-tagged shape is an
            // annotation. An erected shape settles its top against the ground under it, so the span
            // it states here is not the span it builds and a pair holding one cannot be judged.
            var adds = layer.Shapes
                .Where(shape => shape.Role is null && shape.Operation != ShapeOperations.Subtract && !IsErected(shape)
                                && !SketchSolids.Is(shape))
                .ToList();
            // An override add cannot be the shape a pair loses. It is laid after the ordinary pass and
            // overwrites the column it lands on, and where that column reaches its floor the result runs
            // from the ground's own floor to the override's top — so a wall traced along a lip keeps the
            // ground under it rather than replacing it. Reading one as the lower half of a stack reports a
            // slab lost that is still in the world.
            var kept = new HashSet<string>(adds.Where(shape => shape.Override).Select(shape => shape.Id),
                                           StringComparer.Ordinal);
            if (adds.Count < 2) continue;

            var byCell = new Dictionary<(int, int), List<(string Id, int Floor, int Top)>>();
            foreach (var shape in adds)
                foreach (var (x, z, top, floor) in RasterShape(shape))
                {
                    if (!byCell.TryGetValue((x, z), out var here)) byCell[(x, z)] = here = [];
                    here.Add((shape.Id, floor, top));
                }

            var seen = new HashSet<(string, string)>();
            foreach (var spans in byCell.Values)
            {
                if (spans.Count < 2) continue;
                for (var i = 0; i < spans.Count; i++)
                for (var j = 0; j < spans.Count; j++)
                {
                    if (i == j) continue;
                    // A span starting at or above another's top is a second deck: the taller replaces the
                    // shorter outright, floor included, so the lower one's ground is not in the world.
                    if (spans[j].Floor < spans[i].Top) continue;
                    if (kept.Contains(spans[i].Id)) continue;
                    if (seen.Add((spans[i].Id, spans[j].Id)))
                        found.Add(new StackedShapes(layer.Id!, spans[i].Id, spans[j].Id));
                }
            }
        }
        return found;
    }

    /// <summary>
    /// Every add that covers ground a subtract takes away, whatever layer either is on. A subtract is how a
    /// board states its <b>negative space</b> — the void a plan's buffer pieces compile to — and an add over
    /// one is one of two silences: on the same layer a plain add draws nothing there, because the algebra is
    /// <c>((adds − subs) ∪ override-adds) − override-subs</c> and a subtract beats every plain add whatever
    /// order they are written in; an override add, or any add on another layer, puts the ground back instead.
    ///
    /// <para><b>Order exempts a hole, and only within one layer.</b> A body and the hole cut out of it are
    /// drawn in that order — an exterior ring then its interior rings, a compiled footprint then the buffers
    /// that state its negative space — so a subtract following an add <em>on that add's own layer</em> is its
    /// hole and says nothing. The algebra is order-independent and a layer's shape list is not: what the
    /// order carries there is which shape the void belongs to. Across layers it carries nothing of the kind —
    /// a layer's place in the stack is a height, and a slab written first is written <c>below</c> — so an add
    /// on another layer is a fill wherever it lands.</para>
    ///
    /// <para><b>A subtract is a span, not a column.</b> It states void over its own courses, so an add
    /// contests it only where the two hold a course together. An add whose top stops at or below the hole's
    /// floor is the ground <em>under</em> the void and an add whose floor starts at or above the hole's top is
    /// a deck <em>over</em> it — which is what a floor and a ceiling around a room are, and neither says
    /// anything about the void between them. Spans are compared in absolute courses, each layer's own
    /// <c>base_y</c> already in them, so the test is one number across a stack; the count and the coordinate
    /// the finding carries are the contesting columns rather than every shared one.</para>
    ///
    /// <para><b>A lid is not a fill.</b> A layer holds one span per column, so an override add resting
    /// <em>above</em> the subtract's own floor moves that single span up and records nothing beneath it — the
    /// void the subtract states is still void, with a deck over it. Only an override add standing at or below
    /// the subtract's floor puts the negative space back as ground. Same layer only: across layers each keeps
    /// its own span, so there the courses decide it.</para>
    ///
    /// <para>One entry per contesting pair, carrying which of the two happened. Role-tagged shapes are
    /// annotations and are not in it.</para>
    /// </summary>
    public static List<AddOverSubtract> AddsOverSubtracts(SketchLayout? state)
    {
        var subtracts = new List<Cut>();
        var adds = new List<Cut>();
        var index = 0;
        foreach (var layer in ResolveLayers(state))
        {
            var baseY = (int)Math.Round(layer.BaseY);
            foreach (var shape in layer.Shapes)
            {
                index++;
                if (shape.Role is not null) continue;
                // Absolute courses, so two layers' spans are one number. A floor is stated from its own
                // layer's base_y, and what decides this rule is whether the two occupy a course together.
                var spans = new Dictionary<(int X, int Z), (int Floor, int Top)>();
                foreach (var (x, z, top, floor) in RasterShape(shape))
                    spans[(x, z)] = spans.TryGetValue((x, z), out var held)
                        ? (Math.Min(held.Floor, floor + baseY), Math.Max(held.Top, top + baseY))
                        : (floor + baseY, top + baseY);
                if (spans.Count == 0) continue;
                (shape.Operation == ShapeOperations.Subtract ? subtracts : adds)
                    .Add(new Cut(shape.Id, layer.Id!, shape.Override, index, spans));
            }
        }

        var found = new List<AddOverSubtract>();
        foreach (var subtract in subtracts)
            foreach (var add in adds)
            {
                var sameLayer = add.Layer == subtract.Layer;
                if (sameLayer && add.Index < subtract.Index) continue;

                var contested = new List<(int X, int Z)>();
                foreach (var (cell, span) in add.Spans)
                {
                    if (!subtract.Spans.TryGetValue(cell, out var hole)) continue;
                    // A lid: the span moves up and leaves the void under it, so the subtract still holds there.
                    if (sameLayer && add.Override && span.Floor > hole.Floor) continue;
                    // The floor under a void and the ceiling over one share no course with it, so neither
                    // fills it and neither is drawn where it cannot be: only a span crossing the hole's own
                    // courses is what this rule is about.
                    if (span.Top <= hole.Floor || span.Floor >= hole.Top) continue;
                    contested.Add(cell);
                }
                if (contested.Count == 0) continue;

                // A subtract only reaches the layer it is on, so an add anywhere else is ground of its own
                // over the hole. On one layer the override flags decide it.
                var survives = !sameLayer || (add.Override && !subtract.Override);
                var first = contested.MinBy(cell => (cell.Z, cell.X));
                found.Add(new AddOverSubtract(add.Id, add.Layer, subtract.Id, subtract.Layer,
                                              survives, contested.Count, first.X, first.Z));
            }
        return found;
    }

    /// <summary>One shape as this rule reads it: what it is, where it sits in its layer's list, and the
    /// absolute course span it holds over each of its columns.</summary>
    private sealed record Cut(string Id, string Layer, bool Override, int Index,
                              Dictionary<(int X, int Z), (int Floor, int Top)> Spans);

    /// <summary>Where two layers are driven into each other. A layer is a slab and the stack is what puts air
    /// between two of them, so a pair whose spans meet builds as one solid mass and the gap the layers were
    /// drawn to have is not in the world. One entry per pair of layers, carrying how deep they meet, the
    /// first column they contest and how many they contest in all.
    ///
    /// <para><b>A single shared course is the seam, not a fault.</b> A layer spans
    /// <c>[base_y, base_y + height]</c> <em>inclusive</em>, so setting the upper layer's <c>base_y</c> to the
    /// lower's top — "the deck starts where the walls end", the obvious gesture — shares exactly one block.
    /// Complaining about that would be complaining about the coordinate system rather than about the board:
    /// <c>opus5-mineshaft</c> is built that way, its walls meeting the deck over 5,752 of 6,400 columns.
    /// Anything deeper is a slab driven through another.</para></summary>
    public static List<OverlappingLayers> OverlappingLayerSpans(SketchLayout? state)
    {
        // A thing is not a deck. It stands on the ground and sinks into whatever it stands on, so the
        // courses it shares with the terrain are the seat rather than a lost gap, and a pair holding one is
        // not two layers driven into each other.
        var things = ThingLayers(state);
        var byCell = new Dictionary<(int X, int Z), List<ColumnSegment>>();
        foreach (var segment in RasterizeColumns(state))
        {
            if (things.Contains(segment.Layer)) continue;
            if (!byCell.TryGetValue(segment.Cell, out var here)) byCell[segment.Cell] = here = [];
            here.Add(segment);
        }

        var found = new Dictionary<(string, string), (int Courses, int X, int Z, int Cells)>();
        foreach (var (cell, spans) in byCell.OrderBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z))
        {
            if (spans.Count < 2) continue;
            var ordered = spans.OrderBy(span => span.YFloor).ToList();
            for (var i = 0; i < ordered.Count; i++)
            for (var j = i + 1; j < ordered.Count; j++)
            {
                if (ordered[i].Layer == ordered[j].Layer) continue;          // SK9's ground, not this one
                var shared = Math.Min(ordered[i].YTop, ordered[j].YTop) - ordered[j].YFloor + 1;
                if (shared <= SeamCourses) continue;                         // clear of each other, or the seam
                var pair = (ordered[i].Layer, ordered[j].Layer);
                found[pair] = found.TryGetValue(pair, out var known)
                    ? (Math.Max(known.Courses, shared), known.X, known.Z, known.Cells + 1)
                    : (shared, cell.X, cell.Z, 1);
            }
        }
        return [.. found.Select(entry =>
            new OverlappingLayers(entry.Key.Item1, entry.Key.Item2, entry.Value.Courses,
                                  entry.Value.X, entry.Value.Z, entry.Value.Cells))];
    }

    /// <summary>Every mass of standable ground that <b>stands over other ground</b> and that nothing joins to it.
    /// A raised mass with no way onto it, in other words — which is the one shape of this that is a fault rather
    /// than a choice. <para><b>A mass beside another is a landmass, not a fault.</b> Two landmasses across a void
    /// are how a board is normally drawn — the build zone bridges them at the intent tier, which a sketch does
    /// not state — so a mass sharing no column with any other says nothing. What is reported is a mass some of
    /// whose columns also carry ground in another mass: something floating above another thing, with nothing
    /// between them. Measured, the discriminator is the whole difference between a useful finding and noise:
    /// without it `thunderstorm`, a one-layer board of ordinary landmasses, reports eight.</para>
    /// <para>Ground under a roof says nothing either: that is a room, and a room with no door is the author's to
    /// have. Only a mass with open sky over some of it is reported.</para>
    /// <para>Joined means walked, not reached: the flood is bounded to <see cref="JoinedRise"/>, so what counts
    /// is a way the author <b>drew</b>. Unbounded it would find one onto every exposed deck, because a player
    /// carrying blocks can pillar up to any of them and the walk prices that climb rather than refusing it —
    /// which is the right answer to "can anyone get there" and the wrong one to "is there a way up". The bound
    /// cuts both ways: a cliff a player can only drop off does not join its two sides.</para>
    /// <para><b>floor</b> — Masses smaller than this are a ledge or a rasterizer sliver, not a
    /// place.</para></summary>
    public static List<DetachedMass> DetachedMasses(SketchLayout? state, int floor = 16)
    {
        // The walk is over terrain alone: a dome on columns, a raised arm and an antenna are all standable
        // ground under open sky that nothing reaches, all true, and none of them a way onto a deck somebody
        // forgot to draw.
        var things = ThingLayers(state);
        var ground = WalkGround.OfSpans(
            RasterizeColumns(state).Where(segment => !things.Contains(segment.Layer))
                                   .Select(segment => (segment.X, segment.Z, segment.YFloor, segment.YTop)), []);
        if (ground.Ground.Count == 0) return [];

        var components = Walk.Components(ground, JoinedRise);
        var sizes = components.GroupBy(entry => entry.Value)
                              .ToDictionary(group => group.Key, group => group.Count());
        var main = sizes.OrderByDescending(entry => entry.Value).ThenBy(entry => entry.Key).First().Key;

        // Which masses each column carries: a mass standing over another shares a column with it.
        var massesAt = new Dictionary<(int X, int Z), HashSet<int>>();
        foreach (var (place, id) in components)
        {
            if (!massesAt.TryGetValue(place.Cell, out var here)) massesAt[place.Cell] = here = [];
            here.Add(id);
        }

        var found = new List<DetachedMass>();
        foreach (var (id, size) in sizes.OrderBy(entry => entry.Key))
        {
            if (id == main || size < floor) continue;
            var places = components.Where(entry => entry.Value == id).Select(entry => entry.Key).ToList();
            if (!places.Any(ground.UnderSky)) continue;
            if (!places.Any(place => massesAt[place.Cell].Count > 1)) continue;   // beside, not above
            var seat = places.OrderBy(place => place.Y).ThenBy(place => place.Z).ThenBy(place => place.X).First();
            found.Add(new DetachedMass(size, seat.X, seat.Z, seat.Y));
        }
        return [.. found.OrderByDescending(mass => mass.Places)];
    }

    /// <summary>Every thing that asked to be seated and found no ground under any of its columns, with
    /// how many columns it covers — what <c>SK16</c> reports. A thing partly over ground seats on what there
    /// is, which is the same reading a slope gets.</summary>
    public static List<(string Thing, int Cells)> SeatedOnNothing(SketchLayout? state)
    {
        var layers = ResolveLayers(state);
        var seated = layers.Where(layer => layer.SeatsOnGround).ToList();
        if (seated.Count == 0) return [];

        var thingOf = seated.ToDictionary(layer => layer.Id!, layer => layer.Whole, StringComparer.Ordinal);
        var segments = RasterizeColumns(state);
        var ground = Geom.Columns.Of(segments.Where(segment => !thingOf.ContainsKey(segment.Layer))
                                        .Select(segment => (Geom.Column)segment.Cell));

        var cells = new Dictionary<string, HashSet<(int X, int Z)>>(StringComparer.Ordinal);
        foreach (var segment in segments)
            if (thingOf.TryGetValue(segment.Layer, out var thing))
            {
                if (!cells.TryGetValue(thing, out var here)) cells[thing] = here = [];
                here.Add(segment.Cell);
            }

        return [.. cells.Where(entry => !Geom.Columns.Of(entry.Value.Select(column => (Column)column)).Overlaps(ground))
                        .Select(entry => (entry.Key, entry.Value.Count))
                        .OrderByDescending(entry => entry.Count).ThenBy(entry => entry.Key, StringComparer.Ordinal)];
    }

    /// <summary>The layers that belong to a thing rather than being terrain, what the stacking rules skip: every
    /// layer naming a stated thing, and the layers each enclosure's thing is written under. A layer naming no thing is ground.</summary>
    public static HashSet<string> ThingLayers(SketchLayout? state) =>
        [.. ResolveLayers(state).Where(layer => layer.OfThing).Select(layer => layer.Id!),
         .. DrawnEnclosures(state).SelectMany(enclosure => enclosure.Layers)];

    /// <summary>Every thing on the board, each with its kind and the layers its columns are written under: the
    /// things the layers name, in the order the sketch states them, then one structure per enclosure the build
    /// derives. A thing a layer names and the sketch does not state (<c>SK35</c>) is read as a schematic, and a
    /// stated thing no layer names has no layers.</summary>
    public static IReadOnlyList<BoardThing> Things(SketchLayout? state)
    {
        var layers = ResolveLayers(state);
        var kinds = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var thing in state?.Things ?? [])
            if (thing.Id is { Length: > 0 } id) kinds.TryAdd(id, thing.Kind ?? ThingKinds.Schematic);
        var named = layers.Where(layer => layer.OfThing).Select(layer => layer.Thing!);
        return [.. kinds.Keys.Concat(named).Distinct(StringComparer.Ordinal)
                    .Select(id => new BoardThing(id, kinds.GetValueOrDefault(id, ThingKinds.Schematic),
                        [.. layers.Where(layer => layer.Thing == id).Select(layer => layer.Id!)])),
                .. DrawnEnclosures(state).Select(enclosure => enclosure.Thing)];
    }

    // ── 4-step set algebra over a shape group, carrying each cell's column ─────────────────────────
    private static Dictionary<(int, int), (int Top, int Floor)> RasterGroup(IEnumerable<SketchShape> shapes)
        => RasterGroup(shapes, out _);

    // The cells an override add claimed come back beside the columns, because "the column is its own, floor
    // and all" has to survive being merged with another mass: between two masses the taller column wins,
    // which is right for two masses meeting and wrong for a claim meeting ordinary ground.
    private static Dictionary<(int, int), (int Top, int Floor)> RasterGroup(
        IEnumerable<SketchShape> shapes, out HashSet<(int, int)> claimed,
        List<(int X, int Z, int Floor, int Top)>? spare = null, Dictionary<(int, int), string>? owners = null)
    {
        Dictionary<(int, int), (int Top, int Floor)> add = [], oadd = [];
        Dictionary<(int, int), string> addBy = [], oaddBy = [];
        var (sub, osub) = Subtractions(shapes);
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
        var result = new Dictionary<(int, int), (int Top, int Floor)>(add);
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

    private static (HashSet<(int, int)> Plain, HashSet<(int, int)> Overriding) Subtractions(IEnumerable<SketchShape> shapes)
    {
        HashSet<(int, int)> plain = [], overriding = [];
        foreach (var shape in shapes.Where(shape => shape.Role is null && shape.Operation == ShapeOperations.Subtract))
        {
            var set = shape.Override ? overriding : plain;
            foreach (var cell in RasterShape(shape)) set.Add((cell.X, cell.Z));
        }
        return (plain, overriding);
    }

    /// <summary>Whether the group's subtracts take <paramref name="cell"/> from <paramref name="shape"/>.</summary>
    private static bool Subtracted((HashSet<(int, int)> Plain, HashSet<(int, int)> Overriding) cuts, SketchShape shape, (int, int) cell) =>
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
    private static bool MergeCell(Dictionary<(int, int), (int Top, int Floor)> d, (int, int) k, (int Top, int Floor) v)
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
    private static bool Absorb(Dictionary<(int, int), (int Top, int Floor)> d,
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
    private static IEnumerable<(int X, int Z, int Top, int Floor)> RasterShape(SketchShape s)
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
        var height = HeightFn(s, [], 0, 0);
        foreach (var (x, z) in footprint)
        {
            // Away from zero, not to even. A cell's thickness is the surface read at its centre, and a
            // quad rising exactly one course a cell reads every centre on a half — so the default
            // round-half-to-even sends them alternately down and up and the flight comes out with a
            // two-block rise in every other tread, which no player walks. Gradient 1 is the only whole
            // ramp that ties on every cell, and it is the one an author states to mean forty-five degrees.
            int thickness = Math.Max(1, (int)Math.Round(height(x + 0.5, z + 0.5), MidpointRounding.AwayFromZero));
            yield return (x, z, floor + thickness, floor);
        }
    }

    // The thickness sampler for a shape: a per-vertex reading where anchor_heights lines up with the vertices,
    // else the uniform height (default 1). The result is a thickness above the floor, not an absolute
    // top.
    //
    // A closed ring and an open line read the same statement differently, because their vertices mean
    // different things. A polygon or lasso encloses its own footprint, so the heights interpolate over a TIN
    // of it — points in a Bézier fringe fall back to the nearest vertex inside Interpolate. A polyline's
    // vertices are its centreline and enclose nothing, so every cell of the band around it is somewhere
    // ALONG the line and the heights interpolate over the arc instead.
    private static Func<double, double, double> HeightFn(SketchShape s, IReadOnlyList<string> axes, double cx, double cz)
    {
        if (s.Image is { } image) return image.Thickness;
        if (ShapeLoft.Is(s)) return ShapeLoft.Thickness(s, axes, cx, cz);
        if ((s.Type == ShapeKinds.Polygon || s.Type == ShapeKinds.Lasso) && s.Vertices is { Length: >= 3 } verts
            && s.AnchorHeights is { } ah && ah.Length == verts.Length)
        {
            var poly = verts.Select(v => new[] { v[0], v[1] }).ToList();
            var tris = Triangulation.EarClip(poly);
            return (x, z) => Triangulation.Interpolate(poly, ah, tris, x, z);
        }

        if (s.Type == ShapeKinds.Polyline && s.Vertices is { Length: >= 2 } line
            && s.AnchorHeights is { } graded && graded.Length == line.Length)
        {
            // The same curve the band was offset from, so the arc a cell is read at is the arc it stands on.
            var centerline = Centerline.Of([.. line.Select(v => new[] { v[0], v[1] })]);
            if (ArcProfile.Of(centerline, graded) is { } profile)
                return (x, z) => profile.At(Geom.Algorithms.Polyline.Nearest(centerline, x, z).Arc);
        }

        double bh = s.Height ?? 1;
        return (_, _) => bh;
    }

    /// <summary>The plan shape a sketch shape is drawn as: its outline, its columns and a solid's body.</summary>
    internal static Shape ShapeOf(SketchShape s) => s.Type switch
    {
        ShapeKinds.Rectangle => Shape.Rectangle(s.MinX ?? 0, s.MinZ ?? 0, s.MaxX ?? 0, s.MaxZ ?? 0),
        ShapeKinds.Circle    => Shape.Circle(s.CenterX ?? 0, s.CenterZ ?? 0, s.Radius ?? 0),
        ShapeKinds.Polygon or ShapeKinds.Lasso => Shape.Polygon(s.Vertices ?? [], HandlesOf(s.Controls)),
        ShapeKinds.Polyline => Shape.Line(Centerline.Of(s.Vertices ?? []), s.Radius ?? 0, ParseStrokeEdge(s.StrokeEdge), s.StrokeSeed ?? 0,
                                                  s.StrokeEnds == "round" ? LineEnds.Round : LineEnds.Square),
        _ => SketchSolids.BodyOf(s) is { } body ? Shape.Of(body) : Shape.Area([]),
    };

    private static Func<int, (double[]? In, double[]? Out)>? HandlesOf(Dictionary<string, SketchControl>? controls)
        => controls is null || controls.Count == 0 ? null
         : at => controls.GetValueOrDefault(at.ToString()) is { } control ? (control.In, control.Out) : (null, null);

    private static StrokeEdge ParseStrokeEdge(string? edge) => edge switch
    {
        "rough"   => Geom.Algorithms.StrokeEdge.Rough,
        "tapered" => Geom.Algorithms.StrokeEdge.Tapered,
        _         => Geom.Algorithms.StrokeEdge.Solid,
    };

    // ── symmetry ──────────────────────────────────────────────────────────────────────────────────
    /// <summary>One shape's image under <paramref name="axis"/>. What a shape <b>says</b> travels with the
    /// image beside its geometry: an image whose paint is dropped is ground the map default finishes, and both
    /// grains of paint — the <c>theme</c> and the <c>material</c> — have to survive, since a scope resolver
    /// asks whether a shape states either.</summary>
    private static SketchShape MirrorShape(SketchShape s, string axis, double cx, double cz, IReadOnlyList<string> axes)
    {
        if (SketchSolids.Is(s)) return SketchSolids.Mirror(s, axis, cx, cz);
        // An image covers the drawn shape's own cells, each carried through the axis, and reads its thickness at the point
        // each of its own came from. Rasterizing the turned outline afresh would decide a cell whose centre lies
        // on the outline one way on the drawn shape and the other way on the image.
        var thickness = new Lazy<Func<double, double, double>>(() => HeightFn(s, axes, cx, cz));
        var back = Symmetry.Inverse(axis);
        var carried = new ShapeImage(
            () => CellsOf(s).Select(cell => Symmetry.ApplyCell(cell.X, cell.Z, axis, cx, cz)),
            (x, z) => { var (fromX, fromZ) = Symmetry.Apply(x, z, back, cx, cz); return thickness.Value(fromX, fromZ); });
        // Polygon/lasso: transform vertices + Bézier handles in place, keeping anchor_heights index-aligned
        // (height is invariant) so a per-vertex surface mirrors correctly.
        if ((s.Type == "polygon" || s.Type == "lasso") && s.Vertices is { } verts)
        {
            var nv = verts.Select(v => { var (x, z) = Symmetry.Apply(v[0], v[1], axis, cx, cz); return new[] { x, z }; }).ToArray();
            Dictionary<string, SketchControl>? nc = null;
            if (s.Controls is { } ctrls)
            {
                nc = [];
                foreach (var (k, c) in ctrls)
                {
                    var nco = new SketchControl();
                    if (c.In  is { } i) { var (x, z) = Symmetry.Apply(i[0], i[1], axis, cx, cz); nco.In  = [x, z]; }
                    if (c.Out is { } o) { var (x, z) = Symmetry.Apply(o[0], o[1], axis, cx, cz); nco.Out = [x, z]; }
                    nc[k] = nco;
                }
            }
            return new SketchShape
            {
                Image = carried,
                Id = s.Id, Type = s.Type, Operation = s.Operation, Override = s.Override,
                Vertices = nv, Controls = nc, AnchorHeights = s.AnchorHeights, Height = s.Height, Floor = s.Floor,
                HeightMode = s.HeightMode, Skirt = s.Skirt, ReliefScope = s.ReliefScope, Theme = s.Theme,
                Material = s.Material, Points = s.Points,
            };
        }
        // Rectangle/circle/path: flatten the transformed footprint to a polygon (uniform height carried). A
        // path mirrors as its band rather than as its centerline: a reflection reverses handedness, so
        // re-deriving the band on the far side would swap which edge a rough or tapered width was drawn on.
        var ring = ShapeOf(s).Outline.Select(p => { var (x, z) = Symmetry.Apply(p[0], p[1], axis, cx, cz); return new[] { x, z }; }).ToArray();
        return new SketchShape
        {
            Image = carried,
            Id = s.Id, Type = "polygon", Operation = s.Operation, Override = s.Override,
            Vertices = ring, Height = s.Height, Floor = s.Floor,
            HeightMode = s.HeightMode, Skirt = s.Skirt, ReliefScope = s.ReliefScope, Theme = s.Theme,
            Material = s.Material,
        };
    }
}
