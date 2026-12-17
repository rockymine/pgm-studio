using PgmStudio.Build.Measures;
using PgmStudio.Geom;
using PgmStudio.Domain;
using PgmStudio.Geom.Render;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>The built structures standing on a world, found by material or by the claims a build recorded, and drawn over the terrain.</summary>
public static class StructureFinder
{
    /// <summary>How far one column's top may step from its neighbour's and still belong to the same
    /// structure — the same tolerance <c>--buildings</c> gives a roof pitch. Set low enough that a wall
    /// standing over a painted plaza breaks the flood; a caller reading a taller building can widen it.</summary>
    public const int DefaultMaximumStep = 4;

    /// <summary>What a structure's outline may be read through: nothing, and everything standing on the
    /// ground rather than being it.</summary>
    private static bool Skin(int id) => id == 0 || BlockRoles.SeenThrough(id);

    /// <summary>Natural ground: everything the terrain itself is made of, so a built column's own blocks and
    /// the liquids over them are stepped past to reach it.</summary>
    private static bool IsNaturalGround(int id) => BlockRoles.IsNaturalGround(id);

    public sealed record Structure(int MinX, int MaxX, int MinZ, int MaxZ, int Area, int RoofLow, int RoofHigh,
                                    int GroundAround, int GroundSpread, int BaseOffset, string Materials);

    /// <summary>An accent slot per finding, equal for findings that share a <see cref="StampId.Identity"/>. Slots are
    /// handed out in the identities' own sorted order rather than in discovery order, so the same board draws
    /// the same colours twice and a mirrored pair matches whichever half is found first. A finding with no
    /// identity at all — every one of them on a world with no provenance to read — keeps a slot of its own,
    /// because nothing there says which two findings are one thing.</summary>
    private static int[] AccentSlots(IReadOnlyList<(string Kind, string Unit)?> identities)
    {
        var order = identities.OfType<(string Kind, string Unit)>().Distinct()
                              .OrderBy(identity => identity.Kind, StringComparer.Ordinal)
                              .ThenBy(identity => identity.Unit, StringComparer.Ordinal)
                              .Select((identity, slot) => (identity, slot))
                              .ToDictionary(entry => entry.identity, entry => entry.slot);

        var slots = new int[identities.Count];
        var next = order.Count;
        for (var i = 0; i < identities.Count; i++)
            slots[i] = identities[i] is { } identity ? order[identity] : next++;
        return slots;
    }

    public sealed record Result(byte[] Pixels, int BlocksWide, int BlocksHigh, List<Structure> Structures);

    /// <summary>Reads a built region directory from disk. Picks up <see cref="WorldProvenanceFile"/>'s
    /// sidecar automatically when the region carries one; a region with none falls back to the step-tested
    /// material reading, exactly as a world carrying no record does.</summary>
    public static int Run(string regionDir, string outPng, int scale, int minimumArea, int maximumStep = DefaultMaximumStep)
    {
        if (!Directory.Exists(regionDir)) { Console.Error.WriteLine($"no region dir: {regionDir}"); return 1; }
        var mcas = Directory.GetFiles(regionDir, "*.mca");
        if (mcas.Length == 0) { Console.Error.WriteLine($"no region files in {regionDir}"); return 1; }
        return Emit(mcas.SelectMany(AnvilRegion.ReadChunks), outPng, scale, minimumArea, maximumStep,
            WorldProvenanceFile.TryRead(regionDir)) is null ? 1 : 0;
    }

    /// <summary>The finished structure census as bytes, for a caller that wants the image rather than a
    /// file. Null where the world decodes to no column.</summary>
    public static byte[]? Png(VoxelWorld world, int scale, int minimumArea,
        int maximumStep = DefaultMaximumStep, WorldProvenance? provenance = null)
        => Emit(AnvilRegion.FromWorld(world), null, scale, minimumArea, maximumStep, provenance);

    public static int Run(VoxelWorld world, string outPng, int scale, int minimumArea,
        int maximumStep = DefaultMaximumStep, WorldProvenance? provenance = null)
        => Emit(AnvilRegion.FromWorld(world), outPng, scale, minimumArea, maximumStep, provenance) is null ? 1 : 0;

