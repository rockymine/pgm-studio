using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged block by block over a built world and the record of who laid each block.</summary>
public static class BlockCriteria
{
    /// <summary>The top block of the ground was laid by paint of a theme the map states.</summary>
    public static readonly Criterion GroundPainted = Criterion.Complaint("groundPainted",
        "The top block of the ground was laid by paint of a theme the map states.", ThingKinds.Ground, null);

    /// <summary>Bedrock stands only where a thing's kind and part allow it, or as the world's floor.</summary>
    public static readonly Criterion BedrockWhereAllowed = Criterion.Complaint("bedrockWhereAllowed",
        "Bedrock stands only where a thing's kind and part allow it, or as the world's floor.", null, null);

    /// <summary>A surfacing block, grass or podzol among them, lies on no other surfacing block.</summary>
    public static readonly Criterion SurfaceOneCourse = Criterion.Complaint("surfaceOneCourse",
        "A surfacing block, grass or podzol among them, lies on no other surfacing block.", null, null);

    /// <summary>Bedrock faces no air, save the floor's sides, an enclosure's underside and parts allowed to show it.</summary>
    public static readonly Criterion BedrockHidden = Criterion.Complaint("bedrockHidden",
        "Bedrock faces no air, save the floor's sides, an enclosure's underside, approach walls, pedestals and observer stands.", null, null);

    /// <summary>A fluid faces air only over the void or where it falls to fluid below.</summary>
    public static readonly Criterion FluidHeld = Criterion.Complaint("fluidHeld",
        "A fluid faces air only over the void or where it falls to fluid below.", null, null);

    /// <summary>A fluid block meets another fluid block along a face.</summary>
    public static readonly Criterion FluidNotAlone = Criterion.Complaint("fluidNotAlone",
        "A fluid block meets another fluid block along a face.", null, null);

    /// <summary>Every block criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [GroundPainted, BedrockWhereAllowed, SurfaceOneCourse, BedrockHidden, FluidHeld, FluidNotAlone];

    /// <summary>The kinds and parts bedrock may be laid in; a null part allows every part of the kind.</summary>
    public static readonly IReadOnlyList<(string Kind, string? Part)> BedrockAllowed =
    [
        (ThingKinds.Enclosure, null),
        (ThingKinds.Wall, StructureStamper.WallPart),
        (ThingKinds.WoolMonument, MonumentStamper.PedestalPart),
        (ThingKinds.WoolMonument, StructureStamper.PlatePart),
        (ThingKinds.Destroyable, StructureStamper.PlatePart),
        (ThingKinds.Destroyable, ObjectiveStamper.CorePart),
        (ThingKinds.Core, StructureStamper.PlatePart),
        (ThingKinds.Observer, ObserverStandStamper.FloorPart),
        (ThingKinds.Observer, ObserverStandStamper.HoldersPart),
    ];

    /// <summary>The kinds and parts whose bedrock may face the air: approach walls, pedestals and observer stands.</summary>
    public static readonly IReadOnlyList<(string Kind, string? Part)> BedrockShown =
    [
        (ThingKinds.Wall, StructureStamper.WallPart),
        (ThingKinds.WoolMonument, MonumentStamper.PedestalPart),
        (ThingKinds.Observer, ObserverStandStamper.FloorPart),
        (ThingKinds.Observer, ObserverStandStamper.HoldersPart),
    ];

    /// <summary>Every block criterion judged over every column the record holds.</summary>
    public static IReadOnlyList<Judgement> Judge(VoxelWorld world, WorldProvenance record)
    {
        var faults = All.ToDictionary(criterion => criterion, _ => new List<(int X, int Y, int Z)>());
        foreach (var (x, z) in record.Every.Select(entry => entry.Cell).Distinct().OrderBy(cell => cell.Z).ThenBy(cell => cell.X))
        {
            var topSeen = false;
            for (var y = VoxelWorld.MaxHeight - 1; y >= 0; y--)
            {
                var (id, data) = world.GetBlock(x, y, z);
                if (id == Blocks.Air) continue;
                var claim = record.ClaimAt(x, y, z);
                if (!topSeen && y > 0 && claim is { OfTheGround: true } && record.LaidAt(x, y, z) is not { Kind: BuildStepKinds.Paint, Thing: not CellPaint.DefaultName })
                    faults[GroundPainted].Add((x, y, z));
                topSeen = true;
                if (id == Blocks.Bedrock && !(y == 0 && claim is null or { OfTheGround: true })
                    && !BedrockAllowed.Any(allowed => claim?.Owner?.Kind == allowed.Kind && (allowed.Part is null || claim?.Part == allowed.Part)))
                    faults[BedrockWhereAllowed].Add((x, y, z));
                if (id == Blocks.Bedrock && Shows(world, x, y, z, below: claim?.Owner?.Kind != ThingKinds.Enclosure)
                    && !BedrockShown.Any(shown => claim?.Owner?.Kind == shown.Kind && (shown.Part is null || claim?.Part == shown.Part)))
                    faults[BedrockHidden].Add((x, y, z));
                if (y > 0 && BlockRoles.IsLiquid(id))
                {
                    if (Open(world, x, y, z)) faults[FluidHeld].Add((x, y, z));
                    if (!Faces.Any(face => BlockRoles.IsLiquid(world.GetBlock(x + face.X, y + face.Y, z + face.Z).Id)))
                        faults[FluidNotAlone].Add((x, y, z));
                }
                if (y > 0 && BlockRoles.IsSurfacing(id, data) && world.GetBlock(x, y - 1, z) is var (below, belowData)
                    && BlockRoles.IsSurfacing(below, belowData))
                    faults[SurfaceOneCourse].Add((x, y - 1, z));
            }
        }
        return [.. All.Select(criterion => criterion.Judged("map", faults[criterion].Count == 0, faults[criterion]))];
    }

    private static readonly (int X, int Y, int Z)[] Faces = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    private static bool Open(VoxelWorld world, int x, int y, int z) =>
        Faces.Where(face => face.Y <= 0).Any(face =>
        {
            var (besideX, besideY, besideZ) = (x + face.X, y + face.Y, z + face.Z);
            return world.GetBlock(besideX, besideY, besideZ).Id == Blocks.Air
                && world.GetBlock(besideX, 0, besideZ).Id != Blocks.Air
                && (face.Y < 0 || besideY == 0 || !BlockRoles.IsLiquid(world.GetBlock(besideX, besideY - 1, besideZ).Id));
        });

    private static bool Shows(VoxelWorld world, int x, int y, int z, bool below) =>
        (y + 1 < VoxelWorld.MaxHeight && world.GetBlock(x, y + 1, z).Id == Blocks.Air)
        || (y > 0 && ((below && world.GetBlock(x, y - 1, z).Id == Blocks.Air) || world.GetBlock(x + 1, y, z).Id == Blocks.Air
            || world.GetBlock(x - 1, y, z).Id == Blocks.Air || world.GetBlock(x, y, z + 1).Id == Blocks.Air
            || world.GetBlock(x, y, z - 1).Id == Blocks.Air));
}
