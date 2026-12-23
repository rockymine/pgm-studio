using fNbt;
using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Anvil;

/// <summary>A world of numeric blocks that can be written, with its tile entities, encoded by <see cref="AnvilRegionWriter"/>.</summary>
public sealed class VoxelWorld : IBlockSource
{
    /// <summary>How many courses a world holds.</summary>
    public const int MaxHeight = CourseSet.Height;

    /// <summary>One chunk's 16 sections (lazily allocated) + its tile entities / entities, and one biome per
    /// column. <see cref="Biomes"/> is the chunk's 256-byte <c>Biomes</c> array, indexed <c>(z &amp; 15) * 16 +
    /// (x &amp; 15)</c> the way the format stores it, or null for a chunk nothing has painted — which writes as
    /// plains, the biome every chunk carried before a field could be stated.</summary>
    public sealed class ChunkData
    {
        public readonly ushort[]?[] Ids = new ushort[16][];
        public readonly byte[]?[] Data = new byte[16][];
        public readonly List<NbtCompound> TileEntities = [];
        public byte[]? Biomes;
    }

    private readonly Dictionary<(int Cx, int Cz), ChunkData> _chunks = [];

    public IReadOnlyDictionary<(int Cx, int Cz), ChunkData> Chunks => _chunks;

    public bool IsEmpty => _chunks.Count == 0;

    /// <summary>The chunk coordinates of every chunk the world holds — what a per-chunk pass walks.</summary>
    public IEnumerable<(int Cx, int Cz)> ChunkCoords => _chunks.Keys;

    /// <summary>Give one column its biome. A chunk the world does not hold is skipped rather than created: a
    /// biome places nothing, so painting one into empty space would write a chunk of air into the region file
    /// for the sake of a colour nothing is standing on. The array is allocated on the first column painted, so
    /// a world nobody painted carries none of them.</summary>
    public void SetBiome(int x, int z, byte biome)
    {
        if (!_chunks.TryGetValue((x >> 4, z >> 4), out var chunk)) return;
        var biomes = chunk.Biomes ??= NewBiomes();
        biomes[((z & 15) << 4) | (x & 15)] = biome;
    }

    /// <summary>The biome one column carries — <see cref="Palette.Biome.Plains"/> for a column in a chunk the
    /// world does not hold and for one in a chunk nothing painted, which is what an unpainted chunk exports
    /// as.</summary>
    public byte GetBiome(int x, int z) =>
        _chunks.TryGetValue((x >> 4, z >> 4), out var chunk) && chunk.Biomes is { } biomes
            ? biomes[((z & 15) << 4) | (x & 15)]
            : Palette.Biome.Plains;

    private static byte[] NewBiomes()
    {
        var biomes = new byte[256];
        Array.Fill(biomes, Palette.Biome.Plains);
        return biomes;
    }

    /// <summary>The blocks of decoded chunks as a world, without their tile entities, entities and biomes.</summary>
    public static VoxelWorld Of(IEnumerable<AnvilRegion.Chunk> chunks)
    {
        var world = new VoxelWorld();
        foreach (var chunk in chunks)
        {
            var held = world._chunks[(chunk.ChunkX, chunk.ChunkZ)] = new ChunkData();
            foreach (var (section, ids, data) in AnvilRegion.Sections(chunk))
                if (section is >= 0 and < 16) (held.Ids[section], held.Data[section]) = (ids, data);
        }
        return world;
    }

    private readonly Stack<Dictionary<Column, CourseSet>> _recordings = new();

    /// <summary>Start noting, per column, every course set, inside any recording already running.</summary>
    public void BeginRecording() => _recordings.Push([]);

    /// <summary>Stop the innermost recording and answer the lowest and highest course it set per column.</summary>
    public IReadOnlyDictionary<Column, (int Floor, int TopCourse)> EndRecording() =>
        EndRecordingCourses().ToDictionary(column => column.Key, column => (column.Value.Lowest, column.Value.Highest));

