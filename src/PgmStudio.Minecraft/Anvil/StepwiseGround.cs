using System.IO.Compression;
using System.Text.Json;

namespace PgmStudio.Minecraft.Anvil;

/// <summary>A ground made in steps, as it stood after each of them: one box of blocks per step, every step the
/// whole board in world coordinates, laid out the way the directory on disk holds it
/// (<c>docs/world-export/stepwise-ground.md</c>).</summary>
/// <param name="Name">The board's name.</param>
/// <param name="Symmetry">The board's symmetry, as the studio spells it (<c>rot_180</c>, <c>mirror_x</c>, …), or
/// null for none.</param>
/// <param name="CentreX">The x the symmetry turns about, on the studio's lattice, where block x spans
/// [x, x + 1).</param>
/// <param name="CentreZ">The z the symmetry turns about, on the same lattice.</param>
/// <param name="Origin">The world block of the box's lowest corner.</param>
/// <param name="Size">The box's extent in blocks along x, y and z.</param>
/// <param name="Palette">The block each index a step holds stands for; index 0 is air.</param>
/// <param name="Steps">The steps in the order they ran.</param>
public sealed record StepwiseGround(
    string Name, string? Symmetry, double CentreX, double CentreZ,
    (int X, int Y, int Z) Origin, (int X, int Y, int Z) Size, IReadOnlyList<(int Id, int Data)> Palette,
    IReadOnlyList<GroundStep> Steps)
{
    /// <summary>The step the build stands on: the last that lays ground. Throws where no step does.</summary>
    public GroundStep Laid => Steps.LastOrDefault(step => step.LaysGround)
        ?? throw new InvalidOperationException($"the stepwise ground '{Name}' has no step that lays ground");

    /// <summary>The steps that lay or cut ground, in order, leaving out the ones that only place marks.</summary>
    public IEnumerable<GroundStep> GroundSteps => Steps.Where(step => step.LaysGround);

    /// <summary>The block <paramref name="step"/> holds at a world position; air outside the box.</summary>
    public (int Id, int Data) BlockAt(GroundStep step, int x, int y, int z)
    {
        var (ix, iy, iz) = (x - Origin.X, y - Origin.Y, z - Origin.Z);
        if (ix < 0 || iy < 0 || iz < 0 || ix >= Size.X || iy >= Size.Y || iz >= Size.Z) return (0, 0);
        return Palette[step.Blocks[((long)ix * Size.Z + iz) * Size.Y + iy]];
    }

    /// <summary>Every column of the box, as world (x, z).</summary>
    public IEnumerable<(int X, int Z)> Cells()
    {
        for (var ix = 0; ix < Size.X; ix++)
            for (var iz = 0; iz < Size.Z; iz++)
                yield return (Origin.X + ix, Origin.Z + iz);
    }

    /// <summary>A world holding the blocks of <paramref name="step"/>, every one as it was handed over.</summary>
    public VoxelWorld World(GroundStep step)
    {
        var world = new VoxelWorld();
        for (var ix = 0; ix < Size.X; ix++)
            for (var iz = 0; iz < Size.Z; iz++)
            {
                var column = ((long)ix * Size.Z + iz) * Size.Y;
                for (var iy = 0; iy < Size.Y; iy++)
                {
                    var (id, data) = Palette[step.Blocks[column + iy]];
                    if (id != 0) world.SetBlock(Origin.X + ix, Origin.Y + iy, Origin.Z + iz, id, data);
                }
            }
        return world;
    }

    /// <summary>Read the stepwise ground in <paramref name="directory"/>: its <c>ground.json</c> and the step file
    /// each step names. The file states its centre on block indices, a block at its own index, so the centre read
    /// is the stated one moved half a block onto the studio's lattice. Throws <see cref="InvalidDataException"/> for a step file whose length is not the
    /// box's.</summary>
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

        var steps = new List<GroundStep>();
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
            var kind = step.TryGetProperty("kind", out var stated) ? stated.GetString() ?? GroundStep.Ground : GroundStep.Ground;
            steps.Add(new GroundStep(name, kind, indices));
        }

        return new StepwiseGround(
            root.TryGetProperty("name", out var named) ? named.GetString() ?? "" : "",
            symmetry is "none" ? null : symmetry,
            centre.ValueKind == JsonValueKind.Array ? centre[0].GetDouble() + 0.5 : 0,
            centre.ValueKind == JsonValueKind.Array ? centre[1].GetDouble() + 0.5 : 0,
            origin, size, palette, steps);

        static (int X, int Y, int Z) Triple(JsonElement array) => (array[0].GetInt32(), array[1].GetInt32(), array[2].GetInt32());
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

/// <summary>One step of a <see cref="StepwiseGround"/>: its name, what kind of step it is, and every block of the
/// box as it stood after it, as indices into the ground's palette, laid <c>(x * sizeZ + z) * sizeY + y</c>.</summary>
/// <param name="Name">The step's name as the author reads it.</param>
/// <param name="Kind"><see cref="Ground"/> for a step that lays or cuts ground, <see cref="Marks"/> for one that
/// only places review markers.</param>
/// <param name="Blocks">The box's blocks after the step, as palette indices.</param>
public sealed record GroundStep(string Name, string Kind, byte[] Blocks)
{
    /// <summary>The kind of a step that lays or cuts ground.</summary>
    public const string Ground = "ground";

    /// <summary>The kind of a step that only places review markers.</summary>
    public const string Marks = "marks";

    /// <summary>Whether the step lays or cuts ground.</summary>
    public bool LaysGround => Kind == Ground;
}
