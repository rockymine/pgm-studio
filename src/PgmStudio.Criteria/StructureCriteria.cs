using PgmStudio.Build.Sketch;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria a structure drawn as a solid is judged by: it shows a material of its own, not the ground's.</summary>
public static class StructureCriteria
{
    /// <summary>A solid shows no more than GroundShare of its faces in a theme that paints ground.</summary>
    public static readonly Criterion StructureOwnMaterial = Criterion.Complaint("structureOwnMaterial",
        "A solid shows no more than GroundShare of its faces in a theme that paints ground.", StageNames.Shape, null,
        new Limit(nameof(GroundShare), GroundShare, "share"));

    /// <summary>The most of a solid's faces that may carry the ground's theme or blocks.</summary>
    public const double GroundShare = 0.5;

    /// <summary>Every structure criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [StructureOwnMaterial];

    /// <summary>Every solid the layout draws, judged on the blocks it shows to the air.</summary>
    public static IReadOnlyList<Judgement> Judge(VoxelWorld world, WorldProvenance record, SketchLayout? layout)
    {
        var solids = SketchLayout.Stack(layout)
            .SelectMany(layer => layer.Shapes.Where(shape => layer.Id != SketchLayer.GroundId || SketchSolids.Is(shape)))
            .Where(shape => shape.Operation == ShapeOperations.Add).Select(shape => shape.Id).Distinct().ToList();
        var footprints = solids.ToDictionary(id => id, id => record.ColumnsOf((StageNames.Shape, id)).ToHashSet());
        var held = footprints.Values.SelectMany(cells => cells).ToHashSet();
        var groundThemes = record.Steps
            .Where(step => step.Kind == BuildStepKinds.Paint && step.Thing is { } thing && !thing.StartsWith(Material, StringComparison.Ordinal)
                           && step.Courses.Keys.Any(cell => !held.Contains(cell)))
            .Select(step => step.Thing!).ToHashSet();
        var judged = new List<Judgement>();
        foreach (var id in solids)
        {
            var footprint = footprints[id];
            if (footprint.Count == 0) continue;
            var faces = 0;
            var shown = new List<(int X, int Y, int Z)>();
            foreach (var (x, z) in footprint)
                for (var y = 1; y < VoxelWorld.MaxHeight; y++)
                {
                    if (record.ClaimAt(x, y, z)?.Owner is not { } owner || owner.Identity != (StageNames.Shape, id)) continue;
                    var block = world.GetBlock(x, y, z);
                    if (block.Id == Blocks.Air || Cover.Faces(world, x, y, z, seen => seen == Blocks.Air).Count == 0) continue;
                    faces++;
                    var laid = record.LaidAt(x, y, z);
                    if (laid is { Kind: BuildStepKinds.Paint, Thing: { } theme } && groundThemes.Contains(theme)) shown.Add((x, y, z));
                }
            if (faces == 0) continue;
            var says = $"{shown.Count} of {faces} faces painted in a theme that paints ground";
            judged.Add(StructureOwnMaterial.Judged(id, shown.Count <= GroundShare * faces, shown, says));
        }
        return judged;
    }


    private const string Material = "material:";
}
