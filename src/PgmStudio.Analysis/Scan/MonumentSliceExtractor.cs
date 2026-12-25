using System.Text.Json;
using fNbt;
using static PgmStudio.Minecraft.Anvil.Nbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Analysis.Scan;

/// <summary>A wool monument whose surroundings we want to sample. <c>Center</c> is the monument
/// <c>&lt;block&gt;</c> coordinate from <c>xml_data.json</c> (<c>wools[].monuments[].location</c>) — the
/// cell a player places the objective wool into, which is air on a well-formed map (PGM marks the
/// wool "placed" when an objective wool block appears in this placement region).</summary>
public readonly record struct MonumentTarget(
    string MapSlug, string WoolId, string WoolColor, string MonumentId, string Team,
    int CentreX, int CentreY, int CentreZ);

/// <summary>One cell of a monument's surrounding slice — one row in <c>monument_slices.parquet</c>.
/// <c>(Dx,Dy,Dz)</c> is the offset from the monument block; the block itself is <c>(0,0,0)</c>.</summary>
public sealed record MonumentSliceCell(
    string MapSlug, string WoolId, string WoolColor, string MonumentId, string Team,
    int CentreX, int CentreY, int CentreZ,
    int Dx, int Dy, int Dz,
    int WorldX, int WorldY, int WorldZ,
    int BlockId, int BlockData, string BlockName,
    bool IsMonument, bool IsAir,
    string? TileEntityId, string? SignText, string? TileNbtJson,
    string? EntityIds, string? EntityNbtJson);

/// <summary>
/// Samples the block volume around each wool monument: a fixed <b>width 3 (x) × depth 3 (z) × height 5
/// (y)</b> box with the monument block at the centre — 1 block each horizontal direction, 2 above and
/// 2 below — so authors' monument framing is captured: the air placement cell, the bedrock usually set
/// directly below it, the labelling signs (their text is decoded), and any armour-stand / decorative
/// entities (full NBT preserved). Every monument always yields exactly <see cref="CellsPerMonument"/>
/// (45) cells; absent cells are reported as air so the slice is a regular tensor.
///
/// Sibling of <see cref="FeatureExtractors"/>: pure decode over the <c>AnvilRegion</c> stream + chunk
/// tile-entity / entity NBT, no parquet/DB dependency. Targets come from <c>xml_data.json</c>.
/// </summary>
public static class MonumentSliceExtractor
{
    public const int Width = 3, Depth = 3, Height = 5;          // x, z, y
    public const int CellsPerMonument = Width * Depth * Height; // 45

    // How far an entity's body/head rises above its feet (Pos), in blocks. A full-size armour stand
    // is ~2 tall, so a wool-indicator stand resting on the floor below the monument still reaches the
    // slice with the wool on its head — it's associated by this vertical reach, not just its feet cell.
    public const int EntityReach = 2;

    private static readonly int[] TopDown = [2, 1, 0, -1, -2];

