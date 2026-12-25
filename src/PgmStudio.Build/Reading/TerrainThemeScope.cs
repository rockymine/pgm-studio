using PgmStudio.Geom;
using PgmStudio.Minecraft;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Change;
using PgmStudio.Build.Lay;

namespace PgmStudio.Build.Reading;

/// <summary>What paints each cell of a sketch: the smallest shape there that states a theme or a material, else the map default.</summary>
public static class TerrainThemeScope
{
    /// <summary>What paints each cell of a layout.</summary>
    public static Func<string, int, int, CellPaint> ThemeAt(string layoutJson, string? placesJson = null) => PaintOf(layoutJson, placesJson).At;

    /// <summary>The paint a layout states: its themes, and each cell's theme with the image of its shape there.</summary>
    /// <param name="layoutJson">The layout document.</param>
    /// <param name="placesJson">The places document, which a rule held to a place reads.</param>
    public static MapPaint PaintOf(string layoutJson, string? placesJson = null)
    {
        var layout = SketchLayout.Parse(layoutJson);

        var themes = new Dictionary<string, TerrainTheme>();
        foreach (var (id, json) in layout?.Themes ?? new())
            themes[id] = TerrainThemeJson.Deserialize(json.GetRawText());

        var mapDefault = layout?.MapTheme is { } mt && themes.TryGetValue(mt, out var mapTheme)
            ? mapTheme : TerrainTheme.Default;

        var shapeTheme = new Dictionary<(string Layer, string Shape), (string Name, TerrainTheme Theme)>();
        var layers = SketchLayout.Stack(layout);
        foreach (var layer in layers)
            foreach (var s in layer.Shapes)
                if (MaterialOf(s) is { } material)
                    shapeTheme[(layer.Id!, s.Id)] = (MaterialName(s.Id), TerrainTheme.OfMaterial(material, mapDefault));
                else if (s.Theme is { } tid && themes.TryGetValue(tid, out var theme))
                    shapeTheme[(layer.Id!, s.Id)] = (tid, theme);
        IReadOnlyList<(string Name, TerrainTheme Theme)> named = [.. shapeTheme.Values.Prepend((MapThemeName(layout), mapDefault)).DistinctBy(theme => theme.Item1)];

        var places = PlaceAreas.Of(placesJson);
        var waters = (layout?.Paint ?? []).Where(rule => !rule.Off && rule.Material is not null && WaterOf(rule.Near) is not null)
            .Select(rule => rule.Id).ToList();
        var symmetry = layout.Fold();
        IReadOnlyList<Frame> frames = [default, .. symmetry.Copies];
        var images = symmetry.Order > 1 ? SketchRasterizer.GroundImages(layoutJson) : [];

        var cellToShape = shapeTheme.Count == 0 ? [] : SketchRasterizer.ShapeThemeOwners(layoutJson);
        // A shape stating what it is made of is that material whole, so no rule lays over it.
        var madeOf = MadeOfMaterial(layout);
        if (shapeTheme.Count > 0) PaintEnclosures(layoutJson, shapeTheme, madeOf, cellToShape);

        MapPaint Laid(Func<string, double, IReadOnlySet<Column>>? wet)
        {
            var rules = RulesOf(layout, places, wet);
            var plain = new CellPaint(mapDefault, Rules: rules, Name: MapThemeName(layout));
            CellPaint Plain(string layer, int x, int z) =>
                images.TryGetValue((layer, x, z), out var image) ? plain with { Image = image } : plain;
            if (shapeTheme.Count == 0) return new MapPaint(named, frames, Plain) { Waters = waters };

            // A theme saying its edges are the ground's is composed against the map default, which is the board's
            // own answer to what its landmass looks like where it stops. Composed here rather than stored
            // composed, because the same paint scoped onto a board with a different default takes that board's.
            var standing = layers.Where(layer => !layer.OfPiece && layer.Shapes.Any(StandsOnGround))
                .ToDictionary(layer => layer.Id!, layer => (IReadOnlyDictionary<string, StandingShape>)layer.Shapes.Where(StandsOnGround)
                    .DistinctBy(shape => shape.Id).ToDictionary(shape => shape.Id, shape => new StandingShape(
                        new CellPaint(shapeTheme[(layer.Id!, shape.Id)].Theme, Name: MaterialName(shape.Id)),
                        shape.HeightMode?.ToLowerInvariant() == HeightModes.Drape, SketchSolids.Is(shape))));

            CellPaint Painted(IReadOnlyList<(string Shape, int Image)> owners, string layer, int x, int z)
            {
                if (owners is not [var owner, ..] || !shapeTheme.TryGetValue((layer, owner.Shape), out var theme)) return Plain(layer, x, z);
                var stood = standing.TryGetValue(layer, out var shapes) && shapes.ContainsKey(owner.Shape)
                    ? new StoodOn(owner.Shape, Painted([.. owners.Where(under => !shapes.ContainsKey(under.Shape))], layer, x, z), shapes) : null;
                return new CellPaint(TerrainTheme.OverGround(theme.Theme, mapDefault), owner.Image,
                    madeOf.Contains((layer, owner.Shape)) ? null : rules, theme.Name, stood);
            }
            return new MapPaint(named, frames, (layer, x, z) => Painted(cellToShape.GetValueOrDefault((layer, x, z)) ?? [], layer, x, z))
                { Waters = waters };
        }

        var paint = Laid(null);
        return waters.Count > 0 ? paint with { Wetted = Laid } : paint;

        static HashSet<(string Layer, string Shape)> MadeOfMaterial(SketchLayout? layout) =>
            [.. SketchLayout.Stack(layout).SelectMany(layer => layer.Shapes.Where(shape => MaterialOf(shape) is not null)
                                                                            .Select(shape => (layer.Id!, shape.Id)))];
    }

