using PgmStudio.Geom;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>
/// Scoped terrain-paint theme resolution for the world export (docs/world-export/terrain-painting.md TP10). It
/// turns the paint data on the <see cref="SketchLayout"/> — the theme-JSON registry, the map-default id, and
/// each shape's own <see cref="SketchShape.Theme"/> or <see cref="SketchShape.Material"/> — into a per-cell
/// <c>themeAt(x, z)</c> the painter reads. A cell in a painted shape paints that shape's; every other cell
/// paints the map default; where painted shapes overlap the smaller (most specific) wins, resolved through
/// <see cref="SketchRasterizer"/>.
///
/// <para>A shape's <c>material</c> arrives here as the theme it means (<see cref="TerrainTheme.OfMaterial"/>),
/// so the painter has one input and not two: what a shape is made of and what paints the ground it is part of
/// are the same answer at two grains, and only this class knows which grain a cell was stated at. A theme
/// stating <c>edgesFromGround</c> is a third: paint laid <em>over</em> a landmass rather than the landmass
/// itself, so it keeps its surface and its fill and takes the rim and the wall from the map default
/// (<see cref="TerrainTheme.OverGround"/>, TP23).</para>
/// <para>Theming lives on the sketch geometry, not the plan: the scope is the shape, rasterised fresh at export,
/// so reshaping a shape moves its paint with it. The sibling of <see cref="TeamTerritory"/> for team ownership.</para>
/// </summary>
public static class TerrainThemeScope
{
    /// <summary>The per-cell paint resolver for <see cref="TerrainPainter"/>: the theme a cell paints with, and
    /// the turn of the orbit image of its shape that claimed it. Returns a constant map-default resolver when
    /// nothing is themed (a plain sketch), so the common path allocates nothing per cell.
    ///
    /// <para>The turn is read from the fan — which image of the shape's orbit covers the cell — and never from
    /// the board's fold, which would turn a second time a shape the author drew on the far half. A cell the map
    /// default paints belongs to no shape's orbit and is painted as stated.</para>
    /// <para><paramref name="placesJson"/> is the map's places document, which a paint rule held to a place
    /// reads.</para></summary>
    public static Func<string, int, int, CellPaint> ThemeAt(string layoutJson, string? placesJson = null)
    {
        var layout = SketchLayout.Parse(layoutJson);

        var themes = new Dictionary<string, TerrainTheme>();
        foreach (var (id, json) in layout?.Themes ?? new())
            themes[id] = TerrainThemeJson.Deserialize(json.GetRawText());

        var mapDefault = layout?.MapTheme is { } mt && themes.TryGetValue(mt, out var mapTheme)
            ? mapTheme : TerrainTheme.Default;

        // (layer, shapeId) → its resolved theme, over every shape in every layer that states what paints it.
        // Keyed with the layer because a shape id is unique within its layer and not across the stack: two
        // made things compiled by one tool carry the same shape ids on different layers, and a cell is owned
        // by a shape of its own layer.
        //
        // A shape states its paint at one of two grains. A `theme` names the registry, which is ground: five
        // buckets chosen per column by whether the column is an edge. A `material` says what the shape is made
        // of, which is one bucket over its whole span (TP22) — and it is read first, because it is the
        // narrower statement; a document holding both is refused before it is stored (SK24), so the order
        // settles a case that only reaches a build unstored.
        var shapeTheme = new Dictionary<(string Layer, string Shape), TerrainTheme>();
        var shapeName = new Dictionary<(string Layer, string Shape), string>();
        foreach (var layer in SketchLayout.Stack(layout))
            foreach (var s in layer.Shapes)
            {
                if (MaterialOf(s) is { } material)
                {
                    shapeTheme[(layer.Id!, s.Id)] = TerrainTheme.OfMaterial(material, mapDefault);
                    shapeName[(layer.Id!, s.Id)] = MaterialName(s.Id);
                }
                else if (s.Theme is { } tid && themes.TryGetValue(tid, out var theme))
                {
                    shapeTheme[(layer.Id!, s.Id)] = theme;
                    shapeName[(layer.Id!, s.Id)] = tid;
                }
            }

        var rules = RulesOf(layout, PlaceAreas.Of(placesJson));
        var plain = new CellPaint(mapDefault, Rules: rules, Name: MapThemeName(layout));
        if (shapeTheme.Count == 0) return (_, _, _) => plain;

        // A theme saying its edges are the ground's is composed against the map default, which is the board's
        // own answer to what its landmass looks like where it stops (TP23). Composed here rather than stored
        // composed, because the same paint scoped onto a board with a different default takes that board's.
        var cellToShape = SketchRasterizer.ShapeThemeOwners(layoutJson);
        // A shape stating what it is made of is that material whole, so no rule lays over it.
        var madeOf = MadeOfMaterial(layout);
        PaintEnclosures(layoutJson, layout, shapeTheme, shapeName, madeOf, cellToShape);

        // One turn per image, about the origin: a block's direction is an offset and has no position to fan.
        var symmetry = new DressingSymmetry(SketchLayout.MirrorModeOf(layout));
        var turns = Enumerable.Range(0, symmetry.Order).Select(symmetry.Turn).ToArray();

        return (layer, x, z) => cellToShape.TryGetValue((layer, x, z), out var owner)
            && shapeTheme.TryGetValue((layer, owner.Shape), out var theme)
                ? new CellPaint(TerrainTheme.OverGround(theme, mapDefault), turns[owner.Image],
                                madeOf.Contains((layer, owner.Shape)) ? null : rules, shapeName[(layer, owner.Shape)])
                : plain;

        static HashSet<(string Layer, string Shape)> MadeOfMaterial(SketchLayout? layout) =>
            [.. SketchLayout.Stack(layout).SelectMany(layer => layer.Shapes.Where(shape => MaterialOf(shape) is not null)
                                                                            .Select(shape => (layer.Id!, shape.Id)))];
    }

