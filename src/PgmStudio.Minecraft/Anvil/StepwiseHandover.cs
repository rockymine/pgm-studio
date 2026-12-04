using System.IO.Compression;
using System.Text.Json;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Minecraft.Anvil;

/// <summary>A <see cref="StepwiseGround"/> read off a hand-over directory, and any stepwise ground's step as a
/// world (<c>docs/world-export/stepwise-ground.md</c>).</summary>
public static class StepwiseHandover
{
    private static readonly JsonSerializerOptions PlacesJson = new() { PropertyNameCaseInsensitive = true };

    extension(StepwiseGround)
    {
        /// <summary>Read the stepwise ground in <paramref name="directory"/>: its <c>ground.json</c>, the step file
        /// each step names and, where there is one, its <c>places.json</c>. A step file holds the whole board, so the
        /// board's drawn part is the whole box. The file states its centre on block indices, a block at its own
        /// index, so the centre read is the stated one moved half a block onto the studio's lattice. Throws
        /// <see cref="InvalidDataException"/> for a step file whose length is not the box's or that names a block
        /// past the palette.</summary>
        public static StepwiseGround Read(string directory)
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "ground.json")));
            var root = document.RootElement;
            var origin = Triple(root.GetProperty("origin"));
            var size = Triple(root.GetProperty("size"));
            var palette = root.GetProperty("palette").EnumerateArray()
                              .Select(entry => (entry[0].GetInt32(), entry[1].GetInt32())).ToArray();
            var centre = root.TryGetProperty("centre", out var centred) ? centred : default;
            var symmetry = root.TryGetProperty("symmetry", out var mode) ? mode.GetString() : null;

            var steps = new List<StepBlocks>();
            foreach (var step in root.GetProperty("steps").EnumerateArray())
            {
                var name = step.GetProperty("name").GetString()!;
                var file = step.GetProperty("file").GetString()!;
                var indices = Inflate(Path.Combine(directory, file));
                if (indices.LongLength != (long)size.X * size.Y * size.Z)
                    throw new InvalidDataException(
                        $"step '{name}' holds {indices.LongLength} blocks and the box is {size.X}×{size.Y}×{size.Z}");
                if (indices.Any(index => index >= palette.Length))
                    throw new InvalidDataException($"step '{name}' names a block past the palette's {palette.Length}");
                var kind = step.TryGetProperty("kind", out var stated) ? stated.GetString() ?? StepBlocks.Ground : StepBlocks.Ground;
                steps.Add(new StepBlocks(name, kind, indices));
            }

            var placesFile = Path.Combine(directory, "places.json");
            var places = File.Exists(placesFile)
                ? JsonSerializer.Deserialize<PlacesDocument>(File.ReadAllBytes(placesFile), PlacesJson)?.Places ?? []
                : [];
            var board = new StepwiseBoard(
                root.TryGetProperty("name", out var named) ? named.GetString() ?? "" : "",
                symmetry is "none" ? null : symmetry,
                centre.ValueKind == JsonValueKind.Array ? centre[0].GetDouble() + 0.5 : 0,
                centre.ValueKind == JsonValueKind.Array ? centre[1].GetDouble() + 0.5 : 0,
                new BlockRect(origin.X, origin.Z, origin.X + size.X, origin.Z + size.Z), origin.Y, size.Y, places);
            return new StepwiseGround(board, palette, steps);

            static (int X, int Y, int Z) Triple(JsonElement array) => (array[0].GetInt32(), array[1].GetInt32(), array[2].GetInt32());
        }
    }

    extension(StepwiseGround ground)
    {
        /// <summary>A world holding the blocks of <paramref name="step"/> over the whole board, every image of the
        /// drawn part included, each block as the step left it.</summary>
        public VoxelWorld World(StepBlocks step)
        {
            var world = new VoxelWorld();
            var (bottom, height) = (ground.Board.Bottom, ground.Board.Height);
            foreach (var (x, z) in ground.Cells())
            {
                var column = ground.ColumnAt(x, z)!.Value;
                for (var y = bottom; y < bottom + height; y++)
                {
                    var (id, data) = ground.BlockAt(step, column, y);
                    if (id != 0) world.SetBlock(x, y, z, id, data);
                }
            }
            return world;
        }
    }

    private static byte[] Inflate(string path)
    {
        using var file = File.OpenRead(path);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var into = new MemoryStream();
        gzip.CopyTo(into);
        return into.ToArray();
    }
}
