using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged block by block over a built world and the record of who laid each block.</summary>
public static class BlockCriteria
{
    /// <summary>The top block of the ground was laid by paint of a theme the map states.</summary>
    public static readonly Criterion GroundPainted = Block("groundPainted",
        "The top block of the ground was laid by paint of a theme the map states.", null);

    /// <summary>Bedrock stands only where a thing's kind and part allow it, or as the world's floor.</summary>
    public static readonly Criterion BedrockWhereAllowed = Block("bedrockWhereAllowed",
        "Bedrock stands only where a thing's kind and part allow it, or as the world's floor.", null);

    /// <summary>A surfacing block, grass or podzol among them, lies on no other surfacing block.</summary>
    public static readonly Criterion SurfaceOneCourse = Block("surfaceOneCourse",
        "A surfacing block, grass or podzol among them, lies on no other surfacing block.", null);

    /// <summary>Bedrock faces no air, save the floor's sides, an enclosure's underside and parts allowed to show it.</summary>
    public static readonly Criterion BedrockHidden = Block("bedrockHidden",
        "Bedrock faces no air, save the floor's sides, an enclosure's underside, approach walls, pedestals and observer stands.", "cover faces");

    /// <summary>A fluid faces air only over the void or where it falls to fluid below.</summary>
    public static readonly Criterion FluidHeld = Block("fluidHeld",
        "A fluid faces air only over the void or where it falls to fluid below.", "cover faces");

    /// <summary>A fluid block meets another fluid block along a face.</summary>
    public static readonly Criterion FluidNotAlone = Block("fluidNotAlone",
        "A fluid block meets another fluid block along a face.", "cover faces");

    /// <summary>Every block criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [GroundPainted, BedrockWhereAllowed, SurfaceOneCourse, BedrockHidden, FluidHeld, FluidNotAlone];

    /// <summary>The kinds and parts bedrock may be laid in; a null part allows every part of the kind.</summary>
    public static readonly IReadOnlyList<(string Kind, string? Part)> BedrockAllowed =
    [
        (PieceKinds.Enclosure, null),
        (PieceKinds.Wall, StampParts.Wall),
        (PieceKinds.WoolMonument, StampParts.Pedestal),
        (PieceKinds.WoolMonument, StampParts.Plate),
        (PieceKinds.Destroyable, StampParts.Plate),
        (PieceKinds.Destroyable, StampParts.Core),
        (PieceKinds.Core, StampParts.Plate),
        (PieceKinds.Observer, StampParts.Floor),
        (PieceKinds.Observer, StampParts.Holders),
    ];

    /// <summary>The kinds and parts whose bedrock may face the air: approach walls, pedestals and observer stands.</summary>
    public static readonly IReadOnlyList<(string Kind, string? Part)> BedrockShown =
    [
        (PieceKinds.Wall, StampParts.Wall),
        (PieceKinds.WoolMonument, StampParts.Pedestal),
        (PieceKinds.Observer, StampParts.Floor),
        (PieceKinds.Observer, StampParts.Holders),
    ];

    /// <summary>Every block criterion judged over every column the record holds.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        if (space is not { World: { } world, Record: var record }) return [];
        var faults = All.ToDictionary(criterion => criterion, _ => new List<(int X, int Y, int Z)>());
        foreach (var (x, z) in record.Every.Select(entry => entry.Cell).Distinct().OrderBy(cell => cell.Z).ThenBy(cell => cell.X))
        {
            var topSeen = false;
            for (var y = VoxelWorld.MaxHeight - 1; y >= 0; y--)
            {
                var (id, data) = world.GetBlock(x, y, z);
                if (id == Blocks.Air) continue;
                var block = record.BlockAt(x, y, z);
                var kind = block?.Piece.Kind;
                if (!topSeen && y > 0 && block is { Piece.OfTheGround: true, Laid.Stage: BuildStages.Ground }
                    && block.Value.Coloured?.Piece is not { Kind: PieceKinds.Paint, Unit: not PieceDefaults.Theme })
                    faults[GroundPainted].Add((x, y, z));
                topSeen = true;
                if (id == Blocks.Bedrock && !(y == 0 && block is null or { Piece.OfTheGround: true })
                    && !BedrockAllowed.Any(allowed => kind == allowed.Kind && (allowed.Part is null || block?.Part == allowed.Part)))
                    faults[BedrockWhereAllowed].Add((x, y, z));
                if (id == Blocks.Bedrock && Shows(world, x, y, z, below: kind != PieceKinds.Enclosure)
                    && !BedrockShown.Any(shown => kind == shown.Kind && (shown.Part is null || block?.Part == shown.Part)))
                    faults[BedrockHidden].Add((x, y, z));
                if (y > 0 && Blocks.Is(id, BlockTag.Liquid))
                {
                    if (Open(world, record, x, y, z)) faults[FluidHeld].Add((x, y, z));
                    if (Cover.Faces(world, x, y, z, id => Blocks.Is(id, BlockTag.Liquid)).Count == 0)
                        faults[FluidNotAlone].Add((x, y, z));
                }
                if (y > 0 && Blocks.Is(id, data, BlockTag.Surfacing) && world.GetBlock(x, y - 1, z) is var (below, belowData)
                    && Blocks.Is(below, belowData, BlockTag.Surfacing))
                    faults[SurfaceOneCourse].Add((x, y - 1, z));
            }
        }
        return [.. All.Select(criterion => criterion.Judged(Subject.Map, faults[criterion].Count == 0, faults[criterion]))];
    }

    private static Criterion Block(string name, string asks, string? reads) =>
        Criterion.Complaint(name, CriteriaGroups.Blocks, asks, Subject.Map, reads) with { Grain = Grain.Block };

    private static bool Open(VoxelWorld world, WorldProvenance record, int x, int y, int z) =>
        Cover.Faces(world, x, y, z, id => id == Blocks.Air).Where(face => face.Y <= 0).Any(face =>
        {
            var (besideX, besideY, besideZ) = (x + face.X, y + face.Y, z + face.Z);
            return !Extent.Void(world, record, besideX, besideZ)
                && (face.Y < 0 || besideY == 0 || !Blocks.Is(world.GetBlock(besideX, besideY - 1, besideZ).Id, BlockTag.Liquid));
        });

    private static bool Shows(VoxelWorld world, int x, int y, int z, bool below) =>
        Cover.Faces(world, x, y, z, id => id == Blocks.Air).Any(face => face.Y > 0 || (y > 0 && (face.Y == 0 || below)));
}