    private static void PaintEnclosures(
        string layoutJson,
        Dictionary<(string Layer, string Shape), (string Name, TerrainTheme Theme)> shapeTheme, HashSet<(string Layer, string Shape)> madeOf,
        Dictionary<(string Layer, int X, int Z), IReadOnlyList<(string Shape, int Image)>> cellToShape)
    {
        foreach (var copies in SketchRasterizer.Enclosures(layoutJson).GroupBy(enclosure => enclosure.PartsLayer))
        {
            var drawn = copies.First();
            if (drawn.Shapes.FirstOrDefault(id => shapeTheme.ContainsKey((drawn.Layer, id))) is not { } owner) continue;
            foreach (var layer in drawn.Layers)
            {
                shapeTheme[(layer, owner)] = shapeTheme[(drawn.Layer, owner)];
                if (madeOf.Contains((drawn.Layer, owner))) madeOf.Add((layer, owner));
            }
            foreach (var (copy, image) in copies.Select((copy, image) => (copy, image)))
                foreach (var (layer, (x, z)) in copy.PieceCells)
                    cellToShape.TryAdd((layer, x, z), [(owner, image)]);
        }
    }

    private static bool StandsOnGround(SketchShape shape) =>
        MaterialOf(shape) is not null && !shape.Override && (SketchRasterizer.IsErected(shape) || SketchSolids.Is(shape));

    /// <summary>What the build record calls the map default: the theme id the layout names, or
    /// <see cref="PieceDefaults.Theme"/> where it names none.</summary>
    public static string MapThemeName(SketchLayout? layout) =>
        layout?.MapTheme is { Length: > 0 } named ? named : PieceDefaults.Theme;

    /// <summary>What the build record calls the paint of a shape stating what it is made of.</summary>
    public static string MaterialName(string shapeId) => $"material:{shapeId}";

    /// <summary>A layout's paint rules as the painter reads them, in order, with each <c>near</c> resolved to the
    /// cells beside the modifier or the place of <paramref name="places"/> it names. A rule switched off, or one
    /// whose material will not read, is left out, as is one held to a fluid where no <paramref name="wet"/> is
    /// given; a layout stating none answers null.</summary>
    public static IReadOnlyList<PaintRule>? RulesOf(SketchLayout? layout,
                                                    IReadOnlyDictionary<string, MaskArea>? places = null,
                                                    Func<string, double, IReadOnlySet<Column>>? wet = null)
    {
        if (layout?.Paint is not { Count: > 0 } stated) return null;
        var rules = new List<PaintRule>();
        foreach (var rule in stated)
        {
            if (rule.Off || rule.Material is not { } json) continue;
            TerrainMaterial material;
            try { material = TerrainThemeJson.DeserializeMaterial(json.GetRawText()); }
            catch (System.Text.Json.JsonException) { continue; }
            List<Mask> masks = [new DepthMask(Math.Max(1, rule.Depth ?? 1))];
            if (rule.Slope is { Length: > 0 } slope) masks.Add(new SlopeMask(slope[0], slope.Length > 1 ? slope[1] : null));
            if (rule.Y is { Length: > 0 } heights) masks.Add(new HeightMask(heights[0], heights.Length > 1 ? heights[1] : null));
            if (WaterOf(rule.Near) is { } water)
            {
                if (wet is null) continue;
                masks.Add(new CellsMask(wet(water, Math.Max(0, rule.Near!.Width))));
            }
            else if (rule.Near is { } near
                && CellsNear(layout, near, places ?? new Dictionary<string, MaskArea>()) is { } cells)
                masks.Add(new CellsMask(cells));
            if (rule.Noise is { } noise) masks.Add(new NoiseMask(Math.Max(1, noise.Cell), noise.Above, noise.Seed));
            rules.Add(new PaintRule(material, masks, rule.Id));
        }
        return rules.Count == 0 ? null : rules;
    }