    private static byte[]? Emit(IEnumerable<AnvilRegion.Chunk> chunks, string? outPng, int scale, int minimumArea,
        int maximumStep, WorldProvenance? provenance)
    {
        var result = Render(chunks, minimumArea, maximumStep, provenance);
        if (result is null) { if (outPng is not null) Console.Error.WriteLine("no columns decoded"); return null; }

        Report(result.Structures);
        var scaled = Raster.Upscale(result.Pixels, result.BlocksWide, result.BlocksHigh, scale);
        List<Legend.Entry> entries =
        [
            new("NATURAL GROUND (SHADED BY HEIGHT)", 0x5B5E66),
            new("STRUCTURE (ONE ACCENT PER IDENTITY - A MIRRORED PAIR SHARES ONE)", 0xFF7A1F),
            new("VOID", 0x0E0E12),
        ];
        // Whether "structure" was read off a recorded extent or off material + step is exactly the fact
        // capabilities.md's renderer section warns an image cannot carry by colour alone — so it goes
        // into the scale line every render already bakes onto the picture.
        var extentReading = provenance is not null ? "recorded provenance" : $"material + step (max {maximumStep})";
        var withLegend = Legend.AppendBelow(scaled, result.BlocksWide * scale, result.BlocksHigh * scale, entries,
            out var legendHeight,
            scaleLabel: $"SCALE: 1 BLOCK = {scale} PX - {result.BlocksWide} X {result.BlocksHigh} BLOCKS" +
                        $"  -  STRUCTURE EXTENT: {extentReading.ToUpperInvariant()}");
        var png = PngWriter.Encode(result.BlocksWide * scale, legendHeight, withLegend);
        if (outPng is null) return png;
        File.WriteAllBytes(outPng, png);
        Console.WriteLine($"  wrote {outPng} ({result.BlocksWide * scale}x{legendHeight} px, {scale} px/block), " +
            $"{result.Structures.Count} structure(s) over the terrain, extent: {extentReading}");
        return png;
    }

    /// <summary>The pure render: chunks in, findings + an RGB pixel buffer out. No file or console I/O.
    /// <paramref name="provenance"/> non-null makes a column's candidacy a recorded fact rather than a
    /// material + step guess (see the class remarks); <paramref name="maximumStep"/> is then unused.</summary>
    public static Result? Render(IEnumerable<AnvilRegion.Chunk> chunks, int minimumArea,
        int maximumStep = DefaultMaximumStep, WorldProvenance? provenance = null)
    {
        var topId = new Dictionary<(int X, int Z), int>();
        var topData = new Dictionary<(int X, int Z), int>();
        var topY = new Dictionary<(int X, int Z), int>();
        var baseY = new Dictionary<(int X, int Z), int>();
        var naturalY = new Dictionary<(int X, int Z), int>();
        foreach (var chunk in chunks) Scan(chunk, topId, topData, topY, baseY, naturalY);
        if (topY.Count == 0) return null;

        var topOnGround = provenance is null ? null : HeightDifference.TopOnGround(provenance);
        var builtCells = topOnGround is null
            ? new HashSet<(int X, int Z)>(topId.Where(entry => BlockRoles.IsBuilt(entry.Value)).Select(entry => entry.Key))
            : new HashSet<(int X, int Z)>(topId.Keys.Where(cell => topOnGround(cell.X, cell.Z)?.Built == true));
        var structures = new List<Structure>();
        var claimed = new Dictionary<(int X, int Z), int>();

        // Provenance answers "whose claim is this" directly, so the candidates are partitioned by owner
        // rather than flooded for adjacency; absent provenance, adjacency plus the step test is still the
        // only signal there is.
        var components = topOnGround is null
            ? Flood(builtCells, topY, maximumStep).Select(cells => (Owner: (StampId?)null, Cells: cells))
            : builtCells.GroupBy(cell => topOnGround(cell.X, cell.Z)?.Owner)
                .Select(group => (Owner: group.Key, Cells: (IReadOnlyList<(int X, int Z)>)[.. group]));

        // What each finding is, as opposed to which image of it this one is — the key the accent is chosen
        // by, so a structure and its mirror come out the same colour and a genuinely unpaired one stands out.
        var identityOf = new List<(string Kind, string Unit)?>();

        foreach (var (owner, component) in components)
        {
            if (component.Count < minimumArea) continue;

            var index = structures.Count;
            foreach (var cell in component) claimed[cell] = index;
            identityOf.Add(owner?.Identity);

            var roofs = component.Select(cell => topY[cell]).OrderBy(y => y).ToList();
            var bases = component.Select(cell => baseY[cell]).OrderBy(y => y).ToList();
            var ring = Ring(component).Where(naturalY.ContainsKey).Select(cell => naturalY[cell]).OrderBy(y => y).ToList();
            var materials = component.GroupBy(cell => BlockPalette.Name(topId[cell], topData[cell]))
                .OrderByDescending(group => group.Count()).Take(3)
                .Select(group => $"{group.Key} {group.Count() * 100 / component.Count}%");

            var groundLevel = ring.Count > 0 ? ring[ring.Count / 2] : roofs[0];
            // How uneven the ground it was placed on is, ignoring the tails so one boulder in the ring
            // does not read as a slope.
            var spread = ring.Count > 4 ? ring[(int)(ring.Count * 0.9)] - ring[(int)(ring.Count * 0.1)] : 0;

            var bounds = ColumnRect.Around(component.Select(cell => (cell.X, cell.Z)));
            structures.Add(new Structure(
                bounds.MinX, bounds.LastX, bounds.MinZ, bounds.LastZ,
                component.Count, roofs[0], roofs[^1],
                groundLevel, spread, bases[bases.Count / 2] - groundLevel, string.Join(", ", materials)));
        }

        var pixels = Draw(topY, naturalY, claimed, AccentSlots(identityOf), out var blocksWide, out var blocksHigh);
        return new Result(pixels, blocksWide, blocksHigh, structures);
    }

