using System.Text.Json.Serialization;

namespace PgmStudio.Migrations.Migrations.M0110;

/// <summary>A rectangle of grid cells as the stored plans this migration reads give it: a corner and a size.</summary>
[JsonConverter(typeof(CellRectJsonConverter))]
internal readonly record struct CellRect(int X, int Z, int Width, int Height)
{
    /// <summary>One past the far edge on x, <c>X + Width</c>.</summary>
    public int MaxX => X + Width;

    /// <summary>One past the far edge on z, <c>Z + Height</c>.</summary>
    public int MaxZ => Z + Height;

    /// <summary>The cell count the rect covers.</summary>
    public int Area => Width * Height;

    /// <summary>True when the rect covers no cells.</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>A rect from an exclusive corner pair, the inverse of <see cref="MaxX"/>/<see cref="MaxZ"/>.</summary>
    public static CellRect FromBounds(int minX, int minZ, int maxX, int maxZ) =>
        new(minX, minZ, maxX - minX, maxZ - minZ);

    /// <summary>A rect from an inclusive corner pair.</summary>
    public static CellRect FromInclusive(int minX, int minZ, int maxX, int maxZ) =>
        new(minX, minZ, maxX - minX + 1, maxZ - minZ + 1);

    /// <summary>Whether the cell <c>(x, z)</c> lies inside, half-open, matching <see cref="MaxX"/>/<see cref="MaxZ"/>.</summary>
    public bool Contains(int x, int z) => x >= X && x < MaxX && z >= Z && z < MaxZ;

    /// <summary>The same extent moved by <c>(dx, dz)</c> cells.</summary>
    public CellRect Translate(int dx, int dz) => new(X + dx, Z + dz, Width, Height);

    /// <summary>Every cell of the rect, x outer and z inner.</summary>
    public IEnumerable<(int X, int Z)> Cells()
    {
        for (var x = X; x < MaxX; x++)
            for (var z = Z; z < MaxZ; z++)
                yield return (x, z);
    }

    /// <summary>The wire form the plan format stores: <c>[x, z, w, h]</c>.</summary>
    public int[] ToArray() => [X, Z, Width, Height];

    public override string ToString() => $"[{X},{Z} {Width}x{Height}]";
}