    private static string? WaterOf(PaintNearJson? near) => near is { Fluid: { Length: > 0 } fluid } ? fluid : null;

    private static IReadOnlySet<Column> CellsNear(SketchLayout layout, PaintNearJson near, IReadOnlyDictionary<string, MaskArea> places)
    {
        var sketch = new SketchImages(layout);
        var areas = (near.Modifier, near.Place) switch
        {
            ({ } id, null) when layout.Modifiers?.FirstOrDefault(entry => entry.Id == id) is { } modifier
                && ModifierReader.SpecOf(modifier, sketch.Of(modifier.Mask)) is { } spec =>
                [.. spec.Areas.Select(area => Modifiers.Followed(spec.Op, area))],
            (null, { } id) when places.TryGetValue(id, out var place) => sketch.Of(place),
            _ => [],
        };
        if (areas.Count == 0) return new HashSet<Column>();
        return SketchTerraform.Near(areas, SketchRasterizer.RasterizeColumns(sketch).Select(segment => segment.Cell).ToHashSet(), Math.Max(0, near.Width));
    }

    /// <summary>PT7 — every paint rule whose <c>near</c> is held to nothing: it names a modifier the layout does not
    /// state, a place the map's places do not hold, both kinds or neither. Such a rule lays nothing.</summary>
    public static IEnumerable<Finding> HeldToNothing(MapDocuments documents)
    {
        if (documents.LayoutJson is not { } layoutJson) yield break;
        SketchLayout? layout;
        try { layout = SketchLayout.Parse(layoutJson); }
        catch (System.Text.Json.JsonException) { yield break; }
        if (layout is null) yield break;
        foreach (var finding in FieldCheck.Of(LayoutFields.Near, new PlacedPaint(layout, [.. PlaceAreas.Ids(documents.PlacesJson)])))
            yield return finding;
    }

