using PgmStudio.Criteria;
using PgmStudio.Build.Lay;
using PgmStudio.Minecraft.Movement;
﻿using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Solve;

namespace PgmStudio.Build.Reading;

/// <summary>Two shapes on one layer of which the world holds only the upper.</summary>
public readonly record struct StackedShapes(string Layer, string Lost, string Kept);

/// <summary>A polyline whose band crosses itself, with a cell of the crossing.</summary>
public readonly record struct LappedStroke(string Layer, string Shape, int X, int Z);

/// <summary>Two layers driven into each other: how deep, over how many columns, and the first of them.</summary>
public readonly record struct OverlappingLayers(string Lower, string Upper, int Courses, int X, int Z, int Cells);

/// <summary>An add over ground a subtract takes away, whether it still stands, and the first of the columns they share.</summary>
public readonly record struct AddOverSubtract(string Add, string AddLayer, string Subtract, string SubtractLayer,
                                              bool Survives, int Cells, int X, int Z);

/// <summary>A mass of ground nothing joins to the main one: how many places it holds and the lowest of them.</summary>
public readonly record struct DetachedMass(int Places, int X, int Z, int Y);

/// <summary>Two shapes on one layer of which the lower shows its theme on none of the columns they share.</summary>
public readonly record struct ThemeHidden(string Layer, string Standing, string Hidden,
                                          string StandingTheme, string HiddenTheme, int Cells, int X, int Z);

/// <summary>How deep a check reads: the document alone, or the ground it builds as well.</summary>
public enum LayoutReading
{
    /// <summary>Both readings. Every rule the gate has.</summary>
    Ground,

    /// <summary>The document alone. <see cref="SketchLayoutCheck.GroundRules"/> are not answered.</summary>
    Document,
}

/// <summary>What a sketch layout says that the build cannot honour.</summary>
public static class SketchLayoutCheck
{
    /// <summary>The rules a <see cref="LayoutReading.Document"/> check leaves unanswered, read off the rasterized spans.</summary>
    public static readonly string[] GroundRules =
    [
        SketchRules.StackedInOneLayer, SketchRules.LayersOverlap, SketchRules.MassUnreached,
        SketchRules.DrawnOverSubtraction,
        SketchRules.ThemeHiddenUnderAnother,
        // Raised by the theme gate rather than here, because it needs the theme registry as well as the
        // ground; named here because this is the list a caller taking the shallower reading is handed, and a
        // rule left unwalked is unwalked whichever gate owns it.
        SketchRules.ThemeShowsOnlyItsEdge,
    ];

    /// <summary>Read a layout as posted. A body that is not a layout at all is not this gate's to report —
    /// that is the request's own fault (<c>RQ1</c>), answered where the body is read.</summary>
    public static Findings Check(string layoutJson, LayoutReading reading = LayoutReading.Ground) =>
        Check(SketchLayout.Stated(layoutJson), reading, DressingScope.RulesOf(layoutJson));

    /// <summary>The fault of a board with no palettes, terraform or pieces, or null.</summary>
    public static Finding? Unfinished(SketchLayout? layout)
    {
        if (layout is null) return null;

        return LayoutFields.Finish.Of(layout).FirstOrDefault();
    }

