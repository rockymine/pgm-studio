using System.Text.Json;
using System.Text.Json.Nodes;
using LinqToDB;
using LinqToDB.Data;
using Parquet.Serialization;
using PgmStudio.Analysis.Footprint;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Domain;
using PgmStudio.Minecraft;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Suggest;
using PgmStudio.Analysis.Suggest;

namespace PgmStudio.Data.Features;

/// <summary>
/// Scans a Minecraft Anvil world (<c>region/*.mca</c>) with <see cref="FeatureExtractors"/> and
/// writes the resulting feature rows for a map — the world-import half of the pipeline (the xml
/// half is the importer / map editors). Replaces any existing feature rows for the map.
/// </summary>
public sealed class WorldFeatureWriter(PgmDb db, MapArtifactStore artifacts)
{
    /// <summary>The map_config keys a finished sketch's scan records its source under: the layout's revision and
    /// the intent's, since the intent's rooms hold ground too.</summary>
    public const string SketchScanRevision = "layout_revision";
    public const string SketchScanIntentRevision = "intent_revision";

    /// <summary>The documents a finished sketch's scan was rasterized from, by revision: the stored layout and the
    /// intent whose rooms are projected onto it (0 where the map holds none).</summary>
    public readonly record struct ScanSource(long Layout, long Intent);

    public readonly record struct Counts(int WoolBlocks, int ResourceBlocks, int ChestItems, int SpawnerBlocks, int Segments, int Islands, int MonumentCandidates, int CoreCandidates, int DestroyableCandidates, int FlagCandidates);

    /// <summary>One surface-scan row (layer.parquet schema).</summary>
    private sealed class LayerRow
    {
        [System.Text.Json.Serialization.JsonPropertyName("world_x")] public int WorldX { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("world_z")] public int WorldZ { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("world_y")] public int WorldY { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("block_id")] public int BlockId { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("block_data")] public int BlockData { get; set; }
    }

    /// <inheritdoc cref="WriteAsync(long, string, PhantomErasure, CancellationToken)"/>
    public Task<Counts> WriteAsync(long mapId, string regionDir, CancellationToken ct = default) =>
        WriteAsync(mapId, regionDir, PhantomErasure.None, ct);