    /// <summary>Extract every monument's slice from one map's chunks. The chunks are scanned once;
    /// blocks, tile entities and entities falling inside any slice are indexed by world coordinate.</summary>
    public static List<MonumentSliceCell> Extract(
        IEnumerable<AnvilRegion.Chunk> chunks, IReadOnlyList<MonumentTarget> monuments)
    {
        // Cells we care about, so the single chunk pass can skip everything else.
        var needed = new HashSet<(int, int, int)>();
        var footprint = new HashSet<Column>();
        foreach (var m in monuments)
            foreach (var cell in Beside(m).Cells())
            {
                footprint.Add(cell);
                foreach (var dy in TopDown) needed.Add((cell.X, m.CentreY + dy, cell.Z));
            }

        var (blockMap, tileList, entityList) = RegionScan.Read(chunks, (x, y, z) => needed.Contains((x, y, z)));
        var blocks = blockMap;
        var tiles = new Dictionary<(int, int, int), NbtCompound>();
        foreach (var (x, y, z, te) in tileList) tiles[(x, y, z)] = te;   // one tile entity per cell
        var candidates = entityList                                       // entities over a monument column
            .Where(e => footprint.Contains((e.Fx, e.Fz)))
            .Select(e => (e.Fx, e.Fy, e.Fz, Nbt: e.En)).ToList();

        var entitiesByCell = new Dictionary<(string, int, int, int), List<NbtCompound>>();
        foreach (var m in monuments)
            foreach (var (fx, fy, fz, en) in candidates)
            {
                if (!Beside(m).Contains(fx, fz)) continue;
                int? attachY = null;
                for (var y = (int)Math.Floor(fy); y <= (int)Math.Floor(fy + EntityReach); y++)
                {
                    if (y < m.CentreY - 2 || y > m.CentreY + 2) continue;
                    if (attachY is null || Math.Abs(y - m.CentreY) < Math.Abs(attachY.Value - m.CentreY)) attachY = y;
                }
                if (attachY is null) continue;
                var key = (m.MonumentId, fx, attachY.Value, fz);
                (entitiesByCell.TryGetValue(key, out var list) ? list : entitiesByCell[key] = []).Add(en);
            }

        var rows = new List<MonumentSliceCell>(monuments.Count * CellsPerMonument);
        foreach (var m in monuments)
            foreach (var dy in TopDown)
                foreach (var cell in Beside(m).Cells())
                {
                    var (dx, dz) = new Column(m.CentreX, m.CentreZ).OffsetTo(cell);
                    var (wx, wy, wz) = (cell.X, m.CentreY + dy, cell.Z);
                    var (id, data) = blocks.GetValueOrDefault((wx, wy, wz), (0, 0));

                    string? tileId = null, signText = null, tileJson = null;
                    if (tiles.TryGetValue((wx, wy, wz), out var te))
                    {
                        tileId = Str(te.Get("id"));
                        tileJson = NbtToJson(te);
                        if (tileId == "Sign") signText = SignText.Of(te);
                    }

                    string? entityIds = null, entityJson = null;
                    if (entitiesByCell.TryGetValue((m.MonumentId, wx, wy, wz), out var ents) && ents.Count > 0)
                    {
                        entityIds = string.Join(",", ents.Select(e => Str(e.Get("id")) ?? "?"));
                        entityJson = JsonSerializer.Serialize(ents.Select(NbtToObj).ToList());
                    }

                    rows.Add(new MonumentSliceCell(
                        m.MapSlug, m.WoolId, m.WoolColor, m.MonumentId, m.Team,
                        m.CentreX, m.CentreY, m.CentreZ,
                        dx, dy, dz, wx, wy, wz,
                        id, data, Blocks.Name(id, data),
                        IsMonument: dx == 0 && dy == 0 && dz == 0, IsAir: id == 0,
                        tileId, signText, tileJson, entityIds, entityJson));
                }
        return rows;
    }

    private static ColumnRect Beside(MonumentTarget monument) => new Column(monument.CentreX, monument.CentreZ).Within(1);

    // --- NBT → JSON (preserves the full tile-entity / entity payload as a string column) ---

    private static string NbtToJson(NbtTag tag) => JsonSerializer.Serialize(NbtToObj(tag));

    private static object? NbtToObj(NbtTag tag) => tag switch
    {
        NbtByte b => (int)b.Value,
        NbtShort s => (int)s.Value,
        NbtInt i => i.Value,
        NbtLong l => l.Value,
        NbtFloat f => f.Value,
        NbtDouble d => d.Value,
        NbtString s => s.Value,
        NbtByteArray ba => ba.Value.Select(x => (int)x).ToList(),
        NbtIntArray ia => ia.Value.ToList(),
        NbtList list => list.Select(NbtToObj).ToList(),
        NbtCompound comp => comp.ToDictionary(c => c.Name ?? "", NbtToObj),
        _ => null,
    };

}