    private static Findings Check(SketchLayout? layout, LayoutReading reading, IReadOnlyList<StatedRule>? rules)
    {
        if (layout is null) return Findings.None;

        var unpaired = LayoutFields.Shapes(layout).SelectMany(at => ShapeFields.Paired.SelectMany(row => row.Of(at))).ToList();
        if (unpaired.Count > 0) return unpaired;

        if (TooLarge(layout) is { } oversized) return new List<Finding> { oversized };

        var findings = new List<Finding>();

        // The ones read off the rasterized spans. Each walks every column of the board's extent, so they
        // are the whole cost of a check and the whole of what a write's reading leaves out.
        if (reading is LayoutReading.Ground)
        {
            // SK9 — a layer holds one span per column, so a second one drawn over the first is not in the world.
            foreach (var (layerId, lost, kept) in StackedInOneLayer(layout))
                findings.Add(new Finding(SketchRules.StackedInOneLayer,
                    $"shapes '{lost}' and '{kept}' overlap on layer '{layerId}'",
                    Severity.Decline, Subjects: [lost, kept]));

            // SK25 — the band is one ring and a ring is filled even-odd, so a stroke that laps itself
            // cancels the lap and builds a hole where the two windings cross.
            foreach (var (layerId, shape, x, z) in StrokesLappingThemselves(layout))
                findings.Add(new Finding(SketchRules.StrokeLapsItself,
                    $"the band of shape '{shape}' on layer '{layerId}' overlaps itself near ({x}, {z})",
                    Severity: null, Subjects: [shape]));

            // SK33 — a flat entry plate is levelled whatever stands there, so a shape laid in its way is cut down to it.
            foreach (var (shape, edge, cut, columns, removed, x, z) in PlacesCuttingShapes(layout))
                findings.Add(new Finding(SketchRules.PlaceCutsShape,
                    $"the flat entry plate of shape '{shape}' at its edge {edge} removes {Wording.Count(removed, "block")} at "
                    + $"({x}, {z}) from shape '{cut}', and cuts {Wording.Count(columns, "column")} of it",
                    Severity.Complaint, Subjects: [shape, cut]));

            var floors = RaisedHallFloors(layout).ToList();
            foreach (var (judgement, at, _) in StatedCheck.Broken(PlayCriteria.RaisedFloorUnderRoof,
                         [.. floors.Select(floor => new StatedRect(LayoutRoles.RaisedHall, default, Top: floor.Headroom))], rules))
            {
                var (modifier, shape, headroom, x, z) = floors[at];
                findings.Add(judgement.Raised() with
                {
                    Message = judgement.Noted($"modifier '{modifier}' raises the floor of shape '{shape}' at ({x}, {z}) until "
                        + (headroom > 0 ? $"{Wording.Count(headroom, "block")} of headroom are left"
                            : headroom == 0 ? "it reaches the roof" : $"it stands {Wording.Count(-headroom, "block")} over the roof")
                        + $", and a hall keeps {EnclosureLimits.LowerClearance.Lowest}"),
                    Subjects = [modifier, shape], Against = null,
                });
            }

            // SK10 — the stack is what puts air between two slabs, so a pair whose spans meet builds as one mass.
            foreach (var (lower, upper, courses, x, z, cells) in OverlappingLayerSpans(layout))
                findings.Add(new Finding(SketchRules.LayersOverlap,
                    $"layers '{lower}' and '{upper}' overlap over {Wording.Count(cells, "column")} and share "
                    + $"{Wording.Count(courses, "course")} at ({x}, {z}), more than 1 course",
                    Severity.Complaint, Subjects: [lower, upper]));

            // SK11 — ground with sky over it and no way onto it. Roofed ground is a room and stays silent.
            foreach (var (places, x, z, y) in DetachedMasses(layout))
                findings.Add(new Finding(SketchRules.MassUnreached,
                    $"island of {places} places at ({x}, {y}, {z}) has open sky over it and no route onto it "
                    + "from the largest island",
                    Severity: null));

            // SK15 — the taller add wins the column and the paint follows what forms the surface, so where the
            // smaller shape is also the shorter its theme lands on none of the ground the two share.
            foreach (var (layerId, standing, hidden, standingTheme, hiddenTheme, cells, x, z) in
                     ThemesHiddenUnderAnother(layout))
                findings.Add(new Finding(SketchRules.ThemeHiddenUnderAnother,
                    $"override add '{hidden}' on layer '{layerId}' overlaps taller override add '{standing}' "
                    + $"over {Wording.Count(cells, "column")} from ({x}, {z}), and states theme '{hiddenTheme}' "
                    + $"where '{standing}' states '{standingTheme}'",
                    Severity.Complaint, Subjects: [standing, hidden]));

            // SK13 — a subtract states the board's negative space, and an add over one is silent either way it
            // lands: it draws nothing, or it puts the ground back. A complaint either way, since a carve is the
            // way under the ground and a lid over a hole is no longer the only one.
            foreach (var (add, addLayer, subtract, subtractLayer, survives, cells, x, z) in
                     AddsOverSubtracts(layout))
                findings.Add(new Finding(SketchRules.DrawnOverSubtraction,
                    survives
                        ? $"add '{add}' on layer '{addLayer}' fills {Wording.Count(cells, "column")} from ({x}, {z}) "
                          + $"that subtract '{subtract}' on layer '{subtractLayer}' takes away"
                        : $"add '{add}' on layer '{addLayer}' draws nothing over {Wording.Count(cells, "column")} "
                          + $"from ({x}, {z}) where subtract '{subtract}' on layer '{subtractLayer}' takes them away",
                    Severity.Complaint, Subjects: [add, subtract]));
        }

        foreach (var (lower, upper) in OutOfOrder(layout))
            findings.Add(new Finding(SketchRules.StackOutOfOrder,
                $"layer '{upper}' is listed after layer '{lower}' and has a lower `base_y`",
                Severity: null, Subjects: [lower, upper]));

        findings.AddRange(FieldCheck.Of(LayoutFields.Rows, layout));

        var fold = layout.Fold();
        if (!fold.KeepsBlocks)
            findings.Add(new Finding(SketchRules.CentreSplitsBlocks,
                $"the centre ({fold.CentreX}, {fold.CentreZ}) under '{fold.Mode.Word()}' puts a copy off the block grid",
                Severity.Refusal, Field: "symmetry"));

        foreach (var drawn in LayoutFields.Shapes(layout))
        {
            var (shape, where) = drawn;
            findings.AddRange(FieldCheck.Of(ShapeFields.Rows, drawn));

            if (PerVertexHeightUnread(shape) is { } unread)
                findings.Add(new Finding(SketchRules.PerVertexHeightUnread,
                    $"{drawn.Named} {unread}",
                    Severity.Complaint, Field: $"{where}.anchor_heights", Subjects: drawn.Subjects));

            if (ShapeLoft.Unread(shape) is { } unlofted)
                findings.Add(new Finding(SketchRules.PerVertexHeightUnread,
                    $"{drawn.Named} {unlofted}",
                    Severity.Complaint, Field: $"{where}.frames", Subjects: drawn.Subjects));

            if (SideLoft.Unread(shape) is { } unsided)
                findings.Add(new Finding(SketchRules.PerVertexHeightUnread,
                    $"{drawn.Named} {unsided}",
                    Severity.Complaint, Field: $"{where}.sides", Subjects: drawn.Subjects));

            if (ShapeMesh.Unread(shape) is { } unmeshed)
                findings.Add(new Finding(SketchRules.PerVertexHeightUnread,
                    $"{drawn.Named} {unmeshed}",
                    Severity.Complaint, Field: $"{where}.points", Subjects: drawn.Subjects));

            findings.AddRange(FieldCheck.Of(EnclosureFields.Rows, drawn));

            if (EnclosureReader.Unread(shape) is { } unenclosed)
                findings.Add(new Finding(SketchRules.PerVertexHeightUnread,
                    $"{drawn.Named} {unenclosed}",
                    Severity.Complaint, Field: $"{where}.operation", Subjects: drawn.Subjects));

            // SK24 — a shape saying what paints it twice. A refusal rather than a complaint: the build has a
            // defined answer (the material, the narrower of the two), so the world is fine and the document is
            // the thing that is wrong, and a theme nothing reads is exactly the silence the rest of this class
            // exists to end.
            if (shape.Theme is not null && shape.Material is not null)
                findings.Add(new Finding(SketchRules.PaintStatedTwice,
                    $"{drawn.Named} states both theme '{shape.Theme}' and a material",
                    Severity.Refusal, Field: $"{where}.material", Subjects: drawn.Subjects));

        }

        findings.AddRange(PlateausPaintedApart(layout));

        return findings;
    }

