using PgmStudio.Measures;
using PgmStudio.Geom.Render;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Scan;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>Which colours a top-down reads by. <see cref="Category"/> — the default — sorts every column into
/// <see cref="RenderCategory"/> and paints the five-hue false-colour scheme; <see cref="Material"/> keeps the
/// old per-block <see cref="BlockPalette"/> reading, for the rarer question of exactly which material was
/// placed rather than what kind of thing is standing there. Legibility beats realism as the default
/// (<c>docs/tools/capabilities.md</c>'s renderer section); a caller checking a theme's actual paint reaches
/// for <see cref="Material"/> deliberately rather than getting it by default.</summary>
public enum TopDownColorMode { Category, Material }

/// <summary>Which slice of the map a top-down draws. <see cref="Combined"/> is the whole finished map, every
/// category at once — the view that already existed. The rest isolate one question at a time: a category
/// other than the one asked for reads as a flat, dim context tone rather than its own colour, so the requested
/// layer is the only thing that stands out. <see cref="Objectives"/> carries no block categories at all — its
/// terrain is uniformly the context tone, and only the <c>map.xml</c> overlay (goals, spawns, apply-rule
/// boxes) is drawn on top, because the question it answers is purely "where do the declared goals sit",
/// which the finished map's own colours only get in the way of.</summary>
public enum TopDownSubject { Combined, Ground, Structure, Prop, Schematic, Foliage, Objectives }

/// <summary>
/// A world's surface as a top-down PNG, one pixel a column, in category or material colours
/// shaded by the step to the northern neighbour.
/// </summary>
public static class TopDownRender
{
    /// <summary>How dark the deepest water gets — a shade of its own category hue rather than a switch to the
    /// bed's material, so every flooded column still reads as water at a glance and depth is legible as a
    /// second, subordinate reading on top of it.</summary>
    private const double DeepWaterKeep = 0.35;

    /// <summary>Depth in blocks at which water stops getting darker.</summary>
    private const int FullDepth = 12;

    /// <summary>A column whose category is not the one <see cref="TopDownSubject"/> asked for — present, but
    /// deliberately not the void colour, so "nothing recorded here" and "something recorded, just not this
    /// layer's question" stay two different findings. The isolated foliage layer's <b>point</b> mode reuses it
    /// as the backdrop every tree circle is drawn over, for the same reason: it is terrain, just not the thing
    /// being asked about.</summary>
    private const int ContextRgb = 0x2A2C33;

    /// <summary>A tree's own anchor, drawn over its crown circle so the trunk stays a single countable dot even
    /// where two crowns overlap. White reads against every category hue here, foliage's violet included.</summary>
    private const int TreeTrunkRgb = 0xF5F5F0;

    /// <summary>A column a prop claimed last, on the prop subject: the accent foliage reads in, since most props
    /// are grown.</summary>
    private const int PropRgb = RenderCategories.FoliageRgb;

    /// <summary>How strongly one crown circle tints the backdrop — soft enough that overlapping crowns build up
    /// visibly denser rather than flattening into one solid mass, which is the reading this mode exists to
    /// replace.</summary>
    private const double TreeCrownWeight = 0.55;

    private sealed record Column(int SurfaceY, RenderCategory Category, int BlockId, int BlockData, int WaterDepth,
                                 PieceId? Owner = null);

    /// <summary><paramref name="ClaimedColumns"/> is how many columns took their category from a recorded
    /// claim rather than from the material estimate — what tells a picture drawn over a record from one drawn
    /// beside a record that describes a course this read does not show.</summary>
    public sealed record Result(byte[] Pixels, int BlocksWide, int BlocksHigh, int ColumnCount,
        int LowestY, int HighestY, int OverlayCount, int TreePointCount = 0, int ClaimedColumns = 0);

