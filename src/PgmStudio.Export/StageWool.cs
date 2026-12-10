using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>A built world's ground repainted in one wool per kind of stage that laid it: each column of the laid
/// ground takes the wool of the last stage of the ground's history the build record files it under
/// (<see cref="SketchRasterizer.Layings"/>), over every solid block of its run but bedrock. A column the drawn
/// shapes laid under an override shape takes the override's wool.</summary>
public static class StageWool
{
    /// <summary>The wool colour each kind of stage paints in.</summary>
    public static readonly IReadOnlyDictionary<string, int> Colours = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        [GroundLayings.Shapes] = 0,      // white
        [GroundLayings.Mesh] = 5,        // lime
        [GroundLayings.Loft] = 1,        // orange
        [GroundLayings.Crest] = 14,      // red
        [GroundLayings.Road] = 8,        // light grey
        [GroundLayings.Cliff] = 15,      // black
        [GroundLayings.Place] = 4,       // yellow
        [GroundLayings.Override] = 2,    // magenta
        [GroundLayings.Modifier] = 10,   // purple
        [GroundLayings.Fix] = 6,         // pink
        [GroundLayings.Room] = 9,        // cyan
        [GroundLayings.Enclosure] = 12,  // brown
    };

    /// <summary>Repaint <paramref name="built"/>'s ground, laid from <paramref name="layoutJson"/>, by the stage
    /// that laid each column, and answer each column with the kind it was painted for.</summary>
    public static IReadOnlyDictionary<(int X, int Z), string> Paint(BuiltWorld built, string layoutJson)
    {
        var layings = SketchRasterizer.Layings(layoutJson);
        var overridden = SketchRasterizer.ShapeScopeOwners(layoutJson, shape => shape.Role is null && shape.Override)
            .Keys.Select(cell => (cell.X, cell.Z)).ToHashSet();
        var lastBy = new Dictionary<(int X, int Z), string>();
        IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)>? ground = null;
        foreach (var step in built.Provenance.Steps)
        {
            if (step.Stage == "ground") { ground = step.Spans; break; }
            if (!layings.TryGetValue(step.Stage, out var kind)) continue;
            foreach (var cell in step.Spans.Keys) lastBy[cell] = kind;
        }

        var painted = new Dictionary<(int X, int Z), string>();
        foreach (var (cell, span) in ground ?? new Dictionary<(int X, int Z), (int Floor, int TopCourse)>())
        {
            if (!lastBy.TryGetValue(cell, out var kind)) continue;
            if (kind == GroundLayings.Shapes && overridden.Contains(cell)) kind = GroundLayings.Override;
            var colour = Colours[kind];
            for (var y = span.TopCourse; y >= Math.Max(0, span.Floor); y--)
            {
                var id = built.World.GetBlock(cell.X, y, cell.Z).Id;
                if (id is 0 or Blocks.Bedrock) continue;
                built.World.SetBlock(cell.X, y, cell.Z, Blocks.Wool, colour);
            }
            painted[cell] = kind;
        }
        return painted;
    }
}