    /// <summary>SK27 — every compiled component whose plateaus do not agree on what paints them. A plan
    /// component spanning several surfaces compiles to one shape per surface, each carrying the component's
    /// own name, so the set of shapes sharing a component name is one landform and a theme stated per shape
    /// paints it as several.
    ///
    /// <para>Reported per component and not per shape: the fix is one decision over the whole flight, and the
    /// shapes are named in the finding so the riser can be found on the canvas. A component whose plateaus all
    /// state the same paint — or state none, and so all take the map default — says nothing.</para></summary>
    private static IEnumerable<Finding> PlateausPaintedApart(SketchLayout layout)
    {
        var mapDefault = layout.MapTheme is { Length: > 0 } stated ? stated : "";

        foreach (var (layer, index) in SketchLayout.Stack(layout).Select((layer, index) => (layer, index)))
        {
            var plateaus = new SortedDictionary<string, List<(string Shape, Paint Paint, int Surface)>>(StringComparer.Ordinal);
            foreach (var shape in layer.Shapes)
            {
                if (Component(shape) is not ({ } anchor, var surface)) continue;
                var paint = shape.Material is not null ? new Paint(true, "")
                    : new Paint(false, shape.Theme is { Length: > 0 } named ? named : mapDefault);
                (plateaus.TryGetValue(anchor, out var steps) ? steps : plateaus[anchor] = [])
                    .Add((shape.Id, paint, surface));
            }

            foreach (var (anchor, steps) in plateaus)
            {
                if (steps.Count < 2) continue;
                var painted = steps.Select(step => step.Paint).Distinct().ToList();
                if (painted.Count < 2) continue;

                var climb = steps.OrderBy(step => step.Surface).ToList();
                yield return new Finding(SketchRules.PlateausPaintedApart,
                    $"island '{anchor}' on layer '{layer.Id}' has {steps.Count} plateaus from "
                    + $"surface {climb[0].Surface} to {climb[^1].Surface} with "
                    + $"{painted.Count} different paints, more than 1",
                    Severity: null, Field: $"layers[{index}].layout.shapes",
                    Subjects: [.. climb.Select(step => step.Shape).Where(id => id.Length > 0)]);
            }
        }
    }