    /// <summary>Scopes the made layer of every enclosure to the first of its shapes that states its paint: each
    /// cell of its floor, its fill, its bedrock ring and its passages, on <see cref="Enclosure.MadeLayer"/>, with
    /// the image of the enclosure that laid it. That paint is what lines the hall, through its wall bucket.</summary>
    private static void PaintEnclosures(
        string layoutJson, SketchLayout? layout,
        Dictionary<(string Layer, string Shape), TerrainTheme> shapeTheme,
        Dictionary<(string Layer, string Shape), string> shapeName, HashSet<(string Layer, string Shape)> madeOf,
        Dictionary<(string Layer, int X, int Z), (string Shape, int Image)> cellToShape)
    {
        if (!SketchLayout.Stack(layout).Any(layer => layer.Shapes.Any(Enclosure.Is))) return;
        foreach (var copies in SketchRasterizer.Enclosures(layoutJson).GroupBy(enclosure => enclosure.MadeLayer))
        {
            var drawn = copies.First();
            if (drawn.Shapes.FirstOrDefault(id => shapeTheme.ContainsKey((drawn.Layer, id))) is not { } owner) continue;
            shapeTheme[(drawn.MadeLayer, owner)] = shapeTheme[(drawn.Layer, owner)];
            shapeName[(drawn.MadeLayer, owner)] = shapeName[(drawn.Layer, owner)];
            if (madeOf.Contains((drawn.Layer, owner))) madeOf.Add((drawn.MadeLayer, owner));
            foreach (var (copy, image) in copies.Select((copy, image) => (copy, image)))
                foreach (var (x, z) in copy.Floor.Keys.Concat(copy.Fill).Concat(copy.Bedrock)
                             .Concat(copy.Entries.SelectMany(entry => entry.Passage.Keys)))
                    cellToShape.TryAdd((drawn.MadeLayer, x, z), (owner, image));
        }
    }

    /// <summary>What the build record calls the map default: the theme id the layout names, or
    /// <see cref="CellPaint.DefaultName"/> where it names none.</summary>
    public static string MapThemeName(SketchLayout? layout) =>
        layout?.MapTheme is { Length: > 0 } named ? named : CellPaint.DefaultName;

    /// <summary>What the build record calls the paint of a shape stating what it is made of.</summary>
    public static string MaterialName(string shapeId) => $"material:{shapeId}";

    /// <summary>A layout's paint rules as the painter reads them, in order, with each <c>near</c> resolved to the
    /// cells beside the modifier or the place of <paramref name="places"/> it names. A rule switched off, or one
    /// whose material will not read, is left out; a layout stating none answers null.</summary>
    public static IReadOnlyList<PaintRule>? RulesOf(SketchLayout? layout,
                                                    IReadOnlyDictionary<string, Geom.Relief.MaskArea>? places = null)
    {
        if (layout?.Paint is not { Count: > 0 } stated) return null;
        var rules = new List<PaintRule>();
        foreach (var rule in stated)
        {
            if (rule.Off || rule.Material is not { } json) continue;
            TerrainMaterial material;
            try { material = TerrainThemeJson.DeserializeMaterial(json.GetRawText()); }
            catch (System.Text.Json.JsonException) { continue; }
            rules.Add(new PaintRule(
                material, Math.Max(1, rule.Depth ?? 1),
                SlopeAbove: rule.Slope is { Length: > 0 } slope ? slope[0] : null,
                SlopeUpTo: rule.Slope is { Length: > 1 } upTo ? upTo[1] : null,
                YFrom: rule.Y is { Length: > 0 } from ? from[0] : null,
                YTo: rule.Y is { Length: > 1 } to ? to[1] : null,
                Noise: rule.Noise is { } noise ? new PaintNoise(Math.Max(1, noise.Cell), noise.Above, noise.Seed) : null,
                Cells: rule.Near is { } near
                    ? SketchRasterizer.NearCells(layout, near, places ?? new Dictionary<string, Geom.Relief.MaskArea>())
                    : null,
                Id: rule.Id));
        }
        return rules.Count == 0 ? null : rules;
    }