    /// <summary>Stop the innermost recording and answer every course it set per column, which the enclosing recording also keeps.</summary>
    public IReadOnlyDictionary<Column, CourseSet> EndRecordingCourses()
    {
        if (_recordings.Count == 0) return new Dictionary<Column, CourseSet>();
        var recorded = _recordings.Pop();
        if (_recordings.TryPeek(out var outer))
            foreach (var (cell, courses) in recorded)
                outer[cell] = outer.TryGetValue(cell, out var held) ? held.Union(courses) : courses;
        return recorded;
    }

    /// <summary>Per column, the courses of <paramref name="courses"/> that hold a block, or with <paramref name="air"/> the ones that hold air.</summary>
    public IReadOnlyDictionary<Column, CourseSet> Holding(IReadOnlyDictionary<Column, CourseSet> courses, bool air = false)
    {
        var held = new Dictionary<Column, CourseSet>();
        foreach (var (cell, set) in courses)
        {
            var kept = default(CourseSet);
            foreach (var y in set.Courses())
                if ((GetBlock(cell.X, y, cell.Z).Id == 0) == air) kept = kept.With(y);
            if (!kept.IsEmpty) held[cell] = kept;
        }
        return held;
    }

    /// <summary>Set the block at world <paramref name="x"/>/<paramref name="y"/>/<paramref name="z"/>.</summary>
    public void SetBlock(int x, int y, int z, int id, int data = 0)
    {
        if (y is < 0 or >= MaxHeight) throw new ArgumentOutOfRangeException(nameof(y), y, "y must be 0..255");
        if (_recordings.TryPeek(out var recording))
            recording[(x, z)] = recording.TryGetValue((x, z), out var held) ? held.With(y) : default(CourseSet).With(y);
        var chunk = ChunkAt(x, z, create: true)!;
        var sy = y >> 4;
        var ids = chunk.Ids[sy] ??= new ushort[4096];
        var dat = chunk.Data[sy] ??= new byte[4096];
        var idx = ((y & 15) << 8) | ((z & 15) << 4) | (x & 15);
        ids[idx] = (ushort)id;
        dat[idx] = (byte)(data & 0xF);
    }

    /// <summary>The block at the given coords, or <c>(0, 0)</c> (air) if unset / out of range.</summary>
    public (int Id, int Data) GetBlock(int x, int y, int z)
    {
        if (y is < 0 or >= MaxHeight) return (0, 0);
        var chunk = ChunkAt(x, z, create: false);
        var ids = chunk?.Ids[y >> 4];
        if (ids is null) return (0, 0);
        var idx = ((y & 15) << 8) | ((z & 15) << 4) | (x & 15);
        return (ids[idx], chunk!.Data[y >> 4]?[idx] ?? 0);
    }

    /// <summary>Every column where a block or data value differs from <paramref name="other"/>, a missing chunk or
    /// section read as air.</summary>
    public IEnumerable<Column> ColumnsDifferingFrom(VoxelWorld other)
    {
        foreach (var key in _chunks.Keys.Union(other._chunks.Keys))
        {
            _chunks.TryGetValue(key, out var mine);
            other._chunks.TryGetValue(key, out var theirs);
            var differs = new bool[256];
            for (var section = 0; section < 16; section++)
            {
                ushort[]? ids = mine?.Ids[section], otherIds = theirs?.Ids[section];
                byte[]? data = mine?.Data[section], otherData = theirs?.Data[section];
                if (ids is null && otherIds is null) continue;
                if (ids is not null && otherIds is not null && ids.AsSpan().SequenceEqual(otherIds)
                    && (data ?? []).AsSpan().SequenceEqual(otherData ?? [])) continue;
                for (var index = 0; index < 4096; index++)
                {
                    var column = index & 255;
                    if (differs[column]) continue;
                    if ((ids?[index] ?? 0) != (otherIds?[index] ?? 0)
                        || (data?[index] ?? 0) != (otherData?[index] ?? 0)) differs[column] = true;
                }
            }
            for (var column = 0; column < 256; column++)
                if (differs[column]) yield return ((key.Cx << 4) | (column & 15), (key.Cz << 4) | (column >> 4));
        }
    }

