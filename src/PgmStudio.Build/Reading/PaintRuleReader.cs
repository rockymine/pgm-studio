using System.Text.Json.Nodes;
using PgmStudio.Build.Change;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Fields.Cells;
using PgmStudio.Fields.Grids;
using PgmStudio.Fields.Noise;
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
        var houses = layout is null ? [] : PaintRuleFields.Houses(layout);
        var halls = layout is null ? [] : PaintRuleFields.Halls(layout);
        var late = false;
        var sketch = new Lazy<SketchImages>(() => new SketchImages(layout));
        var ground = new Lazy<HashSet<Column>>(() => [.. SketchRasterizer.RasterizeColumns(sketch.Value).Select(segment => segment.Cell)]);
        foreach (var rule in layout?.Paint ?? [])
        {
            if (rule.Off) continue;
            late |= (rule.Masks ?? []).Any(mask => mask?.Of is { } named && (named == PieceKinds.House || houses.Contains(named)));
            if (rule.Material is null && rule.Biome is null) continue;
            TerrainMaterial? material;
            BiomeField? biome;
            try
            {
                material = rule.Material is { } json ? TerrainThemeJson.DeserializeMaterial(json.GetRawText()) : null;
                biome = rule.Biome is { } stated ? TerrainThemeJson.DeserializeBiome(stated.GetRawText()) : null;
            }
            catch (System.Text.Json.JsonException) { continue; }
            var (house, hall) = (PaintRuleFields.PaintedHouse(rule, houses), PaintRuleFields.PaintedHall(rule, halls));
            List<Mask> masks = [.. (rule.Masks ?? []).Select(MaskOf).OfType<Mask>()];
            if (rule.Outline is { Of: { Length: > 0 } id }) masks.Insert(0, new CellsMask(SketchTerraform.Near(AreasOf(layout!, sketch.Value, id, places), ground.Value, 0)));
            IReadOnlyList<PaintedArea> areas = rule.Outline is { Of: null or "" } outline ? sketch.Value.Of(outline) : [];
            if (rule.Outline is { Of: null or "" }) masks.Insert(0, new CellsMask(areas.SelectMany(area => area.Ground).ToHashSet()));
            rules.Add(new PaintRule(material, masks, rule.Id)
            {
                PatchFloor = rule.PatchFloor ?? 0, Late = late, House = house, Hall = hall, Biome = house is null && hall is null ? biome : null, Outlined = rule.Outline is not null, Areas = areas, KeepClear = rule.KeepClear,
                Paints = material is null && house is null && hall is null ? "biome" : PaintRuleFields.PaintsOf(rule, houses, halls),
                Label = material is not null && PaintLabels.All.Contains(rule.Label) ? rule.Label : null,
            });
        }
        return rules;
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
        return wrong.Count > 0 ? ([], wrong) : ([.. layout!.Paint![0].Masks!.Select(MaskOf).OfType<Mask>()], []);
    }

    /// <summary>The rules a house style states that are switched on, in order.</summary>
    /// <param name="paint">The style's rules, or null.</param>
    public static IReadOnlyList<PaintRule> OfStyle(IReadOnlyList<PaintRuleJson>? paint)
    {
        var rules = new List<PaintRule>();
        foreach (var rule in paint ?? [])
        {
            if (rule is null || rule.Off || rule.Material is not { } json || !StylePaintFields.OnItsHouse(rule)) continue;
            TerrainMaterial material;
            try { material = TerrainThemeJson.DeserializeMaterial(json.GetRawText()); }
            catch (System.Text.Json.JsonException) { continue; }
            rules.Add(new PaintRule(material, [.. (rule.Masks ?? []).Select(StyleMaskOf).OfType<Mask>()], rule.Id));
        }
        return rules;
    }

    private static Mask? StyleMaskOf(PaintMaskJson mask)
    {
        if (mask is not { Kind: MaskKinds.Blocks, Parts: { Count: > 0 } parts }) return MaskOf(mask);
        var types = (mask.Blocks?.Count ?? 0) + (mask.Groups?.Count ?? 0) > 0
            ? (BlockMask?)MaskOf(new PaintMaskJson { Kind = MaskKinds.Blocks, Blocks = mask.Blocks, Groups = mask.Groups })
            : null;
        return new PartMask(parts, types, mask.Not);
    }

    /// <summary>The blocks a name stands for, both still and flowing for water and lava.</summary>
    /// <returns>Empty where no block has the name.</returns>
    public static IReadOnlyList<(int Id, int? Data)> BlocksNamed(string? name) =>
        name?.Trim().ToLowerInvariant() is BlockGroups.Water or BlockGroups.Lava ? BlockGroups.Named(name.Trim().ToLowerInvariant())!.Blocks
        : name is not null && Blocks.Named(name) is { } block ? [(block.Id, Blocks.HasKinds(block.Id) && block.Data >= 0 ? block.Data : null)] : [];

    private static IReadOnlyList<MaskArea> AreasOf(SketchLayout layout, SketchImages sketch, string id, IReadOnlyDictionary<string, MaskArea>? places)
    {
        if (layout.Modifiers?.FirstOrDefault(entry => entry.Id == id) is not { } modifier)
            return places?.GetValueOrDefault(id) is { } place ? sketch.Of(place) : [];
        return ModifierReader.SpecOf(modifier, sketch.Of(modifier.Mask)) is { } spec ? [.. spec.Areas.Select(area => Modifiers.Followed(spec.Op, area))] : [];
    }

    /// <summary>One mask as stated, or null for a kind there is none of.</summary>
    public static Mask? MaskOf(PaintMaskJson mask)
    {
        var (seed, cellSize, scale, octaves, rise) = (mask.Seed ?? 1, Math.Max(1, mask.CellSize ?? 1), Math.Max(1, mask.Scale ?? 1), mask.Octaves ?? 2, mask.Rise ?? 0);
        FieldMask Noise(PatternNoise.NoiseShape shape) => new(new NoiseField(seed, scale, octaves, shape, rise).At, mask.From, mask.To);
        int? from = mask.From is { } least ? (int)Math.Ceiling(least) : null, to = mask.To is { } most ? (int)Math.Floor(most) : null;
        switch (mask.Kind)
        {
            case MaskKinds.Depth: return new DepthMask(from, to);
            case MaskKinds.Height: return new HeightMask(from, to);
            case MaskKinds.Slope: return new SlopeMask(from, to);
            case MaskKinds.Blocks:
                return new BlockMask([.. (mask.Blocks ?? []).SelectMany(BlocksNamed), .. (mask.Groups ?? []).SelectMany(group => BlockGroups.Named(group)?.Blocks ?? [])],
                    mask.Of, mask.Side ?? MaskSides.At, mask.Within ?? 1, mask.Not, mask.Parts);
            case MaskKinds.Cell: return new FieldMask(new CellField(seed, cellSize, mask.Jitter ?? 100, mask.Warp ?? 0, rise).At, mask.From, mask.To);
            case MaskKinds.Voronoi: return new FieldMask(new VoronoiField(seed, cellSize, rise).At, mask.From, mask.To);
            case MaskKinds.Checker: return new FieldMask(new CheckerField(cellSize).At, mask.From, mask.To);
            case MaskKinds.Stripes: return new FieldMask(new StripesField(cellSize, mask.Angle ?? 0).At, mask.From, mask.To);
            case MaskKinds.Noise: return Noise(PatternNoise.NoiseShape.Plain);
            case MaskKinds.Turbulence: return Noise(PatternNoise.NoiseShape.Billow);
            case MaskKinds.Electric: return Noise(PatternNoise.NoiseShape.Ridge);
            default: return null;
        }
    }
}
