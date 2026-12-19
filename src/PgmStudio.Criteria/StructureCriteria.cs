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
    /// <summary>A solid shows no more than GroundShare of its faces in the ground's theme or blocks.</summary>
    public static readonly Criterion StructureOwnMaterial = Criterion.Complaint("structureOwnMaterial",
        "A solid shows no more than GroundShare of its faces in the ground's theme or blocks.", StageNames.Shape, null,
        new Limit(nameof(GroundShare), GroundShare, "share"));

    /// <summary>The most of a solid's faces that may carry the ground's theme or blocks.</summary>
    public const double GroundShare = 0.5;

    /// <summary>How far round a solid's footprint the ground's blocks are read.</summary>
    public const int Around = 3;

    /// <summary>Every structure criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [StructureOwnMaterial];

    /// <summary>Every solid the layout draws, judged on the blocks it shows to the air.</summary>
    /// <param name="surface">The course each column's ground tops at.</param>
    public static IReadOnlyList<Judgement> Judge(VoxelWorld world, WorldProvenance record, SketchLayout? layout,
                                                 IReadOnlyDictionary<(int X, int Z), int> surface)
    {
        var solids = SketchLayout.Stack(layout).SelectMany(layer => layer.Shapes).Where(SketchSolids.Is)
            .Select(shape => shape.Id).Distinct().ToList();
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
            var groundBlocks = Ring(footprint, held, surface)
                .SelectMany(cell => Enumerable.Range(1, 3).Select(depth => world.GetBlock(cell.X, surface[cell] - depth, cell.Z)))
                .Where(block => block.Id != Blocks.Air).ToHashSet();
            var (faces, themed, alike) = (0, 0, 0);
            var shown = new List<(int X, int Y, int Z)>();
            foreach (var (x, z) in footprint)
                for (var y = 1; y < VoxelWorld.MaxHeight; y++)
                {
                    if (record.ClaimAt(x, y, z)?.Owner is not { } owner || owner.Identity != (StageNames.Shape, id)) continue;
                    var block = world.GetBlock(x, y, z);
                    if (block.Id == Blocks.Air || Cover.Faces(world, x, y, z, seen => seen == Blocks.Air).Count == 0) continue;
                    faces++;
                    var laid = record.LaidAt(x, y, z);
                    var terrain = laid is { Kind: BuildStepKinds.Paint, Thing: { } theme } && groundThemes.Contains(theme);
                    if (terrain) themed++;
                    else if (groundBlocks.Contains(block)) alike++;
                    if (terrain || groundBlocks.Contains(block)) shown.Add((x, y, z));
                }
            if (faces == 0) continue;
            var says = $"{themed} of {faces} faces painted in a ground theme, {alike} more in the blocks of the ground around it";
            judged.Add(StructureOwnMaterial.Judged(id, shown.Count <= GroundShare * faces, shown, says));
        }
        return judged;
    }

    private const string Material = "material:";

    private static IEnumerable<(int X, int Z)> Ring(HashSet<(int X, int Z)> footprint, HashSet<(int X, int Z)> held,
                                                   IReadOnlyDictionary<(int X, int Z), int> surface) =>
        footprint.SelectMany(cell => Enumerable.Range(-Around, 2 * Around + 1)
                .SelectMany(dx => Enumerable.Range(-Around, 2 * Around + 1).Select(dz => (X: cell.X + dx, Z: cell.Z + dz))))
            .Distinct().Where(cell => !held.Contains(cell) && surface.ContainsKey(cell));
}
