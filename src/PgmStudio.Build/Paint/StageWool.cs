using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Lay;

namespace PgmStudio.Build.Paint;

/// <summary>Paints a built ground in one wool per kind of the move that laid each column last.</summary>
/// <param name="Overriding">The columns an overriding flat shape draws.</param>
/// <param name="Kinds">The kind of each move of the ground, by its name.</param>
public sealed record StageWool(IReadOnlySet<Column> Overriding, IReadOnlyDictionary<string, string> Kinds)
{
    /// <summary>The wool colour each kind of stage paints in.</summary>
    public static readonly IReadOnlyDictionary<string, int> Colours = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        [GroundKinds.Shapes] = 0,      // Minecraft wool: white
        [GroundKinds.Mesh] = 5,        // Minecraft wool: lime
        [GroundKinds.Loft] = 1,        // Minecraft wool: orange
        [GroundKinds.Crest] = 14,      // Minecraft wool: red
        [GroundKinds.Road] = 8,        // Minecraft wool: light grey
        [GroundKinds.Cliff] = 15,      // Minecraft wool: black
        [GroundKinds.Place] = 4,       // Minecraft wool: yellow
        [GroundKinds.Override] = 2,    // Minecraft wool: magenta
        [GroundKinds.Modifier] = 10,   // Minecraft wool: purple
        [GroundKinds.Fix] = 6,         // Minecraft wool: pink
        [GroundKinds.Seat] = 11,       // Minecraft wool: blue
        [GroundKinds.Room] = 9,        // Minecraft wool: cyan
        [GroundKinds.Enclosure] = 12,  // Minecraft wool: brown
    };

    /// <summary>The wool of the ground <paramref name="layoutJson"/> draws.</summary>
    public static StageWool Of(string layoutJson) =>
        new(SketchRasterizer.ShapeScopeOwners(layoutJson, shape => shape.Role is null && shape.Override).Keys.Select(cell => new Column(cell.X, cell.Z)).ToHashSet(),
            SketchRasterizer.GroundHistory(layoutJson).DistinctBy(move => move.Name).ToDictionary(move => move.Name, move => move.Kind));

    /// <summary>Paints the ground <paramref name="columns"/> state, bedrock left as it is, one part of the step a kind of move.</summary>
    /// <param name="world">The world painted.</param>
    /// <param name="log">Its record, which takes the step.</param>
    /// <param name="columns">The solid runs of its ground.</param>
    public void Paint(VoxelWorld world, WorldProvenance log, IEnumerable<ColumnSegment> columns)
    {
        var lastBy = new Dictionary<Column, string>();
        foreach (var step in log.Steps)
            if (step.Move is { } move && Kinds.TryGetValue(move, out var kind))
                foreach (var cell in step.Columns) lastBy[cell] = kind;

        var painted = new OrderedDictionary<string, List<LaidBlock>>();
        foreach (var (cell, laid) in SketchRasterizer.Courses(columns))
        {
            if (!lastBy.TryGetValue(cell, out var kind)) continue;
            if (kind == GroundKinds.Shapes && Overriding.Contains(cell)) kind = GroundKinds.Override;
            if (!painted.TryGetValue(kind, out var blocks)) painted[kind] = blocks = [];
            for (var y = laid.Lowest; y <= laid.Highest; y++)
                if (BlockRead.Of(world, cell.X, y, cell.Z).Id is not (Blocks.Air or Blocks.Bedrock))
                    blocks.Add(new LaidBlock(cell.X, y, cell.Z, Blocks.Wool, Colours[kind]));
        }
        Commit.Write(world, log, BuildOperations.Paint, new PieceId(PieceKinds.Paint, "moves", 0), [],
            [.. painted.Select(part => ((string?)part.Key, (IReadOnlyList<LaidBlock>)part.Value))]);
    }
}