    /// <summary>What one plateau states it is painted with — a registry id, the empty id standing for the map
    /// default, or its own material instead of a theme. A shape holding both is <c>SK24</c>'s, so the two are
    /// exclusive here and the flag is enough to keep a material apart from a theme that shares its name.</summary>
    private readonly record struct Paint(bool OwnMaterial, string Theme);

    /// <summary>The plan component a compiled terrain shape belongs to and the surface it stands at, or null
    /// for a shape the compiler did not emit.
    ///
    /// <para>The compiler names a terrain shape <c>{component}-{surface}</c>, numbered past the first where
    /// one surface breaks into several patches, and gives it that surface as its thickness over a floor it
    /// states nothing about. So the component is read back by requiring the name's trailing number to be the
    /// shape's own <see cref="SketchShape.Height"/>: a drawn shape whose id happens to end in a number
    /// agrees with it only by coincidence, and a drawn shape sits on a stated <see cref="SketchShape.Floor"/>
    /// where a compiled one never does. The ringed form is tried second, so a component whose own name ends in
    /// a number keeps it.</para></summary>
    private static (string Anchor, int Surface)? Component(SketchShape shape)
    {
        if (shape.Type != ShapeKinds.Polygon || shape.Operation != "add") return null;
        if (shape.Role is not null || shape.Floor is not null || shape.Vertices is not { Length: > 0 }) return null;
        if (shape.Height is not { } thickness || thickness != Math.Floor(thickness)) return null;

        var surface = (int)thickness;
        return Trailing(shape.Id, surface) is { } anchor ? (anchor, surface)
            : Trailing(Trailing(shape.Id) ?? "", surface) is { } ringed ? (ringed, surface)
            : null;
    }