    /// <summary>Reads a region directory, with its provenance file where it has one, and writes the picture.</summary>
    public static int Run(string regionDir, string outPng, IReadOnlyList<Overlay> overlays, int scale, int? yMax,
        TopDownColorMode colorMode = TopDownColorMode.Category, TopDownSubject subject = TopDownSubject.Combined,
        IReadOnlyList<(int X, int Z, double Radius)>? treePoints = null)
    {
        if (!Directory.Exists(regionDir)) { Console.Error.WriteLine($"no region dir: {regionDir}"); return 1; }
        var chunks = Directory.GetFiles(regionDir, "*.mca").SelectMany(AnvilRegion.ReadChunks).ToList();
        if (chunks.Count == 0) { Console.Error.WriteLine($"no chunks in {regionDir}"); return 1; }
        return Emit(chunks, outPng, overlays, scale, yMax, colorMode, subject, WorldProvenanceFile.TryRead(regionDir),
            Path.GetFileName(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(regionDir)) ?? regionDir),
            treePoints) is null ? 1 : 0;
    }

    /// <summary>A world in memory as PNG bytes with legend and scale, or null without a solid column.</summary>
    public static byte[]? Png(VoxelWorld world, IReadOnlyList<Overlay> overlays, int scale, int? yMax, string name,
        TopDownColorMode colorMode = TopDownColorMode.Category, TopDownSubject subject = TopDownSubject.Combined,
        WorldProvenance? provenance = null, IReadOnlyList<(int X, int Z, double Radius)>? treePoints = null)
        => Emit([.. AnvilRegion.FromWorld(world)], null, overlays, scale, yMax, colorMode, subject, provenance, name,
            treePoints);

    public static int Run(VoxelWorld world, string outPng, IReadOnlyList<Overlay> overlays, int scale, int? yMax, string name,
        TopDownColorMode colorMode = TopDownColorMode.Category, TopDownSubject subject = TopDownSubject.Combined,
        WorldProvenance? provenance = null, IReadOnlyList<(int X, int Z, double Radius)>? treePoints = null)
    {
        var chunks = AnvilRegion.FromWorld(world).ToList();
        if (chunks.Count == 0) { Console.Error.WriteLine("world has no chunks"); return 1; }
        return Emit(chunks, outPng, overlays, scale, yMax, colorMode, subject, provenance, name, treePoints) is null ? 1 : 0;
    }

    private static byte[]? Emit(List<AnvilRegion.Chunk> chunks, string? outPng, IReadOnlyList<Overlay> overlays, int scale, int? yMax,
        TopDownColorMode colorMode, TopDownSubject subject, WorldProvenance? provenance, string name,
        IReadOnlyList<(int X, int Z, double Radius)>? treePoints = null)
    {
        var result = Render(chunks, overlays, yMax, colorMode, subject, provenance, treePoints);
        if (result is null) { if (outPng is not null) Console.Error.WriteLine("no non-air columns"); return null; }

        // Whether the Ground/Structure split is a recorded fact or a material guess is the one thing a legend
        // swatch cannot say on its own, so it is baked into the picture itself rather than left to a
        // caption an image reader never sees — the same reason the legend exists at all.
        var provenanceState = colorMode != TopDownColorMode.Category ? null
            : provenance is null ? "STRUCTURE READING: MATERIAL ESTIMATE (NO RECORDED PROVENANCE)"
            : result.ClaimedColumns > 0 ? "STRUCTURE READING: RECORDED PROVENANCE"
            : "STRUCTURE READING: MATERIAL ESTIMATE (NO CLAIM DESCRIBES THIS CUT)";

        var scaled = Raster.Upscale(result.Pixels, result.BlocksWide, result.BlocksHigh, scale);
        var withLegend = Legend.AppendBelow(scaled, result.BlocksWide * scale, result.BlocksHigh * scale,
            LegendEntries(colorMode, subject, result.TreePointCount > 0), out var legendHeight,
            scaleLabel: $"SCALE: 1 BLOCK = {scale} PX - {result.BlocksWide} X {result.BlocksHigh} BLOCKS"
                       + (provenanceState is null ? "" : $"  -  {provenanceState}"));
        var png = PngWriter.Encode(result.BlocksWide * scale, legendHeight, withLegend);
        if (outPng is null) return png;
        File.WriteAllBytes(outPng, png);

        Console.WriteLine($"topdown {name} ({subject}/{colorMode}{(provenanceState is null ? "" : $", {provenanceState}")}): " +
            $"{result.ColumnCount} columns over {result.BlocksWide}x{result.BlocksHigh} blocks, " +
            $"surface y {result.LowestY}..{result.HighestY}");
        if (result.OverlayCount > 0) Console.WriteLine($"  overlay: {result.OverlayCount} box(es)");
        if (subject == TopDownSubject.Foliage)
            Console.WriteLine(result.TreePointCount > 0
                ? $"  {result.TreePointCount} tree(s), drawn as point + measured crown radius"
                : $"  no dressing document given — drawn as the leaf/log mass (no tree points to plot)");
        Console.WriteLine($"  wrote {outPng} ({result.BlocksWide * scale}x{legendHeight} px, {scale} px/block)");
        return png;
    }

    /// <summary>The legend a caller's picture actually carries — one entry per colour <see cref="Paint"/> can
    /// place under the given mode/layer, so a swatch on the image always has a name beside it.</summary>
    private static List<Legend.Entry> LegendEntries(TopDownColorMode colorMode, TopDownSubject subject, bool treePoints = false)
    {
        if (colorMode == TopDownColorMode.Material)
            return [new Legend.Entry("REAL MATERIAL COLOUR", ContextRgb), new Legend.Entry("VOID", RenderCategories.VoidRgb)];

        if (subject == TopDownSubject.Combined)
            return
            [
                new Legend.Entry("GROUND", RenderCategories.GroundRgb),
                new Legend.Entry("STRUCTURE", RenderCategories.StructureRgb),
                new Legend.Entry("SCHEMATIC", RenderCategories.SchematicRgb),
                new Legend.Entry("FOLIAGE", RenderCategories.FoliageRgb),
                new Legend.Entry("WATER", RenderCategories.WaterRgb),
                new Legend.Entry("VOID", RenderCategories.VoidRgb),
            ];

        if (subject == TopDownSubject.Objectives)
            return
            [
                new Legend.Entry("TERRAIN (CONTEXT)", ContextRgb),
                new Legend.Entry("GOAL/SPAWN - OWN TEAM COLOUR", 0xF5F5F0),
                new Legend.Entry("VOID", RenderCategories.VoidRgb),
            ];

        // The isolated foliage subject's point mode is a different picture from the other two isolated subjects —
        // a tree's crown circle and its trunk dot rather than a highlighted material — so it carries its own
        // pair of swatches instead of the one-category-plus-context shape the rest share.
        if (subject == TopDownSubject.Foliage && treePoints)
            return
            [
                new Legend.Entry("TREE CROWN (MEASURED RADIUS)", RenderCategories.HighlightOf(RenderCategory.Foliage)),
                new Legend.Entry("TREE TRUNK (ONE PER PROP)", TreeTrunkRgb),
                new Legend.Entry("OTHER (CONTEXT)", ContextRgb),
                new Legend.Entry("VOID", RenderCategories.VoidRgb),
            ];

        if (subject == TopDownSubject.Prop)
            return
            [
                new Legend.Entry("PROP", PropRgb),
                new Legend.Entry("OTHER (CONTEXT)", ContextRgb),
                new Legend.Entry("VOID", RenderCategories.VoidRgb),
            ];

        var wanted = subject switch
        {
            TopDownSubject.Ground => RenderCategory.Ground,
            TopDownSubject.Structure => RenderCategory.Structure,
            TopDownSubject.Schematic => RenderCategory.Schematic,
            TopDownSubject.Foliage => RenderCategory.Foliage,
            _ => RenderCategory.Ground,
        };
        return
        [
            new Legend.Entry(RenderCategories.NameOf(wanted).ToUpperInvariant(), RenderCategories.HighlightOf(wanted)),
            new Legend.Entry("OTHER (CONTEXT)", ContextRgb),
            new Legend.Entry("VOID", RenderCategories.VoidRgb),
        ];
    }

    /// <summary>The unscaled pixels alone, one a column, with no legend, or null without a solid column.</summary>
    public static Result? Render(IEnumerable<AnvilRegion.Chunk> chunks, IReadOnlyList<Overlay> overlays, int? yMax,
        TopDownColorMode colorMode = TopDownColorMode.Category, TopDownSubject subject = TopDownSubject.Combined,
        WorldProvenance? provenance = null, IReadOnlyList<(int X, int Z, double Radius)>? treePoints = null)
    {
        var (columns, claimed) = ReadColumns(chunks.ToList(), yMax, provenance);
        DropFloorMarkers(columns);
        if (columns.Count == 0) return null;

        var extent = ColumnRect.Around(columns.Keys);
        int minX = extent.MinX, maxX = extent.MaxX - 1, minZ = extent.MinZ, maxZ = extent.MaxZ - 1;
        int blocksWide = extent.Width, blocksHigh = extent.Depth;

        var heights = columns.Values.Select(column => column.SurfaceY).ToList();
        int lowest = heights.Min(), highest = heights.Max();

        var pointMode = subject == TopDownSubject.Foliage && treePoints is { Count: > 0 };
        var pixels = Paint(columns, minX, minZ, blocksWide, blocksHigh, lowest, highest, colorMode, subject, pointMode);
        if (pointMode) DrawTreePoints(pixels, blocksWide, blocksHigh, minX, minZ, treePoints!);

        foreach (var overlay in overlays) DrawBox(pixels, blocksWide, blocksHigh, minX, minZ, overlay);

        return new Result(pixels, blocksWide, blocksHigh, columns.Count, lowest, highest, overlays.Count,
            pointMode ? treePoints!.Count : 0, claimed);
    }

    /// <summary>Drop the columns whose whole content is a marker sheet lying on the world floor: a block that
    /// only ever stands on ground (<see cref="BlockRoles.StandsOnGround"/>) at or below
    /// <see cref="SurfaceExtractors.FloorMarkerMaxY"/>, with nothing under it. Such a column is a map's own
    /// bookkeeping rather than a piece of board, and the frame is derived from what is left — so the margin
    /// beside a narrow board stops being painted as void, and the surface span stops reaching down to the
    /// marker's own Y. A world that is nothing but markers keeps them, since a frame is better than no
    /// picture.</summary>
    private static void DropFloorMarkers(Dictionary<(int X, int Z), Column> columns)
    {
        var markers = columns
            .Where(entry => entry.Value.SurfaceY <= SurfaceExtractors.FloorMarkerMaxY
                            && BlockRoles.StandsOnGround(entry.Value.BlockId))
            .Select(entry => entry.Key).ToList();
        if (markers.Count == 0 || markers.Count == columns.Count) return;
        foreach (var cell in markers) columns.Remove(cell);
    }

    /// <summary>Plots every tree as its own circle — filled to its measured crown radius, softly enough that
    /// overlapping crowns read as denser cover rather than one fused blob — with a solid one-block trunk dot on
    /// top so a cluster stays countable even where the circles merge. Clipped to the frame rather than to the
    /// map's own bounds: a crown seated near the edge is allowed to draw the part of itself that is still in
    /// frame.</summary>
    private static void DrawTreePoints(byte[] pixels, int blocksWide, int blocksHigh, int minX, int minZ,
        IReadOnlyList<(int X, int Z, double Radius)> treePoints)
    {
        var crownRgb = RenderCategories.HighlightOf(RenderCategory.Foliage);
        foreach (var (treeX, treeZ, radius) in treePoints)
        {
            var reach = (int)Math.Ceiling(Math.Max(0, radius));
            var squared = radius * radius;
            for (var dz = -reach; dz <= reach; dz++)
            for (var dx = -reach; dx <= reach; dx++)
            {
                if (dx * dx + dz * dz > squared) continue;
                var col = treeX + dx - minX;
                var row = treeZ + dz - minZ;
                if (col < 0 || col >= blocksWide || row < 0 || row >= blocksHigh) continue;
                Raster.Over(pixels, blocksWide, col, row, crownRgb, TreeCrownWeight);
            }
        }

        // Trunks drawn after every crown, so a tree standing under a neighbour's overhang still shows its own
        // point rather than disappearing into the shared tint.
        foreach (var (treeX, treeZ, _) in treePoints)
        {
            var col = treeX - minX;
            var row = treeZ - minZ;
            if (col < 0 || col >= blocksWide || row < 0 || row >= blocksHigh) continue;
            Raster.Set(pixels, blocksWide, col, row, TreeTrunkRgb);
        }
    }

    private static (Dictionary<(int X, int Z), Column> Columns, int Claimed) ReadColumns(
        List<AnvilRegion.Chunk> chunks, int? yMax, WorldProvenance? provenance)
    {
        var over = provenance is null ? null : HeightDifference.Spans(provenance, blocks: 1);
        var topOnGround = provenance is null ? null : HeightDifference.TopOnGround(provenance);
        var surface = SurfaceExtractors.Surface(chunks, maxBuildHeight: yMax,
            ceilingAt: over is null ? null : (x, z) => over.TryGetValue((x, z), out var span) ? span.Floor - 1 : null).ToList();
        var byCell = new Dictionary<(int X, int Z), Column>(surface.Count);
        var claimed = 0;
        foreach (var block in surface)
        {
            var owner = topOnGround?.Invoke(block.WorldX, block.WorldZ)?.Piece;
            if (owner is not null) claimed++;
            byCell[(block.WorldX, block.WorldZ)] = new Column(block.WorldY,
                RenderCategories.Of(block.BlockId, owner), block.BlockId, block.BlockData, 0, owner);
        }

        // Only the water columns need the second, deeper read, so the bed lookup is built for those alone.
        var fluidCells = surface
            .Where(block => block.BlockId is Blocks.Water or Blocks.StationaryWater)
            .Select(block => ((block.WorldX, block.WorldZ), block.WorldY))
            .ToDictionary(entry => entry.Item1, entry => entry.WorldY);
        if (fluidCells.Count == 0) return (byCell, claimed);

        foreach (var (cell, bed, depth) in Beds(chunks, fluidCells))
            byCell[cell] = new Column(bed.Y, RenderCategory.Water, bed.BlockId, bed.BlockData, depth);
        return (byCell, claimed);
    }

    /// <summary>For each flooded column, the first non-liquid block under the water surface and how many
    /// blocks of water stand over it. A column that is liquid all the way down yields nothing and keeps the
    /// water's own colour.</summary>
    private static IEnumerable<((int X, int Z) Cell, (int Y, int BlockId, int BlockData) Bed, int Depth)> Beds(
        List<AnvilRegion.Chunk> chunks, Dictionary<(int X, int Z), int> waterTops)
    {
        foreach (var chunk in chunks)
        {
            var found = new Dictionary<(int X, int Z), (int Y, int BlockId, int BlockData)>();
            foreach (var block in AnvilRegion.Blocks(chunk))
            {
                var cell = (block.X, block.Z);
                if (!waterTops.TryGetValue(cell, out var top) || block.Y > top) continue;
                if (block.Id is 0 or Blocks.Water or Blocks.StationaryWater) continue;
                // Blocks arrive in no guaranteed vertical order, so keep the highest candidate seen.
                if (found.TryGetValue(cell, out var best) && best.Y >= block.Y) continue;
                found[cell] = (block.Y, block.Id, block.Data);
            }
            foreach (var (cell, bed) in found)
                yield return (cell, bed, waterTops[cell] - bed.Y);
        }
    }

    /// <summary>Category (or material) colours with north-facing relief and a light absolute-height term.
    /// <paramref name="pointMode"/> is the isolated foliage layer's point-and-radius reading (<see cref="
    /// DrawTreePoints"/> paints over the result after this returns): every column becomes the flat context
    /// backdrop regardless of its own category, because the leaf/log mass is exactly the reading this mode
    /// replaces — painting it underneath the circles would just be the old picture with dots added to it.</summary>
    private static byte[] Paint(Dictionary<(int X, int Z), Column> columns, int minX, int minZ,
                                int blocksWide, int blocksHigh, int lowest, int highest,
                                TopDownColorMode colorMode, TopDownSubject subject, bool pointMode = false)
    {
        var pixels = new byte[blocksWide * blocksHigh * 3];
        var span = Math.Max(1, highest - lowest);

        for (var row = 0; row < blocksHigh; row++)
            for (var col = 0; col < blocksWide; col++)
            {
                if (!columns.TryGetValue((minX + col, minZ + row), out var column))
                {
                    // Void: a flat near-black, so a hole in the world is obviously not terrain.
                    Raster.Set(pixels, blocksWide, col, row, RenderCategories.VoidRgb);
                    continue;
                }

                var keep = 1.0;
                if (columns.TryGetValue((minX + col, minZ + row - 1), out var north))
                {
                    var step = column.SurfaceY - north.SurfaceY;
                    // A tall step is an edge worth more contrast than a one-block lip, but the extra
                    // saturates quickly or a cliff face washes out to white.
                    keep = 1.0 + Math.Sign(step) * (0.16 + 0.05 * Math.Min(3, Math.Abs(step) - 1));
                }
                keep *= 0.88 + 0.24 * ((column.SurfaceY - lowest) / (double)span);

                var baseColor = pointMode ? ContextRgb : BaseColor(column, colorMode, subject);
                Raster.Set(pixels, blocksWide, col, row, Raster.Scale(baseColor, keep));
            }
        return pixels;
    }

    /// <summary>Water's colour darkened by how deep it stands, to <see cref="DeepWaterKeep"/> of itself at
    /// <see cref="FullDepth"/>.</summary>
    private static int Deepened(int waterRgb, int depth) =>
        Raster.Scale(waterRgb, 1 - (1 - DeepWaterKeep) * Math.Min(1.0, depth / (double)FullDepth));

    private static int BaseColor(Column column, TopDownColorMode colorMode, TopDownSubject subject)
    {
        // A flooded column is water in either reading: its bed is what the depth is measured to, not what is
        // seen from above.
        if (colorMode == TopDownColorMode.Material)
            return column.Category == RenderCategory.Water
                ? Deepened(BlockPalette.PackedRgb(Blocks.StationaryWater, 0), column.WaterDepth)
                : BlockPalette.PackedRgb(column.BlockId, column.BlockData);

        var categoryRgb = column.Category == RenderCategory.Water
            ? Deepened(RenderCategories.WaterRgb, column.WaterDepth)
            : RenderCategories.ColourOf(column.Category);

        return subject switch
        {
            TopDownSubject.Combined => categoryRgb,
            TopDownSubject.Objectives => ContextRgb,
            TopDownSubject.Ground => column.Category == RenderCategory.Ground ? RenderCategories.HighlightOf(RenderCategory.Ground) : ContextRgb,
            TopDownSubject.Structure => column.Category == RenderCategory.Structure ? RenderCategories.HighlightOf(RenderCategory.Structure) : ContextRgb,
            TopDownSubject.Prop => column.Owner is { } owner && Array.IndexOf(PieceKinds.Grown, owner.Kind) >= 0 ? PropRgb : ContextRgb,
            TopDownSubject.Schematic => column.Category == RenderCategory.Schematic ? RenderCategories.HighlightOf(RenderCategory.Schematic) : ContextRgb,
            TopDownSubject.Foliage => column.Category == RenderCategory.Foliage ? RenderCategories.HighlightOf(RenderCategory.Foliage) : ContextRgb,
            _ => categoryRgb,
        };
    }

    /// <summary>One box a map declares, drawn over the terrain in a colour of its own.</summary>
    public sealed record Overlay(BlockCuboid Box, int PackedRgb, bool Filled, string Label);

    /// <summary>An overlay box onto the pixel buffer — a filled tint keeps some of the terrain under it so
    /// the marker reads as a highlight rather than as a hole, an outline touches only its border cells.</summary>
    private static void DrawBox(byte[] pixels, int blocksWide, int blocksHigh, int minX, int minZ, Overlay overlay)
    {
        int left = overlay.Box.MinX - minX, right = overlay.Box.LastX - minX;
        int top = overlay.Box.MinZ - minZ, bottom = overlay.Box.LastZ - minZ;

        for (var row = Math.Max(0, top); row <= Math.Min(blocksHigh - 1, bottom); row++)
            for (var col = Math.Max(0, left); col <= Math.Min(blocksWide - 1, right); col++)
            {
                var onBorder = row == top || row == bottom || col == left || col == right;
                if (!overlay.Filled && !onBorder) continue;
                Raster.Over(pixels, blocksWide, col, row, overlay.PackedRgb, overlay.Filled ? (onBorder ? 0.85 : 0.55) : 0.9);
            }
    }
}
