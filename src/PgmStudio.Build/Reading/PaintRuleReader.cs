using PgmStudio.Build.Masks;
using System.Text.Json.Nodes;
using PgmStudio.Build.Change;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Reads the paint rules a layout states.</summary>
public static class PaintRuleReader
{
    /// <summary>The rules that are switched on, in order.</summary>
    /// <param name="layout">The layout, or null.</param>
    /// <param name="places">The map's places, whose outlines a rule may take.</param>
    public static IReadOnlyList<PaintRule> Of(SketchLayout? layout, IReadOnlyDictionary<string, MaskArea>? places = null)
    {
        var rules = new List<PaintRule>();
        var pieces = layout is null ? [] : PaintRuleFields.Pieces(layout);
        var halls = layout is null ? [] : PaintRuleFields.Halls(layout);
        var late = false;
        var sketch = new Lazy<SketchImages>(() => new SketchImages(layout));
        var ground = new Lazy<HashSet<Column>>(() => [.. SketchRasterizer.RasterizeColumns(sketch.Value).Select(segment => segment.Cell)]);
        foreach (var rule in layout?.Paint ?? [])
        {
            if (rule.Off) continue;
            var grows = PaintRuleFields.Grows(rule, pieces, halls);
            late |= !grows && (rule.Masks ?? []).Any(mask => mask?.Of is { } named && (named == PieceKinds.House || pieces.ContainsKey(named)));
            if (rule.Material is null && rule.Biome is null && rule.Recipe is null) continue;
            TerrainMaterial? material;
            BiomeField? biome;
            try
            {
                material = rule.Material is { } json ? TerrainThemeJson.DeserializeMaterial(json.GetRawText()) : null;
                biome = rule.Biome is { } stated ? TerrainThemeJson.DeserializeBiome(stated.GetRawText()) : null;
            }
            catch (System.Text.Json.JsonException) { continue; }
            var target = PaintRuleFields.TargetOf(rule, pieces, halls);
            if (material is null && target is not null) continue;
            var pattern = material is null && target is null && !grows ? PatternOf(rule) : null;
            List<Mask> masks = [.. MaskReader.MasksOf(rule.Masks, rule.Id)];
            if (rule.Outline is { Of: { Length: > 0 } id }) masks.Insert(0, new CellsMask(SketchTerraform.Near(AreasOf(layout!, sketch.Value, id, places), ground.Value, 0)));
            IReadOnlyList<PaintedArea> areas = rule.Outline is { Of: null or "" } outline ? sketch.Value.Of(outline) : [];
            if (rule.Outline is { Of: null or "" }) masks.Insert(0, new CellsMask(areas.SelectMany(area => area.Ground).ToHashSet()));
            rules.Add(new PaintRule(material, masks, rule.Id)
            {
                PatchFloor = rule.PatchFloor ?? 0, FromShape = rule.CountsFrom == CountsFrom.Shape, Pattern = pattern, Late = late, Target = target, Grows = grows, Biome = target is null && !grows ? biome : null, Outlined = rule.Outline is not null, Areas = areas,
                Paints = material is null && target is null && pattern is null ? "biome" : PaintRuleFields.PaintsOf(rule, pieces, halls),
                Label = (material is not null || pattern is not null) && !grows && PaintLabels.All.Contains(rule.Label) ? rule.Label : null,
            });
        }
        return rules;
    }

    /// <summary>The block list a rule lays into walls, or null where it states none that reads.</summary>
    internal static WallPattern? PatternOf(PaintRuleJson rule)
    {
        if (rule.Recipe is not { ValueKind: System.Text.Json.JsonValueKind.Object } stated) return null;
        BlocksRecipe? recipe;
        try { recipe = System.Text.Json.JsonSerializer.Deserialize<BlocksRecipe>(stated.GetRawText(), DressingJson.Options); }
        catch (System.Text.Json.JsonException) { return null; }
        var rows = recipe?.Blocks.ToList();
        if (rows is not { Count: > 0 } || rows.Any(row => row.Id == Blocks.Air)) return null;
        var pattern = new WallPattern(rows, 0);
        return pattern with { Every = rule.Every ?? pattern.Width, Cut = rule.Cut };
    }