    /// <summary>The part of an id before its final <c>-number</c>, or null where it does not end in one. A
    /// number's own minus sign is part of it, so an id ending <c>--3</c> is that id cut before a surface of
    /// −3 rather than before a ring of 3. <paramref name="expected"/> is the number the caller is looking for;
    /// absent, any number matches, which is how a ring suffix is taken off before the surface underneath it is
    /// read.</summary>
    private static string? Trailing(string id, int? expected = null)
    {
        var cut = id.LastIndexOf('-');
        if (cut <= 0 || cut == id.Length - 1) return null;
        if (id[cut - 1] == '-') cut--;
        if (cut <= 0 || !int.TryParse(id.AsSpan(cut + 1), out var number)) return null;
        return expected is null || number == expected ? id[..cut] : null;
    }

    /// <summary>The one refusal, measured before any ground is walked: a board whose extent across the
    /// symmetry orbit is past <see cref="SketchRules.MaxBoardColumns"/>. A shape far out on one side widens
    /// the board by twice its distance, which is why the orbit is measured rather than the drawing. Null
    /// where the board fits, and for a board with no bounded shape in it at all.</summary>
    private static Finding? TooLarge(SketchLayout layout)
    {
        var fold = layout.Fold();
        var covered = new List<Rectangle>();

        foreach (var (shape, _) in LayoutFields.Shapes(layout))
        {
            if (Bounds(shape) is not { } box) continue;
            covered.AddRange(Enumerable.Range(0, fold.Order).Select(k => fold.Image(box, k)));
        }

        if (covered.Count == 0) return null;
        var extent = Rectangle.Around(covered);
        var columns = Columns(extent);
        if (extent.Width <= 0 || columns <= SketchRules.MaxBoardColumns) return null;

        return new Finding(SketchRules.BoardTooLarge,
            $"the layout spans {Span(extent.Width)} by {Span(extent.Depth)} columns "
            + $"across its symmetry copies, {columns:N0} columns, more than {SketchRules.MaxBoardColumns:N0} "
            + "columns");
    }

    // The ground a shape covers, before the orbit fans it — its own outline's bounding box.
    private static bool CutsNothing(SketchShape shape, SketchLayer layer)
    {
        if (!string.Equals(shape.Operation, "subtract", StringComparison.Ordinal)) return false;
        var cut = SketchRasterizer.CoveredBy(shape);
        if (cut.IsEmpty) return false;

        foreach (var other in layer.Shapes)
        {
            if (ReferenceEquals(other, shape)) continue;
            if (string.Equals(other.Operation, "subtract", StringComparison.Ordinal)) continue;
            if (ShapeRelation.Of(cut, SketchRasterizer.CoveredBy(other)).Overlaps) return false;
        }
        return true;
    }

    private static Rectangle? Bounds(SketchShape shape) => shape.Type switch
    {
        ShapeKinds.Rectangle => Rectangle.Spanning(shape.MinX ?? 0, shape.MinZ ?? 0, shape.MaxX ?? 0, shape.MaxZ ?? 0),
        ShapeKinds.Ellipse => OutlineReader.ShapeOf(shape)?.Bounds,
        ShapeKinds.Polygon or ShapeKinds.Polyline => shape.Vertices is { Length: > 0 } vertices
            ? Rectangle.Around(vertices.Select(v => (v[0], v[1]))).Grown(Reach(shape))
            : null,
        _ => SketchSolids.Is(shape) ? SketchSolids.Bounds(shape) : null,
    };


    private static string? PerVertexHeightUnread(SketchShape shape)
    {
        if (shape.AnchorHeights is not { Length: > 0 } stated) return null;
        var least = shape.Type is ShapeKinds.Polyline ? 2 : 3;
        if (shape.Type is not (ShapeKinds.Polygon or ShapeKinds.Polyline))
            return $"states {stated.Length} `anchor_heights` and is a {shape.Type ?? "shape"}";
        return shape.Vertices is { } vertices && vertices.Length >= least && vertices.Length == stated.Length
            ? null
            : $"states {stated.Length} `anchor_heights` and {Wording.Count(shape.Vertices?.Length ?? 0, "point")}, "
            + "not the same number";
    }

    private static double Reach(SketchShape shape) => shape.Type == ShapeKinds.Polyline ? Math.Abs(shape.Radius ?? 0) : 0;