    /// <summary>Read every <c>.mca</c> in <paramref name="regionDir"/> and write its features for
    /// <paramref name="mapId"/>.</summary>
    /// <param name="erased">What the map deletes before play (<see cref="PhantomErasure"/>), so island
    /// detection subtracts it rather than reading it as ground. Only a map that already has an XML can state
    /// this; a freshly imported world has none, and passes <see cref="PhantomErasure.None"/>.</param>
    public async Task<Counts> WriteAsync(long mapId, string regionDir, PhantomErasure erased, CancellationToken ct = default)
    {
        // Materialise once — the region files are re-enumerated by each extractor. Read before the write
        // opens, so the scan itself is not holding a transaction while it walks the world.
        var chunks = Directory.GetFiles(regionDir, "*.mca").SelectMany(AnvilRegion.ReadChunks).ToList();

        var wool = FeatureExtractors.Wools(chunks)
            .Select(w => new WoolBlockRow { MapId = mapId, WorldX = w.WorldX, WorldZ = w.WorldZ, WorldY = w.WorldY, Color = w.Color }).ToList();
        var res = FeatureExtractors.Resources(chunks)
            .Select(r => new ResourceBlockRow { MapId = mapId, WorldX = r.WorldX, WorldZ = r.WorldZ, WorldY = r.WorldY, ResourceType = r.ResourceType }).ToList();
        var chests = FeatureExtractors.Chests(chunks)
            .Select(c => new ChestItemRow { MapId = mapId, WorldX = c.WorldX, WorldZ = c.WorldZ, WorldY = c.WorldY, ChestType = c.ChestType, Slot = c.Slot, ItemId = c.ItemId, ItemDamage = c.ItemDamage, Count = c.Count }).ToList();
        var spawners = FeatureExtractors.Spawners(chunks)
            .Select(s => new SpawnerBlockRow
            {
                MapId = mapId, WorldX = s.WorldX, WorldZ = s.WorldZ, WorldY = s.WorldY,
                EntityId = s.EntityId, SpawnsWool = s.SpawnsWool, SpawnItemId = s.SpawnItemId,
                SpawnItemDamage = s.SpawnItemDamage, SpawnCount = s.SpawnCount, SpawnRange = s.SpawnRange,
                MinSpawnDelay = s.MinSpawnDelay, MaxSpawnDelay = s.MaxSpawnDelay,
                RequiredPlayerRange = s.RequiredPlayerRange, MaxNearbyEntities = s.MaxNearbyEntities,
            }).ToList();
        var segs = FeatureExtractors.Segments(chunks)
            .Select(s => new SegmentRow { MapId = mapId, WorldX = s.WorldX, WorldZ = s.WorldZ, WorldYStart = s.WorldYStart, WorldYEnd = s.WorldYEnd }).ToList();
        var marks = FeatureExtractors.FloorMarks(chunks)
            .Select(m => new FloorMarkRow { MapId = mapId, WorldX = m.WorldX, WorldZ = m.WorldZ, BlockId = m.BlockId }).ToList();
        var doors = FeatureExtractors.DoorRuns(chunks)
            .Select(d => new DoorRunRow { MapId = mapId, WorldX = d.WorldX, WorldZ = d.WorldZ, WorldYStart = d.WorldYStart, WorldYEnd = d.WorldYEnd }).ToList();
        var lifts = FeatureExtractors.LiftRuns(chunks)
            .Select(l => new LiftRunRow { MapId = mapId, WorldX = l.WorldX, WorldZ = l.WorldZ, WorldYStart = l.WorldYStart, WorldYEnd = l.WorldYEnd }).ToList();

        // The world, read once, for both suggesters. Decoding is the world package's and what a monument or
        // a core is is a derivation, so the read happens here — at the one caller that has both — and each
        // suggester is handed the reading rather than the chunks.
        var box = WorldBox(chunks);
        var read = WorldReader.Read(chunks, box);

        // Gather monument candidates over the whole world (F9) so the authoring tier can Score
        // suggestions without re-reading the .mca — idempotent delete-then-insert, like the features.
        var monuments = MonumentSuggester.Gather(read, box);

        // Cores are gathered in the same pass and for the same reason: the signature needs block materials,
        // which nothing persisted afterwards carries.
        var byId = read.Blocks.ToDictionary(cell => cell.Key, cell => cell.Value.Id);
        var cores = CoreSuggester.Gather(byId);

        // Destroyables ride the same reading. Their signature is not local — a mass of ender stone is a goal
        // only relative to what surrounds it — so the gather needs the world rather than the structure, which
        // is the one thing this pass has and nothing after it does.
        var destroyables = DestroyableSuggester.Gather(byId);

        // Banners in the same pass: a flag loads only where one stands, so each is a place a flag could be.
        var banners = FeatureExtractors.Banners(chunks).ToList();

        // The whole replacement is one write. It drops six tables before it fills five of them, so a fault
        // between the two halves leaves a map whose features are gone and whose new ones are half there —
        // and a half-written scan reads exactly like a world that has less in it.
        int monCount = 0, coreCount = 0, destroyableCount = 0, flagCount = 0, islands = 0;
        await db.InOneWriteAsync(async () =>
        {
            await DeleteAsync(mapId, ct);

            if (wool.Count > 0) await db.BulkCopyAsync(wool, ct);
            if (res.Count > 0) await db.BulkCopyAsync(res, ct);
            if (chests.Count > 0) await db.BulkCopyAsync(chests, ct);
            if (spawners.Count > 0) await db.BulkCopyAsync(spawners, ct);
            if (segs.Count > 0) await db.BulkCopyAsync(segs, ct);
            if (marks.Count > 0) await db.BulkCopyAsync(marks, ct);
            if (doors.Count > 0) await db.BulkCopyAsync(doors, ct);
            if (lifts.Count > 0) await db.BulkCopyAsync(lifts, ct);

            monCount = await MonumentCandidateStore.WriteAsync(db, mapId, monuments, ct);
            coreCount = await CoreCandidateStore.WriteAsync(db, mapId, cores, ct);
            destroyableCount = await DestroyableCandidateStore.WriteAsync(db, mapId, destroyables, ct);
            flagCount = await FlagCandidateStore.WriteAsync(db, mapId, banners, ct);
            islands = await WriteArtifactsAsync(mapId, chunks, erased, ct);
            await StoreArtifactAsync(mapId, ArtifactKind.WorldBlocksJson,
                JsonSerializer.SerializeToUtf8Bytes(byId.Values.Distinct().Order().ToArray()), ct);
        }, ct);

        return new Counts(wool.Count, res.Count, chests.Count, spawners.Count, segs.Count, islands, monCount, coreCount,
            destroyableCount, flagCount);
    }