    /// <summary>A list of masks asked on its own, checked as the masks of a paint rule are.</summary>
    /// <param name="masksJson">The list, as a rule states it.</param>
    /// <param name="layoutJson">The layout whose ids <c>of</c> names.</param>
    /// <returns>The masks, or what is wrong with them.</returns>
    public static (IReadOnlyList<Mask> Masks, IReadOnlyList<string> Wrong) Asked(string masksJson, string layoutJson)
    {
        SketchLayout? layout;
        try
        {
            if (JsonNode.Parse(masksJson) is not JsonArray list) return ([], ["`masks` is not a JSON list of masks"]);
            var root = JsonNode.Parse(layoutJson)!.AsObject();
            root["paint"] = new JsonArray(new JsonObject { ["id"] = "masks", ["masks"] = list, ["material"] = new JsonObject { ["kind"] = "solid", ["id"] = 1 } });
            layout = SketchLayout.Parse(root.ToJsonString());
        }
        catch (System.Text.Json.JsonException exception) { return ([], [$"`masks` will not read: {exception.Message}"]); }
        var wrong = FieldCheck.Of(PaintRuleFields.Rows, layout!).Select(finding => finding.Message).ToList();
        return wrong.Count > 0 ? ([], wrong) : ([.. MaskReader.MasksOf(layout!.Paint![0].Masks, layout.Paint[0].Id)], []);
    }

    /// <summary>The rules of a house's paint that are switched on, in order.</summary>
    public static IReadOnlyList<PaintRule> OfHouse(IReadOnlyList<PaintRuleJson>? paint, string house) =>
        Listed((paint ?? []).Where(rule => rule is null || HousePaintFields.OnItsHouse(rule)), rule => HousePaintFields.Named(rule, house).Masks);

    /// <summary>The rules of a standard piece's replacement that are switched on, in order.</summary>
    public static IReadOnlyList<PaintRule> OfForm(IReadOnlyList<PaintRuleJson> paint) => Listed(paint.Where(rule => rule is null || HousePaintFields.OnItsHouse(rule)), rule => rule.Masks);

    /// <summary>The rules of a theme that are switched on, in order.</summary>
    public static IReadOnlyList<PaintRule> OfTheme(TerrainTheme theme) => Listed(theme.Paint, rule => rule.Masks);

    /// <summary>A theme laid over the paint of its ground.</summary>
    public static ThemePaint PaintOf(TerrainTheme theme, ThemePaint ground) => new ThemePaint(OfTheme(theme)).Over(ground);

    private static List<PaintRule> Listed(IEnumerable<PaintRuleJson?> paint, Func<PaintRuleJson, List<MaskJson>?> masksOf)
    {
        var rules = new List<PaintRule>();
        foreach (var rule in paint)
        {
            if (rule is null || rule.Off || rule.Material is not { } json) continue;
            TerrainMaterial material;
            try { material = TerrainThemeJson.DeserializeMaterial(json.GetRawText()); }
            catch (System.Text.Json.JsonException) { continue; }
            rules.Add(new PaintRule(material, [.. MaskReader.MasksOf(masksOf(rule), rule.Id)], rule.Id) { FromShape = rule.CountsFrom == CountsFrom.Shape });
        }
        return rules;
    }

    private static IReadOnlyList<MaskArea> AreasOf(SketchLayout layout, SketchImages sketch, string id, IReadOnlyDictionary<string, MaskArea>? places)
    {
        if (layout.Modifiers?.FirstOrDefault(entry => entry.Id == id) is not { } modifier)
            return places?.GetValueOrDefault(id) is { } place ? sketch.Of(place) : [];
        return ModifierReader.SpecOf(modifier, sketch.Of(modifier.Mask)) is { } spec ? [.. spec.Areas.Select(area => Modifiers.Followed(spec.Op, area))] : [];
    }
}