    // The columns an extent covers, saturating rather than overflowing: a board stated in millions of blocks
    // per side is refused for its size, not answered with a wrapped negative.
    private static double Columns(Rectangle extent) =>
        extent.Width * extent.Depth is var columns && double.IsFinite(columns) ? columns : double.MaxValue;

    private static string Span(double side) => double.IsFinite(side) ? side.ToString("N0") : "∞";

    private static IEnumerable<(string Lower, string Upper)> OutOfOrder(SketchLayout layout)
    {
        var plain = SketchLayout.Stack(layout).Where(layer => !layer.OfPiece).ToList();
        for (var i = 1; i < plain.Count; i++)
            if (plain[i].BaseY < plain[i - 1].BaseY)
                yield return (plain[i - 1].Id ?? "", plain[i].Id ?? "");
    }

    /// <summary>What a drawing is judged by when it is declared done: the document's own gate first, since what the
    /// board names and does not have contributes no ground; then a board carrying no finish at all, which the gate
    /// cannot see because each of its checks needs something stated to disagree with.</summary>
    public static Findings Judge(string layoutJson)
    {
        var stated = SketchLayout.Stated(layoutJson);
        var judged = Check(stated, LayoutReading.Ground, DressingScope.RulesOf(layoutJson));
        if (judged.Refuses) return judged;
        return Unfinished(stated) is { } bare ? new Findings([.. judged, bare]) : judged;
    }

    private const int SeamCourses = 1;

    private const int JoinedRise = 2;

    /// <summary>Every pair of overriding adds on one layer where one shape's theme shows on none of the ground they share.</summary>
    public static List<ThemeHidden> ThemesHiddenUnderAnother(SketchLayout? state)
    {
        var found = new List<ThemeHidden>();
        var sketch = new SketchImages(state);
        foreach (var layer in sketch.Layers)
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

            HashSet<Column> Placed(SketchShape shape, bool mirrors) =>
                [.. (mirrors ? sketch.Further.Prepend(0) : [0]).SelectMany(image => SketchRasterizer.RasterShape(sketch.Of(shape, image))).Select(cell => new Column(cell.X, cell.Z))];

            for (var i = 0; i < adds.Count; i++)
            for (var j = i + 1; j < adds.Count; j++)
            {
                var (tall, low) = adds[i].Top >= adds[j].Top ? (adds[i], adds[j]) : (adds[j], adds[i]);
                if (tall.Top == low.Top || tall.Item2 == low.Item2) continue;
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

    /// <summary>Every polyline whose band crosses itself, which builds as a hole at the crossing.</summary>
    public static List<LappedStroke> StrokesLappingThemselves(SketchLayout? state)
    {
        var found = new List<LappedStroke>();
        foreach (var layer in SketchLayout.Stack(state))
            foreach (var shape in layer.Shapes)
            {
                if (shape.Type != ShapeKinds.Polyline || shape.Role is not null) continue;
                var ring = SketchRasterizer.ShapeOf(shape).Outline;
                if (ring.Count < 6) continue;
                if (Polygon.SelfCrossing(ring) is not { } at) continue;
                var (x, z) = Column.Holding(at.X, at.Z);
                found.Add(new LappedStroke(layer.Id ?? "", shape.Id, x, z));
            }
        return found;
    }

    /// <summary>Every two adds on one layer that stand over each other, where the world holds only the upper.</summary>
    public static List<StackedShapes> StackedInOneLayer(SketchLayout? state)
    {
        var found = new List<StackedShapes>();
        foreach (var layer in SketchLayout.Stack(state))
        {
            var adds = layer.Shapes
                .Where(shape => shape.Role is null && shape.Operation != ShapeOperations.Subtract && !SketchRasterizer.IsErected(shape)
                                && !SketchSolids.Is(shape))
                .ToList();
            var kept = new HashSet<string>(adds.Where(shape => shape.Override).Select(shape => shape.Id),
                                           StringComparer.Ordinal);
            if (adds.Count < 2) continue;

            var byCell = new Dictionary<Column, List<(string Id, int Floor, int Top)>>();
            foreach (var shape in adds)
                foreach (var (x, z, top, floor) in SketchRasterizer.RasterShape(shape))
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
                    if (spans[j].Floor < spans[i].Top) continue;
                    if (kept.Contains(spans[i].Id)) continue;
                    if (seen.Add((spans[i].Id, spans[j].Id)))
                        found.Add(new StackedShapes(layer.Id!, spans[i].Id, spans[j].Id));
                }
            }
        }
        return found;
    }