    private static void Scan(AnvilRegion.Chunk chunk, Dictionary<(int X, int Z), int> topId,
                             Dictionary<(int X, int Z), int> topData, Dictionary<(int X, int Z), int> topY,
                             Dictionary<(int X, int Z), int> baseY, Dictionary<(int X, int Z), int> naturalY)
    {
        var ids = new ushort[256 * 256];
        var data = new byte[256 * 256];
        foreach (var section in AnvilRegion.Sections(chunk))
        {
            var yStart = section.SectionY * 16;
            if (yStart is < 0 or >= 256) continue;
            Array.Copy(section.Ids, 0, ids, yStart * 256, 4096);
            Array.Copy(section.Data, 0, data, yStart * 256, 4096);
        }

        for (var lz = 0; lz < 16; lz++)
            for (var lx = 0; lx < 16; lx++)
            {
                var col = (lz << 4) | lx;
                var cell = (chunk.ChunkX * 16 + lx, chunk.ChunkZ * 16 + lz);
                var haveTop = false;
                for (var y = 255; y >= 0; y--)
                {
                    var id = ids[(y << 8) | col];
                    if (Skin(id)) continue;
                    if (!haveTop)
                    {
                        topId[cell] = id;
                        topData[cell] = data[(y << 8) | col];
                        topY[cell] = y;
                        // The base is where the unbroken run of built blocks under the top ends, which is
                        // the level the structure was actually seated at.
                        baseY[cell] = y;
                        for (var below = y; below >= 0 && (BlockRoles.IsBuilt(ids[(below << 8) | col]) || Skin(ids[(below << 8) | col])); below--)
                            baseY[cell] = below;
                        haveTop = true;
                    }
                    if (!IsNaturalGround(id)) continue;
                    naturalY[cell] = y;
                    break;
                }
            }
    }

    /// <summary>Every connected component of built columns, material-and-step read: no provenance to name
    /// which stamp a column belongs to, so adjacency is the only signal there is.</summary>
    private static IEnumerable<IReadOnlyList<(int X, int Z)>> Flood(
        HashSet<(int X, int Z)> builtCells, Dictionary<(int X, int Z), int> topY, int maximumStep)
    {
        var pending = new HashSet<(int X, int Z)>(builtCells);
        while (pending.Count > 0)
        {
            var seed = pending.First();
            yield return FloodOne(seed, pending, topY, maximumStep);
        }
    }

