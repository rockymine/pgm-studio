using PgmStudio.World;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export;

/// <summary>A built world's ground repainted in one wool per kind of stage that laid it: each column of the laid
/// ground takes the wool of the kind of the last step of the ground's history the build record files it under
/// (<see cref="BuildStep.Kind"/>), over every solid block of its run but bedrock. A column the drawn
/// shapes laid under an override shape takes the override's wool.</summary>
public static class StageWool
{
    /// <summary>The wool colour each kind of stage paints in.</summary>
    public static readonly IReadOnlyDictionary<string, int> Colours = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        [BuildStepKinds.Shapes] = 0,      // white
        [BuildStepKinds.Mesh] = 5,        // lime
        [BuildStepKinds.Loft] = 1,        // orange
        [BuildStepKinds.Crest] = 14,      // red
        [BuildStepKinds.Road] = 8,        // light grey
        [BuildStepKinds.Cliff] = 15,      // black
        [BuildStepKinds.Place] = 4,       // yellow
        [BuildStepKinds.Override] = 2,    // magenta
        [BuildStepKinds.Modifier] = 10,   // purple
        [BuildStepKinds.Fix] = 6,         // pink
        [BuildStepKinds.Seat] = 11,       // Minecraft wool: blue
        [BuildStepKinds.Room] = 9,        // cyan
        [BuildStepKinds.Enclosure] = 12,  // brown
    };

    /// <summary>Repaint <paramref name="built"/>'s ground, laid from <paramref name="layoutJson"/>, by the stage
    /// that laid each column, and answer each column with the kind it was painted for.</summary>
    public static IReadOnlyDictionary<(int X, int Z), string> Paint(BuiltWorld built, string layoutJson)
    {
        var overridden = SketchRasterizer.ShapeScopeOwners(layoutJson, shape => shape.Role is null && shape.Override)
            .Keys.Select(cell => (cell.X, cell.Z)).ToHashSet();
        var lastBy = new Dictionary<(int X, int Z), string>();
        foreach (var step in built.Provenance.Steps.TakeWhile(step => step.Kind != BuildStepKinds.Ground).Where(step => step.OfTheGround))
            foreach (var cell in step.Columns) lastBy[cell] = step.Kind;

        var painted = new Dictionary<(int X, int Z), string>();
        foreach (var (cell, laid) in SketchRasterizer.Courses(built.Columns ?? []))
        {
            if (!lastBy.TryGetValue(cell, out var kind)) continue;
            if (kind == BuildStepKinds.Shapes && overridden.Contains(cell)) kind = BuildStepKinds.Override;
            var colour = Colours[kind];
            for (var y = laid.Highest; y >= laid.Lowest; y--)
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
