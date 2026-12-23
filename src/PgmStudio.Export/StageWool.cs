using PgmStudio.Build.Builder;
using PgmStudio.Build.Lay;
using PgmStudio.Measures;
using PgmStudio.World;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export;

/// <summary>Repaints a built ground in one wool per kind of the move that laid each column last.</summary>
public static class StageWool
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

    /// <summary>Repaint <paramref name="built"/>'s ground, laid from <paramref name="layoutJson"/>, by the stage
    /// that laid each column, and answer each column with the kind it was painted for.</summary>
    public static IReadOnlyDictionary<(int X, int Z), string> Paint(BuiltWorld built, string layoutJson)
    {
        var overridden = SketchRasterizer.ShapeScopeOwners(layoutJson, shape => shape.Role is null && shape.Override)
            .Keys.Select(cell => (cell.X, cell.Z)).ToHashSet();
        var lastBy = new Dictionary<(int X, int Z), string>();
        foreach (var move in built.Moves ?? [])
            foreach (var cell in move.Columns) lastBy[cell] = move.Kind;

        var painted = new Dictionary<(int X, int Z), string>();
        foreach (var (cell, laid) in SketchRasterizer.Courses(built.Columns ?? []))
        {
            if (!lastBy.TryGetValue(cell, out var kind)) continue;
            if (kind == GroundKinds.Shapes && overridden.Contains(cell)) kind = GroundKinds.Override;
            var colour = Colours[kind];
            for (var y = laid.Highest; y >= laid.Lowest; y--)
            {
                if (BlockRead.Of(built.World, cell.X, y, cell.Z).Id is Blocks.Air or Blocks.Bedrock) continue;
                built.World.SetBlock(cell.X, y, cell.Z, Blocks.Wool, colour);
            }
            painted[cell] = kind;
        }
        return painted;
    }
}
