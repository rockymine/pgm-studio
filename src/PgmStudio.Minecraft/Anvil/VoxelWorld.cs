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
        public readonly List<NbtCompound> Entities = [];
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

    /// <summary>A copy for reading with <paramref name="blocks"/> set in turn, its untouched chunks shared with this world.</summary>
    public VoxelWorld With(IEnumerable<(BlockPlace At, int Id, int Data)> blocks)
    {
        var world = new VoxelWorld();
        foreach (var (key, chunk) in _chunks) world._chunks[key] = chunk;
        var own = new HashSet<(int Cx, int Cz, int Section)>();
        foreach (var (at, id, data) in blocks)
        {
            var key = (Cx: at.X >> 4, Cz: at.Z >> 4);
            if (own.Add((key.Cx, key.Cz, -1))) world._chunks[key] = Copied(world._chunks.GetValueOrDefault(key));
            var (held, section) = (world._chunks[key], at.Y >> 4);
            if (own.Add((key.Cx, key.Cz, section))) (held.Ids[section], held.Data[section]) = ((ushort[]?)held.Ids[section]?.Clone(), (byte[]?)held.Data[section]?.Clone());
            Put(held, at.X, at.Y, at.Z, id, data);
        }
        return world;

        static ChunkData Copied(ChunkData? from)
        {
            var copy = new ChunkData { Biomes = from?.Biomes };
            from?.Ids.CopyTo(copy.Ids, 0);
            from?.Data.CopyTo(copy.Data, 0);
            copy.TileEntities.AddRange(from?.TileEntities ?? []);
            copy.Entities.AddRange(from?.Entities ?? []);
            return copy;
        }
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
        if (chunk.TileEntities.Count > 0 && GetBlock(x, y, z).Id != id) Drop(chunk, x, y, z);
        Put(chunk, x, y, z, id, data);
    }

    /// <summary>Takes away the tile entity at a block's place, where it has one.</summary>
    public void DropTileEntity(int x, int y, int z)
    {
        if (ChunkAt(x, z, create: false) is { TileEntities.Count: > 0 } chunk) Drop(chunk, x, y, z);
    }

    private static void Drop(ChunkData chunk, int x, int y, int z) => chunk.TileEntities.RemoveAll(tile =>
        tile["x"]?.IntValue == x && tile["y"]?.IntValue == y && tile["z"]?.IntValue == z);

    private static void Put(ChunkData chunk, int x, int y, int z, int id, int data)
    {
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

    /// <summary>Puts a tile entity in place of the one at its block.</summary>
    /// <param name="x">The block's x, naming the chunk.</param>
    /// <param name="z">The block's z.</param>
    /// <param name="tile">The tile, which names its own place and id.</param>
    public void AddTileEntity(int x, int z, NbtCompound tile)
    {
        var chunk = ChunkAt(x, z, create: true)!;
        if (chunk.TileEntities.Count > 0 && tile["y"] is { } y) Drop(chunk, x, y.IntValue, z);
        chunk.TileEntities.Add(tile);
    }

    /// <summary>Stands an entity in the chunk its <c>Pos</c> lies in.</summary>
    public void AddEntity(NbtCompound entity)
    {
        var position = entity.Get<NbtList>("Pos")!;
        var (x, z) = ((int)Math.Floor(position.Get<NbtDouble>(0).Value), (int)Math.Floor(position.Get<NbtDouble>(2).Value));
        ChunkAt(x, z, create: true)!.Entities.Add(entity);
    }

    /// <summary>Gives the chunks this world holds the biomes of <paramref name="other"/>, and its tile entities where the same block stands.</summary>
    public void Furnish(VoxelWorld other, bool entities = false)
    {
        foreach (var (key, chunk) in _chunks)
        {
            if (!other._chunks.TryGetValue(key, out var from)) continue;
            chunk.Biomes = (byte[]?)from.Biomes?.Clone();
            if (entities) chunk.Entities.AddRange(from.Entities.Select(entity => (NbtCompound)entity.Clone()));
            foreach (var tile in from.TileEntities)
            {
                var (x, y, z) = (tile["x"]!.IntValue, tile["y"]!.IntValue, tile["z"]!.IntValue);
                if (GetBlock(x, y, z) is var block && block.Id != 0 && block == other.GetBlock(x, y, z)) chunk.TileEntities.Add((NbtCompound)tile.Clone());
            }
        }
    }

    /// <summary>Every column of every chunk the world holds.</summary>
    public IEnumerable<Column> Columns => _chunks.Keys.SelectMany(key => ColumnRect.FromSize(key.Cx, key.Cz, 1, 1).Scaled(16).Cells());

    /// <summary>The smallest rect round every chunk the world holds, or null for an empty world.</summary>
    public ColumnRect? ChunkBounds => _chunks.Count == 0 ? null
        : ColumnRect.Around(_chunks.Keys.Select(key => new Column(key.Cx, key.Cz))).Scaled(16);

    /// <summary>A new world of the blocks inside <paramref name="box"/> and nothing else.</summary>
    public VoxelWorld Cut(BlockCuboid box)
    {
        var courses = CourseSet.Span(box.MinY, box.LastY);
        return Cut(box.Footprint.Cells().Select(column => (column, courses)));
    }

    /// <summary>A new world of the blocks at <paramref name="courses"/> and the biomes of their columns, without tile entities.</summary>
    public VoxelWorld Cut(IEnumerable<(Column Column, CourseSet Courses)> courses)
    {
        var cut = new VoxelWorld();
        var columns = courses.ToList();
        foreach (var ((x, z), kept) in columns)
        {
            if (ChunkAt(x, z, create: false) is not { } chunk) continue;
            ChunkData? target = null;
            var column = ((z & 15) << 4) | (x & 15);
            for (var y = 0; y < MaxHeight; y++)
            {
                if (chunk.Ids[y >> 4] is not { } ids)
                {
                    y |= 15;
                    continue;
                }

                var idx = ((y & 15) << 8) | column;
                if (ids[idx] != 0 && kept.Contains(y)) Put(target ??= cut.ChunkAt(x, z, create: true)!, x, y, z, ids[idx], chunk.Data[y >> 4]?[idx] ?? 0);
            }
        }

        foreach (var ((x, z), _) in columns) cut.SetBiome(x, z, GetBiome(x, z));
        return cut;
    }

    private ChunkData? ChunkAt(int x, int z, bool create)
    {
        var key = (x >> 4, z >> 4);
        if (_chunks.TryGetValue(key, out var c)) return c;
        if (!create) return null;
        return _chunks[key] = new ChunkData();
    }
}
