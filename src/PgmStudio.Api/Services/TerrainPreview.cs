using PgmStudio.Build.Masks;
using System.Text.Json;
using PgmStudio.Data.Features;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;

namespace PgmStudio.Api.Services;

/// <summary>Draws a whole map as the export paints it.</summary>
public static class TerrainPreview
{
    /// <summary>A sketch's painted surface: the block every footprint cell shows from above, and the biome
    /// each of those columns carries. The two travel together because the colour a cell is drawn in is the
    /// block's <em>and</em> the biome's — grass, leaves and water are tinted by the ground they stand on, so a
    /// caller handed only the blocks would have to resolve the field a second time to draw them right.</summary>
    /// <param name="Cells">One entry per footprint cell, the block seen from directly above.</param>
    /// <param name="BiomeAt">The biome one column carries, by block coordinates.</param>
    /// <param name="Rules">The ground each paint rule takes on the surface seen from above.</param>
    public readonly record struct SketchPaint(
        IReadOnlyList<SurfaceCell> Cells, Func<int, int, byte> BiomeAt, IReadOnlyList<PaintRuleClaim> Rules);

    /// <summary>The terrain paint a sketch layout exports, one entry per footprint cell: the block seen from
    /// directly above, with its data value. The real export path produces it — rasterise the columns, build the
    /// terrain, classify it into <see cref="TerrainProfile"/> columns, then take each column's top block from
    /// the first block of <see cref="ThemeColumns.Of"/>, resolved through <see cref="TerrainThemeScope"/>'s per-cell theme
    /// and <see cref="TeamTerritory"/>'s ownership — so a cell carries the block the export actually places,
    /// patterns and team tints included. Empty when nothing is drawn. The caller shapes these into the
    /// block-pixel payload the canvas block overlays blit.
    /// <para>Only the tops are resolved, not the whole world: painting every block of every column and then
    /// reading one of them back was the bulk of this call. It is the same painter either way —
    /// <see cref="ThemeColumns.Of"/> is the single place a theme becomes blocks, and the full paint
    /// walks the sequence this stops after the first element of.</para></summary>
    public static SketchPaint SketchPaintCells(string layoutJson, MapIntent intent, string? placesJson = null)
    {
        var terrain = TerrainBuilder.Build(SketchRasterizer.RasterizeColumns(layoutJson));
        var surface = terrain.SurfaceTop;
        if (surface.Count == 0) return new SketchPaint([], (_, _) => Biome.Plains, []);

        var (fold, biome) = (DressingScope.SymmetryOf(layoutJson), BiomeScope.FieldOf(layoutJson));
        var paint = TerrainThemeScope.PaintOf(layoutJson, placesJson);
        var teamAt = TeamTerritory.DamageAt(surface.Keys, intent);
        var profile = new TerrainProfile(terrain.World, surface, sampleOf: fold.Canonical);

        // A top-down preview shows what a board looks like from above, so each cell resolves its theme on the
        // layer whose surface is the one being seen — the highest that reaches this cell's top.
        var topLayer = new Dictionary<Column, string>(surface.Count);
        foreach (var (layer, tops) in terrain.SurfaceByLayer)
            foreach (var (cell, top) in tops)
                if (surface.TryGetValue(cell, out var whole) && top == whole) topLayer[cell] = layer;

        var themes = new ThemeColumns(new MaskSurroundings(terrain.World, fold.Canonical), profile.Ground, teamAt);
        var decided = new Dictionary<Column, ColumnDecision>(TerrainPainter.Decide(
            profile, (x, z) => paint.At(topLayer.GetValueOrDefault((x, z), ""), x, z), themes, fold.Canonical, paint.Images));

        var painted = new Dictionary<Column, (int Id, int Data)>(surface.Count);
        var ground = new Dictionary<Column, RuledColumn>(surface.Count);
        foreach (var (cell, top) in surface)
        {
            if (decided.TryGetValue(cell, out var column) && !column.Column.Structure
                && themes.Of(cell, column).FirstOrDefault() is { Rule: not null } block && block.Y == top - 1)
            {
                painted[cell] = (block.Id, block.Data);
                ground[cell] = new RuledColumn(top - 1, !column.Column.Covered,
                    top < 2 ? default : CourseSet.Span(top - 1, top - 1),
                    TerrainThemeScope.IsMaterialName(column.Paint.Name) ? CourseSet.Span(top - 1, top - 1) : default,
                    column.Paint.Image, teamAt(cell.X, cell.Z));
            }
            else if (BlockRead.Top(terrain.World, cell.X, cell.Z, Math.Min(top, VoxelWorld.MaxHeight - 1)) is { } standing)
                painted[cell] = (standing.Id, standing.Data);
        }

        var ruled = new RuledGround(ground, new MaskSurroundings(terrain.World, fold.Canonical), paint.Images,
            new(() => new GroundEdge(Columns.Of(surface.Keys), fold.Canonical)));
        var laid = new List<(string Rule, Columns? Columns)>();
        var taken = new List<(string Rule, Columns? Columns)>();
        var biomes = new Dictionary<Column, byte>();
        foreach (var rule in paint.Rules)
        {
            var states = rule.Material is null ? taken : laid;
            if (rule.OnDryGround is not { } dry) { states.Add((rule.Id, null)); continue; }
            if (dry.Biome is { } field)
            {
                var columns = ruled.Taking(dry);
                foreach (var cell in columns) biomes[cell] = field.At(fold.Canonical(cell.X, cell.Z));
                if (dry.Material is null) taken.Add((rule.Id, Columns.Of(columns)));
            }
            if (dry.Material is null) continue;
            var blocks = ruled.Laid(dry).SelectMany(image => image).ToList();
            foreach (var block in blocks) painted[(block.X, block.Z)] = (block.Id, block.Data);
            laid.Add((rule.Id, Columns.Of(blocks.Select(block => new Column(block.X, block.Z)))));
        }
        var claims = PaintRuleClaims.Of(laid).Concat(PaintRuleClaims.Of(taken)).ToDictionary(claim => claim.Rule);
        return new SketchPaint([.. surface.Keys.Where(painted.ContainsKey).Select(cell => new SurfaceCell(cell.X, cell.Z, painted[cell].Id, painted[cell].Data))],
            (x, z) => biomes.TryGetValue((x, z), out var ruledBiome) ? ruledBiome : biome?.At(fold.Canonical(x, z)) ?? Biome.Plains,
            [.. paint.Rules.Where(rule => claims.ContainsKey(rule.Id)).Select(rule => claims[rule.Id] with { Paints = rule.Paints })]);
    }
}
