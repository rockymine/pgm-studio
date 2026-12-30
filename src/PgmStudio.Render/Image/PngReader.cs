using System.Buffers.Binary;
using System.IO.Compression;

namespace PgmStudio.Render.Image;

/// <summary>An image read out of a PNG: <paramref name="Rgba"/> is four bytes a pixel, row-major, top row
/// first.</summary>
public readonly record struct PngImage(int Width, int Height, byte[] Rgba);

/// <summary>Reads a PNG of eight bits a channel or a palette into RGBA.</summary>
public static class PngReader
{
    private static readonly byte[] Signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>The pixels <paramref name="png"/> holds, as RGBA.</summary>
    public static PngImage Decode(ReadOnlySpan<byte> png)
    {
        if (png.Length < Signature.Length || !png[..Signature.Length].SequenceEqual(Signature))
            throw new FormatException("not a PNG: the signature is missing");

        int width = 0, height = 0, channels = 0, depth = 8;
        byte[] palette = [], alphas = [];
        using var compressed = new MemoryStream();
        var at = Signature.Length;
        while (at + 8 <= png.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png[at..]);
            var type = System.Text.Encoding.ASCII.GetString(png.Slice(at + 4, 4));
            if (length < 0 || at + 12 + length > png.Length)
                throw new FormatException($"the {type} chunk runs past the end of the file");
            var body = png.Slice(at + 8, length);
            switch (type)
            {
                case "IHDR":
                    width = BinaryPrimitives.ReadInt32BigEndian(body);
                    height = BinaryPrimitives.ReadInt32BigEndian(body[4..]);
                    depth = body[8];
                    channels = body[9] == Indexed ? 0 : Channels(bitDepth: body[8], colourType: body[9]);
                    if (channels == 0 && depth is not (1 or 2 or 4 or 8))
                        throw new FormatException($"a palette of {depth} bits is not read");
                    if (body[12] != 0) throw new FormatException("an interlaced PNG is not read");
                    break;
                case "PLTE":
                    palette = body.ToArray();
                    break;
                case "tRNS":
                    alphas = body.ToArray();
                    break;
                case "IDAT":
                    compressed.Write(body);
                    break;
                case "IEND":
                    return channels > 0
                        ? Unfilter(Inflate(compressed.ToArray()), width, height, channels)
                        : Painted(Inflate(compressed.ToArray()), width, height, depth, palette, alphas);
            }
            at += 12 + length;
        }
        throw new FormatException("the PNG ends before its IEND chunk");
    }

    private const int Indexed = 3;

    private static PngImage Painted(byte[] raw, int width, int height, int depth, byte[] palette, byte[] alphas)
    {
        var rows = Rows(raw, width <= 0 ? 0 : (width * depth + 7) / 8, height, step: 1);
        var rgba = new byte[width * height * 4];
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            var (column, row) = (pixel % width, pixel / width);
            var bit = column * depth;
            var packed = rows[row * ((width * depth + 7) / 8) + bit / 8];
            var index = (packed >> (8 - depth - bit % 8)) & ((1 << depth) - 1);
            if (index * 3 + 3 > palette.Length) throw new FormatException($"colour {index} is past the palette");
            palette.AsSpan(index * 3, 3).CopyTo(rgba.AsSpan(pixel * 4));
            rgba[pixel * 4 + 3] = index < alphas.Length ? alphas[index] : (byte)255;
        }
        return new PngImage(width, height, rgba);
    }

    private static int Channels(byte bitDepth, byte colourType)
    {
        if (bitDepth != 8) throw new FormatException($"a bit depth of {bitDepth} is not read; only 8");
        return colourType switch
        {
            0 => 1,
            2 => 3,
            4 => 2,
            6 => 4,
            _ => throw new FormatException($"colour type {colourType} is not read; only greyscale and truecolour"),
        };
    }

    private static byte[] Inflate(byte[] compressed)
    {
        using var zlib = new ZLibStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zlib.CopyTo(raw);
        return raw.ToArray();
    }

    /// <summary>Undoes the per-row filters and widens every pixel to RGBA.</summary>
    private static PngImage Unfilter(byte[] raw, int width, int height, int channels)
    {
        var rows = Rows(raw, width * channels, height, step: channels);
        var rgba = new byte[width * height * 4];
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            var start = pixel * channels;
            var (red, green, blue, alpha) = channels switch
            {
                1 => (rows[start], rows[start], rows[start], (byte)255),
                2 => (rows[start], rows[start], rows[start], rows[start + 1]),
                3 => (rows[start], rows[start + 1], rows[start + 2], (byte)255),
                _ => (rows[start], rows[start + 1], rows[start + 2], rows[start + 3]),
            };
            rgba[pixel * 4] = red; rgba[pixel * 4 + 1] = green; rgba[pixel * 4 + 2] = blue; rgba[pixel * 4 + 3] = alpha;
        }
        return new PngImage(width, height, rgba);
    }

    private static byte[] Rows(byte[] raw, int stride, int height, int step)
    {
        if (stride <= 0 || height <= 0) throw new FormatException("the PNG has no IHDR, or states no size");
        if (raw.Length < (stride + 1) * height)
            throw new FormatException($"the image data holds {raw.Length} bytes where {(stride + 1) * height} are needed");

        var rows = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            var filter = raw[y * (stride + 1)];
            var source = raw.AsSpan(y * (stride + 1) + 1, stride);
            var row = rows.AsSpan(y * stride, stride);
            var above = y > 0 ? rows.AsSpan((y - 1) * stride, stride) : Span<byte>.Empty;
            for (var i = 0; i < stride; i++)
            {
                int left = i >= step ? row[i - step] : 0;
                int up = y > 0 ? above[i] : 0;
                int upLeft = y > 0 && i >= step ? above[i - step] : 0;
                row[i] = (byte)(source[i] + filter switch
                {
                    0 => 0,
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, upLeft),
                    _ => throw new FormatException($"row {y} names filter {filter}, which does not exist"),
                });
            }
        }
        return rows;
    }

    private static int Paeth(int left, int up, int upLeft)
    {
        var estimate = left + up - upLeft;
        int toLeft = Math.Abs(estimate - left), toUp = Math.Abs(estimate - up), toUpLeft = Math.Abs(estimate - upLeft);
        return toLeft <= toUp && toLeft <= toUpLeft ? left : toUp <= toUpLeft ? up : upLeft;
    }
}