    /// <summary>One connected component of built columns, 8-neighbour so a diagonal corner still joins — but
    /// only across a step of <paramref name="maximumStep"/> or less, so a wall standing over a painted plaza
    /// of the same material breaks the flood instead of fusing the building to the ground it grows from.</summary>
    private static List<(int X, int Z)> FloodOne((int X, int Z) seed, HashSet<(int X, int Z)> pending,
                                                  Dictionary<(int X, int Z), int> topY, int maximumStep)
    {
        var component = new List<(int X, int Z)>();
        var queue = new Queue<(int X, int Z)>([seed]);
        pending.Remove(seed);
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            component.Add(cell);
            for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    var next = (cell.X + dx, cell.Z + dz);
                    if (!pending.Contains(next)) continue;
                    if (Math.Abs(topY[next] - topY[cell]) > maximumStep) continue;
                    pending.Remove(next);
                    queue.Enqueue(next);
                }
        }
        return component;
    }

    /// <summary>Columns just outside a component — the ground it stands on, which its own roof hides. Sampled
    /// through <c>naturalY</c> rather than filtered by material, so a component still finds real ground when
    /// the whole map, floor included, wears one paint.</summary>
    private static HashSet<(int X, int Z)> Ring(IReadOnlyList<(int X, int Z)> component)
    {
        var inside = new HashSet<(int X, int Z)>(component);
        var ring = new HashSet<(int X, int Z)>();
        foreach (var cell in component)
            for (var dz = -3; dz <= 3; dz++)
                for (var dx = -3; dx <= 3; dx++)
                {
                    var next = (cell.X + dx, cell.Z + dz);
                    if (!inside.Contains(next)) ring.Add(next);
                }
        return ring;
    }

    private static void Report(List<Structure> structures)
    {
        Console.WriteLine($"{structures.Count} built structure(s) of the minimum size\n");
        Console.WriteLine($"{"x range",-14} {"z range",-14} {"area",6} {"roof y",10} {"ground",7} {"tall",5} {"rough",6} {"seat",5}  materials");
        foreach (var structure in structures.OrderByDescending(structure => structure.Area))
            Console.WriteLine($"{$"{structure.MinX}..{structure.MaxX}",-14} {$"{structure.MinZ}..{structure.MaxZ}",-14} " +
                $"{structure.Area,6} {$"{structure.RoofLow}..{structure.RoofHigh}",10} {structure.GroundAround,7} " +
                $"{structure.RoofHigh - structure.GroundAround,5} {structure.GroundSpread,6} {structure.BaseOffset,5:+0;-0;0}  {structure.Materials}");

        var tall = structures.Where(structure => structure.RoofHigh - structure.GroundAround >= 3).ToList();
        Console.WriteLine($"\n{tall.Count} stand 3+ blocks over the ground around them; " +
            $"{structures.Count - tall.Count} are flat — paths, floors, plazas.");

        // "rough" is how uneven the ground around a structure is; "seat" is where its lowest built block
        // sits against that ground — 0 is flush, positive floats above it, negative is dug in. A structure
        // dropped onto terrain nobody levelled shows up as rough ground with a non-zero seat.
        if (tall.Count == 0) return;
        var perched = tall.Where(structure => structure.GroundSpread >= 3 && structure.BaseOffset > 0).ToList();
        var levelled = tall.Count(structure => structure.GroundSpread <= 1);
        Console.WriteLine($"of those {tall.Count}: {levelled} sit on ground levelled to within 1 block, " +
            $"{perched.Count} stand on ground uneven by 3+ with their base above it");
        foreach (var structure in perched.OrderByDescending(structure => structure.GroundSpread).Take(8))
            Console.WriteLine($"    x {structure.MinX}..{structure.MaxX} z {structure.MinZ}..{structure.MaxZ}: " +
                $"ground uneven by {structure.GroundSpread}, base {structure.BaseOffset:+0;-0;0} over it");
    }

    /// <summary>Findings over a desaturated height profile: a structure's placement only means something
    /// against the terrain it was placed on.</summary>
    private static byte[] Draw(Dictionary<(int X, int Z), int> topY, Dictionary<(int X, int Z), int> naturalY,
                               Dictionary<(int X, int Z), int> claimed, int[] accentSlots,
                               out int blocksWide, out int blocksHigh)
    {
        var extent = ColumnRect.Around(topY.Keys);
        int minX = extent.MinX, maxX = extent.MaxX - 1, minZ = extent.MinZ, maxZ = extent.MaxZ - 1;
        blocksWide = extent.Width; blocksHigh = extent.Depth;

        var terrain = naturalY.Values.ToList();
        int lowest = terrain.Count > 0 ? terrain.Min() : 0, highest = terrain.Count > 0 ? terrain.Max() : 0;
        var span = Math.Max(1, highest - lowest);

        // One accent per identity rather than per finding, so a structure and its mirror image come out the
        // same colour and an unpaired one is the thing that stands out — which is the single question these
        // pictures are looked at to answer on a mirrored board.
        int[] accents = [0xFF7A1F, 0x35D6C4, 0xFFD400, 0xFF4FA3, 0x7CFF4F, 0x9B7BFF];

        var pixels = new byte[blocksWide * blocksHigh * 3];
        for (var row = 0; row < blocksHigh; row++)
            for (var col = 0; col < blocksWide; col++)
            {
                var cell = (minX + col, minZ + row);
                if (!naturalY.TryGetValue(cell, out var ground)) { Raster.Set(pixels, blocksWide, col, row, 0x0E0E12); continue; }
                var shade = Raster.Lerp(0x23252B, 0x8E9199, (ground - lowest) / (double)span);
                Raster.Set(pixels, blocksWide, col, row, shade);

                if (!claimed.TryGetValue(cell, out var index)) continue;
                var onEdge = Enumerable.Range(0, 4)
                    .Select(side => (cell.Item1 + (side == 0 ? 1 : side == 1 ? -1 : 0), cell.Item2 + (side == 2 ? 1 : side == 3 ? -1 : 0)))
                    .Any(neighbour => !claimed.TryGetValue(neighbour, out var other) || other != index);
                Raster.Over(pixels, blocksWide, col, row, accents[accentSlots[index] % accents.Length], onEdge ? 1.0 : 0.62);
            }
        return pixels;
    }
}