    /// <summary>
    /// Persist the geometry artifacts for a <b>finished sketch</b> (docs/tools/sketch.md, Finish):
    /// the rasterized cells become a synthetic surface layer (stone at Y=0) → layer.parquet, the supplied
    /// islands → islands.json, one single-block segment per column → segment, plus the default
    /// map_config. The sketched map then has the same geometry shape an imported world does, so it flows
    /// into the Configure wizard. Replaces any prior features for the map.
    ///
    /// <para>The config records <paramref name="source"/>, the layout and intent revisions the cells were
    /// rasterized from, so a reader can tell a scan either document has since moved past.</para>
    /// </summary>
    public async Task WriteSketchAsync(long mapId, IReadOnlyCollection<ColumnSegment> cells,
        IReadOnlyList<IslandDetector.Island> islands, ScanSource source, CancellationToken ct = default)
    {
        // Surface layer = one row per (x,z) at its highest top (stacked layers can repeat a column); the
        // per-segment spans (possibly several per column, e.g. ground + a sky bridge) live in segment.
        var layerRows = cells.GroupBy(c => (c.X, c.Z))
            .Select(g => new LayerRow { WorldX = g.Key.X, WorldZ = g.Key.Z, WorldY = g.Max(c => c.YTop), BlockId = 1, BlockData = 0 }).ToList();
        byte[] layerBytes;
        using (var ms = new MemoryStream())
        {
            if (layerRows.Count > 0) await ParquetSerializer.SerializeAsync(layerRows, ms, cancellationToken: ct);
            layerBytes = ms.ToArray();
        }

        var segs = cells.Select(c => new SegmentRow { MapId = mapId, WorldX = c.X, WorldZ = c.Z, WorldYStart = c.YFloor, WorldYEnd = c.YTop }).ToList();

        // What the author set on the configuration — the islands excluded, the blocks — is theirs and is
        // carried; the fields a scan measures are written fresh.
        var config = await artifacts.LoadAsync(mapId, ArtifactKind.MapConfigJson, ct) is { } stored
                     && JsonNode.Parse(stored) is JsonObject previous
            ? previous
            : new JsonObject { ["exclude_islands"] = new JsonArray(), ["exclude_blocks"] = new JsonArray() };
        config["scan_read"] = "surface";
        config["scan_read_confirmed"] = true;
        config["bounding_box"] = SurfaceBbox(cells.Select(c => (c.X, c.Z)));
        config[SketchScanRevision] = source.Layout;
        config[SketchScanIntentRevision] = source.Intent;

        // One write, for the reason the scan above is one: the three artifacts and the segment rows are the
        // finished board, and a map holding some of them is a map whose geometry disagrees with itself.
        await db.InOneWriteAsync(async () =>
        {
            await DeleteAsync(mapId, ct);
            if (segs.Count > 0) await db.BulkCopyAsync(segs, ct);

            await StoreArtifactAsync(mapId, ArtifactKind.SurfaceParquet, layerBytes, ct);
            await StoreArtifactAsync(mapId, ArtifactKind.IslandsJson,
                System.Text.Encoding.UTF8.GetBytes(IslandDetector.SerializeJson(islands)), ct);
            await StoreArtifactAsync(mapId, ArtifactKind.MapConfigJson,
                System.Text.Encoding.UTF8.GetBytes(config.ToJsonString()), ct);
        }, ct);
    }

    /// <summary>The whole-world scan box for the monument gather (full chunk extent × full height).</summary>
    private static BlockCuboid WorldBox(IReadOnlyList<AnvilRegion.Chunk> chunks)
    {
        if (chunks.Count == 0) return BlockCuboid.FromLast(0, 0, 0, 0, 0, 0);
        int minX = chunks.Min(c => c.ChunkX) * 16, maxX = chunks.Max(c => c.ChunkX) * 16 + 15;
        int minZ = chunks.Min(c => c.ChunkZ) * 16, maxZ = chunks.Max(c => c.ChunkZ) * 16 + 15;
        return BlockCuboid.FromLast(minX, 0, minZ, maxX, 255, maxZ);
    }

