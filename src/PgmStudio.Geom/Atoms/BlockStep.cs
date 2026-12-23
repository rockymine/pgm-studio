namespace PgmStudio.Geom;

/// <summary>The step from a block to one that touches it.</summary>
/// <param name="X">The step east, or west below 0.</param>
/// <param name="Y">The step up, or down below 0.</param>
/// <param name="Z">The step south, or north below 0.</param>
public readonly record struct BlockStep(int X, int Y, int Z)
{
    /// <summary>The six steps across a face: east, west, up, down, south, north.</summary>
    public static readonly IReadOnlyList<BlockStep> Faces = [new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)];

    /// <summary>The twenty steps to a block that shares an edge or a corner and no face.</summary>
    public static readonly IReadOnlyList<BlockStep> Corners =
    [
        .. new BlockCuboid(-1, -1, -1, 2, 2, 2).Blocks().Select(step => new BlockStep(step.X, step.Y, step.Z))
            .Where(step => Math.Abs(step.X) + Math.Abs(step.Y) + Math.Abs(step.Z) >= 2),
    ];

    /// <summary>The block this step leads to from <paramref name="block"/>.</summary>
    public (int X, int Y, int Z) From((int X, int Y, int Z) block) => (block.X + X, block.Y + Y, block.Z + Z);
}