    /// <summary>PT7 — every paint rule whose <c>near</c> is held to nothing: it names a modifier the layout does not
    /// state, a place the map's places do not hold, both kinds or neither. Such a rule lays nothing.</summary>
    [Check(CheckStation.Document, Gate = "the paint", Order = 6)]
    public static IEnumerable<Finding> HeldToNothing(MapDocuments documents)
    {
        if (documents.LayoutJson is not { } layoutJson) yield break;
        SketchLayout? layout;
        try { layout = SketchLayout.Parse(layoutJson); }
        catch (System.Text.Json.JsonException) { yield break; }
        var modifiers = (layout?.Modifiers ?? []).Select(modifier => modifier.Id).ToHashSet(StringComparer.Ordinal);
        var places = PlaceAreas.Ids(documents.PlacesJson);
        var at = 0;
        foreach (var rule in layout?.Paint ?? [])
        {
            var field = $"paint[{at++}].near";
            if (rule.Near is not { } near) continue;
            var named = (near.Modifier, near.Place) switch
            {
                ({ } modifier, null) => modifiers.Contains(modifier) ? null : $"modifier '{modifier}'",
                (null, { } place) => places.Contains(place) ? null : $"place '{place}'",
                (null, null) => "no modifier and no place",
                _ => "a modifier and a place",
            };
            if (named is not null)
                yield return new Finding(TerrainThemeRules.HeldToNothing, $"paint rule '{rule.Id}' is held to {named}",
                    Severity.Complaint, Field: field, Subjects: [rule.Id]);
        }
    }

    /// <summary>SK23 — every themed shape whose theme cannot show itself on it, because the shape has no
    /// interior column and so is rim and wall the whole way. A theme decides which of its buckets a block
    /// takes from whether that block's column is an edge; a shape every one of whose columns touches the void
    /// is an edge under every <c>rimEdges</c> setting, so the surface and the fill are unreachable and the
    /// pattern the theme was chosen for cannot appear at any size.
    ///
    /// <para>Only where the theme's <b>rim is enabled</b>: with it off the top course falls to the surface
    /// (TP12) and the theme shows exactly as it was written, which is the honest way to paint thin ground.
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

        var footprint = new Dictionary<string, HashSet<(int X, int Z)>>();
        foreach (var segment in SketchRasterizer.RasterizeColumns(layout))
        {
            if (!footprint.TryGetValue(segment.Layer, out var cells))
                footprint[segment.Layer] = cells = [];
            cells.Add((segment.X, segment.Z));
        }

        var owned = new Dictionary<(string Layer, string Shape), List<(int X, int Z)>>();
        foreach (var ((layer, x, z), (shape, _)) in SketchRasterizer.ShapeThemeOwners(layoutJson))
        {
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
            if (cells.Any(cell => Interior(here, cell))) continue;
            var (x, z) = cells.OrderBy(c => c.X).ThenBy(c => c.Z).First();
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

    // Ground on all eight sides — the narrowest edge test there is (`rimEdges: void`), so a column failing it
    // is an edge under `drop` and `boundary` too and the answer holds whatever the theme asked for.
    private static bool Interior(HashSet<(int X, int Z)> footprint, (int X, int Z) cell)
    {
        for (var dx = -1; dx <= 1; dx++)
        for (var dz = -1; dz <= 1; dz++)
            if ((dx != 0 || dz != 0) && !footprint.Contains((cell.X + dx, cell.Z + dz))) return false;
        return true;
    }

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
    public static IReadOnlyDictionary<string, TerrainMaterial> BedsOf(SketchLayout? layout)
    {
        var beds = new Dictionary<string, TerrainMaterial>(StringComparer.Ordinal);
        foreach (var modifier in layout?.Modifiers ?? [])
            if (BedOf(modifier) is { } bed) beds[modifier.Id] = bed;
        return beds;
    }

    /// <summary>Every theme a layout carries, by the id it is registered under. What a gate reading the
    /// registry walks — the same deserialization the painter does, so a theme that will not parse as one is
    /// left out here exactly as it is dropped there.</summary>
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