    /// <summary>Persist the world-derived artifacts: the <b>Surface</b> layer → layer.parquet (the visual
    /// top-down render), island detection on the <b>cleaned Base</b> (height-aware, with a deferred
    /// y0/bedrock fallback for degenerate reads) → islands.json, and the initial map_config.json. Returns the
    /// island count. (Symmetry is derived from islands.json on demand by the symmetry endpoint.)</summary>
    private async Task<int> WriteArtifactsAsync(long mapId, IReadOnlyList<AnvilRegion.Chunk> chunks,
                                                PhantomErasure erased, CancellationToken ct)
    {
        var surface = SurfaceExtractors.Surface(chunks).ToList();

        // Detection runs on the cleaned base, not the surface (decorated terrain makes the surface noisy).
        // Stair-aware: each column carries every standable surface, so a walkable structure stays attached
        // to the terrace it climbs from. Fallback layers are lazy — only scanned on a degenerate read.
        static (int X, int Z, int Y) Cell(SurfaceBlock b) => (b.WorldX, b.WorldZ, b.WorldY);
        var columns = SurfaceExtractors.CleanColumns(chunks, erased)
            .Select(c => (c.WorldX, c.WorldZ, c.BaseY, c.Surfaces)).ToList();
        var fallbacks = new[] { SurfaceExtractors.Y0(chunks).Select(Cell), SurfaceExtractors.Bedrock(chunks).Select(Cell) };
        var islands = IslandDetector.DetectCleanedStairAware(columns, fallbacks);

        var layerRows = surface
            .Select(s => new LayerRow { WorldX = s.WorldX, WorldZ = s.WorldZ, WorldY = s.WorldY, BlockId = s.BlockId, BlockData = s.BlockData })
            .ToList();
        byte[] layerBytes;
        using (var ms = new MemoryStream())
        {
            if (layerRows.Count > 0) await ParquetSerializer.SerializeAsync(layerRows, ms, cancellationToken: ct);
            layerBytes = ms.ToArray();
        }

        var config = new JsonObject
        {
            ["exclude_islands"] = new JsonArray(),
            ["exclude_blocks"] = new JsonArray(),
            ["scan_read"] = "cleanbase",
            ["scan_read_confirmed"] = false,
            ["bounding_box"] = SurfaceBbox(surface.Select(s => (s.WorldX, s.WorldZ))),
        };

        await StoreArtifactAsync(mapId, ArtifactKind.SurfaceParquet, layerBytes, ct);
        await StoreArtifactAsync(mapId, ArtifactKind.IslandsJson,
            System.Text.Encoding.UTF8.GetBytes(IslandDetector.SerializeJson(islands)), ct);
        await StoreArtifactAsync(mapId, ArtifactKind.MapConfigJson,
            System.Text.Encoding.UTF8.GetBytes(config.ToJsonString()), ct);
        return islands.Count;
    }

    // A scan that produced nothing for a kind clears it rather than storing an empty blob — an absent
    // artifact is what every reader takes as "this map has none".
    private Task StoreArtifactAsync(long mapId, string kind, byte[] data, CancellationToken ct)
        => data.Length > 0
            ? artifacts.SaveAsync(mapId, kind, data, ct)
            : artifacts.DeleteAsync(mapId, kind, ct);

    // The surface-layer extent (min/max of the scanned surface cells) — the canonical map bounding box,
    // saved at scan and read back as the canvas frame + the analysis clip box. Null when there are no cells.
    private static JsonObject? SurfaceBbox(IEnumerable<(int X, int Z)> cells)
    {
        int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
        var any = false;
        foreach (var (x, z) in cells)
        {
            if (x < minX) minX = x; if (x > maxX) maxX = x;
            if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
            any = true;
        }
        return any ? new JsonObject { ["min_x"] = minX, ["min_z"] = minZ, ["max_x"] = maxX, ["max_z"] = maxZ } : null;
    }

    private async Task DeleteAsync(long mapId, CancellationToken ct)
    {
        await db.WoolBlocks.Where(x => x.MapId == mapId).DeleteAsync(ct);
        await db.ResourceBlocks.Where(x => x.MapId == mapId).DeleteAsync(ct);
        await db.ChestItems.Where(x => x.MapId == mapId).DeleteAsync(ct);
        await db.SpawnerBlocks.Where(x => x.MapId == mapId).DeleteAsync(ct);
        await db.MonumentCandidates.Where(x => x.MapId == mapId).DeleteAsync(ct);
        await db.Segments.Where(x => x.MapId == mapId).DeleteAsync(ct);
        await db.FloorMarks.Where(x => x.MapId == mapId).DeleteAsync(ct);
        await db.DoorRuns.Where(x => x.MapId == mapId).DeleteAsync(ct);
        await db.LiftRuns.Where(x => x.MapId == mapId).DeleteAsync(ct);
    }
}
