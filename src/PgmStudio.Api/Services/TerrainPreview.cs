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

    /// <summary>The top block of every column as the export paints it, none where nothing is drawn.</summary>
    public static SketchPaint SketchPaintCells(string layoutJson, MapIntent intent, string? placesJson = null)
    {
        var history = SketchRasterizer.GroundHistory(layoutJson);
        var terrain = TerrainBuilder.Build(SketchRasterizer.RasterizeColumns(layoutJson), history: history);
        var surface = terrain.SurfaceTop;
        if (surface.Count == 0) return new SketchPaint([], (_, _) => Biome.Plains, []);

        var (fold, biome) = (DressingScope.SymmetryOf(layoutJson), BiomeScope.FieldOf(layoutJson));
        var paint = TerrainThemeScope.PaintOf(layoutJson, placesJson);
        var teamAt = TeamTerritory.DamageAt(surface.Keys, intent);
        var profile = new TerrainProfile(terrain.World, surface, sampleOf: fold.Canonical);

        // A top-down preview shows what a board looks like from above, so each cell resolves its theme on the
        // layer whose surface is the one being seen — the highest that reaches this cell's top.
        var counts = new ShapeCounts(terrain.Record, [.. history.SelectMany(move => move.Drawn)], paint.Images, fold.Canonical);
        var themes = new ThemeColumns(new MaskSurroundings(terrain.World, fold.Canonical, Record: terrain.Record), profile.Ground, teamAt, paint.Images, counts);
        var decided = new Dictionary<Column, ColumnDecision>(TerrainPainter.Decide(
            profile, (x, z) => paint.At(terrain.LayerAt((x, z), surface[(x, z)]) ?? "", x, z), themes, fold.Canonical, paint.Images));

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

        var ruled = new RuledGround(ground, new MaskSurroundings(terrain.World, fold.Canonical, Record: terrain.Record), paint.Images,
            new(() => terrain.EdgeByLayer(fold.Canonical)), counts);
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
                foreach (var cell in columns) biomes[cell] = field.At(ruled.SampleFor(dry, cell));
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