    /// <summary>Every add over a subtract, asked on another layer only where that layer holds ground.</summary>
    public static List<AddOverSubtract> AddsOverSubtracts(SketchLayout? state)
    {
        var subtracts = new List<Cut>();
        var adds = new List<Cut>();
        var index = 0;
        foreach (var layer in SketchLayout.Stack(state))
        {
            var baseY = (int)Math.Round(layer.BaseY);
            foreach (var shape in layer.Shapes)
            {
                index++;
                if (shape.Role is not null) continue;
                var spans = new Dictionary<Column, (int Floor, int Top)>();
                foreach (var (x, z, top, floor) in SketchRasterizer.RasterShape(shape))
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

                var contested = new List<Column>();
                foreach (var (cell, span) in add.Spans)
                {
                    if (!subtract.Spans.TryGetValue(cell, out var hole)) continue;
                    if (sameLayer && add.Override && span.Floor > hole.Floor) continue;
                    if (span.Top <= hole.Floor || span.Floor >= hole.Top) continue;
                    if (!sameLayer && !CutsGround(subtract, cell, hole, span, adds)) continue;
                    contested.Add(cell);
                }
                if (contested.Count == 0) continue;

                var survives = !sameLayer || (add.Override && !subtract.Override);
                var first = contested.MinBy(cell => (cell.Z, cell.X));
                found.Add(new AddOverSubtract(add.Id, add.Layer, subtract.Id, subtract.Layer,
                                              survives, contested.Count, first.X, first.Z));
            }
        return found;
    }

    private static bool CutsGround(Cut subtract, Column cell, (int Floor, int Top) hole, (int Floor, int Top) span,
        List<Cut> adds) =>
        adds.Any(ground => ground.Layer == subtract.Layer && ground.Index < subtract.Index
            && ground.Spans.TryGetValue(cell, out var held)
            && Math.Max(Math.Max(held.Floor, hole.Floor), span.Floor) < Math.Min(Math.Min(held.Top, hole.Top), span.Top));

    /// <summary>Every two layers that share more than one course.</summary>
    public static List<OverlappingLayers> OverlappingLayerSpans(SketchLayout? state)
    {
        var sketch = new SketchImages(state);
        var pieces = SketchRasterizer.PieceLayers(sketch);
        var byCell = new Dictionary<Column, List<ColumnSegment>>();
        foreach (var segment in SketchRasterizer.RasterizeColumns(sketch))
        {
            if (pieces.Contains(segment.Layer)) continue;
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
                if (ordered[i].Layer == ordered[j].Layer) continue;
                var shared = Math.Min(ordered[i].YTop, ordered[j].YTop) - ordered[j].YFloor;
                if (shared <= SeamCourses) continue;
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

    /// <summary>Every mass of open ground that stands over other ground with no way onto it.</summary>
    public static List<DetachedMass> DetachedMasses(SketchLayout? state, int floor = 16)
    {
        var sketch = new SketchImages(state);
        var pieces = SketchRasterizer.PieceLayers(sketch);
        var ground = WalkGround.OfSpans(
            SketchRasterizer.RasterizeColumns(sketch).Where(segment => !pieces.Contains(segment.Layer) && segment.LastY >= segment.YFloor)
                                   .Select(segment => (segment.X, segment.Z, segment.YFloor, segment.LastY)), []);
        if (ground.Ground.Count == 0) return [];

        var components = Walk.Components(ground, JoinedRise);
        var sizes = components.GroupBy(entry => entry.Value)
                              .ToDictionary(group => group.Key, group => group.Count());
        var main = sizes.OrderByDescending(entry => entry.Value).ThenBy(entry => entry.Key).First().Key;

        var massesAt = new Dictionary<Column, HashSet<int>>();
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
            if (!places.Any(place => massesAt[place.Cell].Count > 1)) continue;
            var seat = places.OrderBy(place => place.Y).ThenBy(place => place.Z).ThenBy(place => place.X).First();
            found.Add(new DetachedMass(size, seat.X, seat.Z, seat.Y));
        }
        return [.. found.OrderByDescending(mass => mass.Places)];
    }

    /// <summary>Each shape a flat entry of an enclosure cuts on the drawn half, meshes left out.</summary>
    public static IEnumerable<(string Shape, int Edge, string Cut, int Columns, int Removed, int X, int Z)> PlacesCuttingShapes(
        SketchLayout? state)
    {
        var sketch = new SketchImages(state);
        var enclosures = SketchRasterizer.DrawnEnclosures(sketch);
        if (enclosures.Count == 0) yield break;
        var history = SketchRasterizer.GroundHistory(sketch);
        var owners = SketchRasterizer.ShapeScopeOwners(sketch, shape => !ShapeMesh.Is(shape));
        foreach (var enclosure in enclosures)
        {
            var stage = enclosure.MoveOf(StampParts.Plates).Name;
            if (history.FirstOrDefault(made => made.Name == stage)?.Removed is not { } removed) continue;
            foreach (var entry in enclosure.Entries)
                foreach (var cuts in entry.Place.Keys
                             .Where(cell => removed.ContainsKey(cell)
                                            && owners.TryGetValue((enclosure.Layer, cell.X, cell.Z), out var owner)
                                            && owner[0].Image == 0)
                             .Select(cell => (Cell: cell, Removed: removed[cell].Count,
                                              Owner: owners[(enclosure.Layer, cell.X, cell.Z)][0].Shape))
                             .GroupBy(cut => cut.Owner))
                {
                    var most = cuts.OrderByDescending(cut => cut.Removed).ThenBy(cut => cut.Cell.X).ThenBy(cut => cut.Cell.Z).First();
                    yield return (entry.Shape, entry.Edge, cuts.Key, cuts.Count(), most.Removed, most.Cell.X, most.Cell.Z);
                }
        }
    }

    /// <summary>Each hall a floor modifier raises the floor of, at its column of least headroom.</summary>
    public static IEnumerable<(string Modifier, string Shape, int Headroom, int X, int Z)> RaisedHallFloors(SketchLayout? state)
    {
        var sketch = new SketchImages(state);
        var halls = sketch.Modifiers.Where(modifier => !modifier.Off)
            .SelectMany(modifier => ModifierGrounds.Of(modifier).Floors.Select(shape => (modifier.Id, Shape: shape))).ToList();
        if (halls.Count == 0) yield break;
        var raisedBy = SketchRasterizer.FloorRaisers(sketch);
        foreach (var enclosure in SketchRasterizer.DrawnEnclosures(sketch))
        {
            var low = enclosure.Floor.Where(floor => raisedBy.ContainsKey((enclosure.Layer, floor.Key)))
                .Select(floor => (Headroom: enclosure.RoofYAt(floor.Key) - floor.Value, Cell: floor.Key))
                .OrderBy(floor => floor.Headroom).ThenBy(floor => floor.Cell.X).ThenBy(floor => floor.Cell.Z).ToList();
            foreach (var (headroom, cell) in low.DistinctBy(floor => raisedBy[(enclosure.Layer, floor.Cell)]))
            {
                var modifier = raisedBy[(enclosure.Layer, cell)];
                var shape = halls.First(hall => hall.Id == modifier && enclosure.Shapes.Contains(hall.Shape)).Shape;
                yield return (modifier, shape, headroom, cell.X, cell.Z);
            }
        }
    }

    private sealed record Cut(string Id, string Layer, bool Override, int Index,
                              Dictionary<Column, (int Floor, int Top)> Spans);
}