    /// <summary>The highest course at which a column differs from the same one of <paramref name="other"/>, or null where they agree.</summary>
    public int? HighestDiffering(VoxelWorld other, int x, int z)
    {
        for (var y = MaxHeight - 1; y >= 0; y--)
            if (GetBlock(x, y, z) != other.GetBlock(x, y, z)) return y;
        return null;
    }

    /// <summary>Attach a tile entity (sign, chest, …) to the chunk containing <paramref name="x"/>/<paramref name="z"/>.
    /// The compound must already carry its own <c>x</c>/<c>y</c>/<c>z</c> + <c>id</c> tags.</summary>
    public void AddTileEntity(int x, int z, NbtCompound tile)
        => ChunkAt(x, z, create: true)!.TileEntities.Add(tile);

    /// <summary>The smallest rect round every chunk the world holds, or null for an empty world.</summary>
    public ColumnRect? ChunkBounds => _chunks.Count == 0 ? null
        : ColumnRect.Around(_chunks.Keys.Select(key => new Column(key.Cx, key.Cz))).Scaled(16);

    /// <summary>Write every block, biome and tile entity of this world into <paramref name="target"/>, moved
    /// <paramref name="dx"/> and <paramref name="dz"/> blocks. Air is not written, so what the target already
    /// holds where this world is empty stays.</summary>
    public void CopyInto(VoxelWorld target, int dx, int dz)
    {
        foreach (var ((cx, cz), chunk) in _chunks)
        {
            for (var section = 0; section < 16; section++)
            {
                if (chunk.Ids[section] is not { } ids) continue;
                var data = chunk.Data[section];
                for (var index = 0; index < 4096; index++)
                {
                    if (ids[index] == 0) continue;
                    var (x, y, z) = ((cx << 4) | (index & 15), (section << 4) | (index >> 8), (cz << 4) | ((index >> 4) & 15));
                    target.SetBlock(x + dx, y, z + dz, ids[index], data?[index] ?? 0);
                }
            }
            if (chunk.Biomes is { } biomes)
                for (var column = 0; column < 256; column++)
                    target.SetBiome((cx << 4) + (column & 15) + dx, (cz << 4) + (column >> 4) + dz, biomes[column]);
            foreach (var tile in chunk.TileEntities)
            {
                var moved = (NbtCompound)tile.Clone();
                var (x, z) = (moved.Get<NbtInt>("x")!.Value + dx, moved.Get<NbtInt>("z")!.Value + dz);
                moved["x"] = new NbtInt("x", x);
                moved["z"] = new NbtInt("z", z);
                target.AddTileEntity(x, z, moved);
            }
        }
    }

    /// <summary>A new world holding copies of the blocks of every chunk over the inclusive column window, without tiles or biomes.</summary>
    public VoxelWorld Window(int minX, int minZ, int maxX, int maxZ)
    {
        var window = new VoxelWorld();
        for (var cx = minX >> 4; cx <= maxX >> 4; cx++)
        for (var cz = minZ >> 4; cz <= maxZ >> 4; cz++)
        {
            if (!_chunks.TryGetValue((cx, cz), out var chunk)) continue;
            var copy = window._chunks[(cx, cz)] = new ChunkData();
            for (var section = 0; section < 16; section++)
            {
                copy.Ids[section] = (ushort[]?)chunk.Ids[section]?.Clone();
                copy.Data[section] = (byte[]?)chunk.Data[section]?.Clone();
            }
        }
        return window;
    }

    private ChunkData? ChunkAt(int x, int z, bool create)
    {
        var key = (x >> 4, z >> 4);
        if (_chunks.TryGetValue(key, out var c)) return c;
        if (!create) return null;
        return _chunks[key] = new ChunkData();
    }
}
