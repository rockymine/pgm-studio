using System.Text.Json.Serialization;

namespace PgmStudio.Geom;

/// <summary>
/// An axis-aligned block volume in world coordinates, as a PGM <c>cuboid</c> is: min inclusive and max exclusive,
/// so its blocks are <c>MinX ≤ x &lt; MaxX</c> on each axis and at whole-block bounds its six numbers are the ones
/// a <c>map.xml</c> states. <see cref="LastX"/>, <see cref="LastY"/> and <see cref="LastZ"/> name its last block,
/// as PGM's own <c>Bounds.getBlockMaxInside</c> does. One type covers every role a block volume plays: the region
/// an author boxed for a scan, the volume a stamper fills, the casing a detector proposes, the frame a view is
/// drawn over.
/// <para>
/// It is the single source of truth for both halves of an objective: the blocks that get placed, and the
/// <c>&lt;region&gt;</c> emitted around them. The two must agree, because PGM builds the goal from the blocks
/// matching <c>materials</c> <i>inside</i> the region, so a region that misses the structure yields a
/// zero-health goal with nothing but a warning. Compute it once and share it; never let the stamper and
/// the region generator derive it independently.
/// </para>
/// <para>
/// It sits in <c>Geom</c> because the Configure client is a consumer and, being WASM, reaches only
/// <c>Contracts</c> and <c>Geom</c>. The type is geometry; what an objective's box <i>means</i> is the paragraph
/// above, and that travels with it.
/// </para>
/// </summary>
public readonly record struct BlockCuboid
{
    /// <summary>A volume from its first block on each axis to one past its last.</summary>
    /// <param name="minX">Its west edge, the first block.</param>
    /// <param name="minY">Its floor, the first block.</param>
    /// <param name="minZ">Its north edge, the first block.</param>
    /// <param name="maxX">One past its east edge.</param>
    /// <param name="maxY">One past its ceiling.</param>
    /// <param name="maxZ">One past its south edge.</param>
    [JsonConstructor]
    public BlockCuboid(int minX, int minY, int minZ, int maxX, int maxY, int maxZ)
    {
        MinX = minX; MinY = minY; MinZ = minZ;
        MaxX = maxX; MaxY = maxY; MaxZ = maxZ;
    }

    /// <summary>The volume from the first block to the last on each axis, both held.</summary>
    public static BlockCuboid FromLast(int minX, int minY, int minZ, int lastX, int lastY, int lastZ) =>
        new(minX, minY, minZ, lastX + 1, lastY + 1, lastZ + 1);

    /// <summary>Its west edge, the first block.</summary>
    public int MinX { get; init; }

    /// <summary>Its floor, the first block.</summary>
    public int MinY { get; init; }

    /// <summary>Its north edge, the first block.</summary>
    public int MinZ { get; init; }

    /// <summary>One past its east edge.</summary>
    public int MaxX { get; init; }

    /// <summary>One past its ceiling.</summary>
    public int MaxY { get; init; }

    /// <summary>One past its south edge.</summary>
    public int MaxZ { get; init; }

    /// <summary>Its last block east–west.</summary>
    [JsonIgnore]
    public int LastX => MaxX - 1;

    /// <summary>Its last block vertically.</summary>
    [JsonIgnore]
    public int LastY => MaxY - 1;

    /// <summary>Its last block north–south.</summary>
    [JsonIgnore]
    public int LastZ => MaxZ - 1;

    /// <summary>How many blocks it spans east–west.</summary>
    [JsonIgnore]
    public int Width => MaxX - MinX;

    /// <summary>How many blocks it spans vertically.</summary>
    [JsonIgnore]
    public int Height => MaxY - MinY;

    /// <summary>How many blocks it spans north–south.</summary>
    [JsonIgnore]
    public int Depth => MaxZ - MinZ;

    /// <summary>Its extent along all three axes.</summary>
    [JsonIgnore]
    public BlockSize Size => new(Width, Height, Depth);

    /// <summary>The columns it stands on.</summary>
    [JsonIgnore]
    public ColumnRect Footprint => new(MinX, MinZ, MaxX, MaxZ);

    /// <summary>The box of <paramref name="inner"/> centred on the block this one is centred on, the
    /// <c>(n−1)/2</c>-th along each axis, so an even inner side leans one block toward +X, +Y or +Z as every
    /// centred structure does.</summary>
    public BlockCuboid Centred(BlockSize inner)
    {
        int minX = MinX + (Width - 1) / 2 - (inner.Width - 1) / 2;
        int minY = MinY + (Height - 1) / 2 - (inner.Height - 1) / 2;
        int minZ = MinZ + (Depth - 1) / 2 - (inner.Depth - 1) / 2;
        return new BlockCuboid(minX, minY, minZ, minX + inner.Width, minY + inner.Height, minZ + inner.Depth);
    }

    /// <summary>The centre of the volume's footprint, on the block lattice's half-steps: a 5-wide casing
    /// starting at x=0 is centred on 2.5. What an objective's marker is placed at.</summary>
    [JsonIgnore]
    public double CentreX => (MinX + MaxX) / 2.0;

    /// <inheritdoc cref="CentreX"/>
    [JsonIgnore]
    public double CentreZ => (MinZ + MaxZ) / 2.0;

    /// <summary>The point in the middle of the volume.</summary>
    public Vec3 Middle() => new(CentreX, (MinY + MaxY) / 2.0, CentreZ);

    /// <summary>Whether the block at <paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/> is inside.</summary>
    public bool Contains(int x, int y, int z) => x >= MinX && x < MaxX && y >= MinY && y < MaxY && z >= MinZ && z < MaxZ;

    /// <summary>Whether two volumes share any block.</summary>
    public bool Intersects(BlockCuboid other) =>
        MinX < other.MaxX && other.MinX < MaxX
        && MinY < other.MaxY && other.MinY < MaxY
        && MinZ < other.MaxZ && other.MinZ < MaxZ;

    /// <summary>The wire form a caller states a volume in: six comma-separated integers,
    /// <c>x0,y0,z0,x1,y1,z1</c>, the two corners of a PGM cuboid, so the far corner is one past the last block.
    /// The corners are read in either order and normalised, because a box drawn from the far corner is the same
    /// volume.
    /// <para>It lives on the type rather than at the routes that read it, so that every route reads a stated
    /// volume the same way and answers the same thing for one it cannot read.</para></summary>
    public static bool TryParse(string? text, out BlockCuboid box)
    {
        box = default;
        if (text is null) return false;
        var parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 6) return false;
        var corners = new int[6];
        for (var index = 0; index < 6; index++)
            if (!int.TryParse(parts[index], System.Globalization.NumberStyles.Integer,
                              System.Globalization.CultureInfo.InvariantCulture, out corners[index]))
                return false;
        box = new BlockCuboid(
            Math.Min(corners[0], corners[3]), Math.Min(corners[1], corners[4]), Math.Min(corners[2], corners[5]),
            Math.Max(corners[0], corners[3]), Math.Max(corners[1], corners[4]), Math.Max(corners[2], corners[5]));
        return true;
    }

    /// <summary>The same box grown by <paramref name="margin"/> blocks on every face.</summary>
    public BlockCuboid Expand(int margin) =>
        new(MinX - margin, MinY - margin, MinZ - margin, MaxX + margin, MaxY + margin, MaxZ + margin);

    /// <summary>Every block inside the box, x fastest, then z, then y.</summary>
    public IEnumerable<BlockPlace> Blocks()
    {
        for (var y = MinY; y < MaxY; y++)
        for (var z = MinZ; z < MaxZ; z++)
        for (var x = MinX; x < MaxX; x++)
            yield return (x, y, z);
    }

    /// <summary>The place of a block it holds, counted as <see cref="Blocks"/> runs: x first, then z, then y.</summary>
    public int IndexOf(BlockPlace block) => (block.Y - MinY) * (Width * Depth) + Footprint.IndexOf(block.Column);

    /// <summary>The block at a place counted as <see cref="IndexOf"/> counts it.</summary>
    public BlockPlace At(int index)
    {
        var (course, place) = Math.DivRem(index, Width * Depth);
        var (x, z) = Footprint.At(place);
        return (x, MinY + course, z);
    }

    /// <summary>Whether a 16×16 chunk column overlaps this box horizontally: the cheap pre-filter that
    /// keeps a scan from decoding chunks it cannot draw a candidate from.</summary>
    public bool IntersectsChunk(int chunkX, int chunkZ)
    {
        int x0 = chunkX * 16, z0 = chunkZ * 16;
        return x0 + 16 > MinX && x0 < MaxX && z0 + 16 > MinZ && z0 < MaxZ;
    }
}