    /// <summary>SK23 — every themed shape whose theme cannot show itself on it, because the shape has no
    /// interior column and so is rim and wall the whole way. A theme decides which of its buckets a block
    /// takes from whether that block's column is an edge; a shape every one of whose columns touches the void
    /// is an edge under every <c>rimEdges</c> setting, so the surface and the fill are unreachable and the
    /// pattern the theme was chosen for cannot appear at any size.
    ///
    /// <para>Only where the theme's <b>rim is enabled</b>: with it off the top course falls to the surface
    /// and the theme shows exactly as it was written, which is the honest way to paint thin ground.
    /// And only for a shape stating a <c>theme</c> — one stating a <c>material</c> has a single bucket and
    /// nothing to hide.</para>
    ///
    /// <para>The footprint an interior is judged against is the <b>layer's</b>, not the shape's: a stilt in
    /// the middle of a platform they share has interior columns and a stilt on a layer of its own does not,
    /// and that difference is the whole of what makes the paint appear or not.</para></summary>
    public static Findings Check(string layoutJson)
    {
        var layout = SketchLayout.Parse(layoutJson);
        if (layout is null) return Findings.None;

        var themes = new Dictionary<string, TerrainTheme>();
        foreach (var (id, theme) in ThemesOf(layoutJson)) themes[id] = theme;
        if (themes.Count == 0) return Findings.None;

        // The shapes worth measuring: a stated theme, no material beside it, and a rim that paints.
        var watched = new Dictionary<(string Layer, string Shape), string>();
        foreach (var layer in SketchLayout.Stack(layout))
            foreach (var shape in layer.Shapes)
                if (shape.Material is null && shape.Role is null && shape.Theme is { } id
                    && themes.TryGetValue(id, out var theme) && theme.Rim.Enabled)
                    watched[(layer.Id ?? "", shape.Id)] = id;
        if (watched.Count == 0) return Findings.None;

        var footprint = new Dictionary<string, HashSet<Column>>();
        foreach (var segment in SketchRasterizer.RasterizeColumns(new SketchImages(layout)))
        {
            if (!footprint.TryGetValue(segment.Layer, out var cells))
                footprint[segment.Layer] = cells = [];
            cells.Add((segment.X, segment.Z));
        }

        var owned = new Dictionary<(string Layer, string Shape), List<Column>>();
        foreach (var ((layer, x, z), owners) in SketchRasterizer.ShapeThemeOwners(layoutJson))
        {
            var shape = owners[0].Shape;
            if (!watched.ContainsKey((layer, shape))) continue;
            if (!owned.TryGetValue((layer, shape), out var cells)) owned[(layer, shape)] = cells = [];
            cells.Add((x, z));
        }

        // Reported per (layer, theme) and not per shape: the fix is one decision for all of them — turn that
        // theme's rim off, or say what those shapes are made of — and a board drawn out of small pieces has
        // hundreds, `opus5-slipway` 1,760 of them against eleven groups.
        var groups = new Dictionary<(string Layer, string Theme), (int Shapes, int Cells, int X, int Z, List<string> Ids)>();
        foreach (var ((layer, shape), cells) in owned.OrderBy(e => e.Key.Layer, StringComparer.Ordinal)
                                                     .ThenBy(e => e.Key.Shape, StringComparer.Ordinal))
        {
            var here = footprint.GetValueOrDefault(layer) ?? [];
            if (cells.Any(cell => cell.Beside(Neighbours.Eight).All(here.Contains))) continue;
            var (x, z) = cells.Min();
            var key = (layer, watched[(layer, shape)]);
            if (groups.TryGetValue(key, out var seen))
            {
                if (seen.Ids.Count < NamedShapes && shape.Length > 0) seen.Ids.Add(shape);
                groups[key] = seen with { Shapes = seen.Shapes + 1, Cells = seen.Cells + cells.Count };
            }
            else groups[key] = (1, cells.Count, x, z, shape.Length > 0 ? [shape] : []);
        }

        var findings = new List<Finding>();
        foreach (var ((layer, theme), (shapes, cells, x, z, ids)) in
                 groups.OrderByDescending(e => e.Value.Shapes).ThenBy(e => e.Key.Layer, StringComparer.Ordinal))
            findings.Add(new Finding(SketchRules.ThemeShowsOnlyItsEdge,
                $"{Wording.Count(shapes, "shape", "shapes")} on layer '{layer}' use palette '{theme}' and none of "
                + $"their {Wording.Count(cells, "column", "columns")} has ground on all 8 sides, first at ({x}, {z})"
                + (ids.Count > 0
                    ? $", including {Wording.Ids(ids)}"
                      + (shapes > ids.Count ? " and others" : "")
                    : ""),
                Severity.Complaint, Field: $"layers.{layer}.shapes",
                Subjects: ids.Count > 0 ? ids : null));
        return findings;
    }

    /// <summary>How many of a group's shapes are named in its finding, before the rest become an ellipsis. A
    /// handful is what an author needs to find the group on the canvas; the count is what says how big it
    /// is.</summary>
    private const int NamedShapes = 5;

    /// <summary>The material a shape states it is made of, or null where it states none. A blob that will not
    /// read as a material is dropped exactly as an unreadable theme is: the gate names it before the layout is
    /// stored, and a build is not the place a document is judged.</summary>
    public static TerrainMaterial? MaterialOf(SketchShape shape)
    {
        if (shape.Material is not { } json) return null;
        try { return TerrainThemeJson.DeserializeMaterial(json.GetRawText()); }
        catch (System.Text.Json.JsonException) { return null; }
    }

    /// <summary>The material a River, Lake or Coast states for the bed under its water, or null where it states
    /// none or one that will not read, which is dropped as an unreadable shape material is.</summary>
    public static TerrainMaterial? BedOf(SketchModifierJson modifier)
    {
        if (modifier.BedMaterial is not { } json) return null;
        try { return TerrainThemeJson.DeserializeMaterial(json.GetRawText()); }
        catch (System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Every bed a layout's modifiers state, by the id of the modifier that states it.</summary>
    public static IReadOnlyDictionary<string, TerrainMaterial> BedsOf(SketchImages sketch)
    {
        var beds = new Dictionary<string, TerrainMaterial>(StringComparer.Ordinal);
        foreach (var modifier in sketch.Modifiers)
            if (BedOf(modifier) is { } bed) beds[modifier.Id] = bed;
        return beds;
    }

    /// <summary>Every readable theme a layout carries, by the id it is registered under.</summary>
    public static IEnumerable<(string Id, TerrainTheme Theme)> ThemesOf(string layoutJson)
    {
        var layout = SketchLayout.Parse(layoutJson);
        foreach (var (id, json) in layout?.Themes ?? new())
        {
            TerrainTheme theme;
            try { theme = TerrainThemeJson.Deserialize(json.GetRawText()); }
            catch (System.Text.Json.JsonException) { continue; }
            yield return (id, theme);
        }
    }

}
