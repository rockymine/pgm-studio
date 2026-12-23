using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged block by block over a built world and the record of who laid each block.</summary>
public static class BlockCriteria
{
    /// <summary>The top block of the ground was laid by paint of a theme the map states.</summary>
    public static readonly Criterion GroundPainted = Block("groundPainted",
        "The top block of the ground was laid by paint of a theme the map states.", "groundPainted");

    /// <summary>Bedrock stands only where a thing's kind and part allow it, or as the world's floor.</summary>
    public static readonly Criterion BedrockWhereAllowed = Block("bedrockWhereAllowed",
        "Bedrock stands only where a thing's kind and part allow it, or as the world's floor.", "bedrockWhereAllowed");

    /// <summary>A surfacing block, grass or podzol among them, tops the ground that laid it and lies on no other.</summary>
    public static readonly Criterion SurfaceOneCourse = Block("surfaceOneCourse",
        "A surfacing block, grass or podzol among them, tops the ground that laid it and lies on no other.", "surfaceOneCourse");

    /// <summary>Bedrock faces no air, save the floor's sides, an enclosure's underside and parts allowed to show it.</summary>
    public static readonly Criterion BedrockHidden = Block("bedrockHidden",
        "Bedrock faces no air, save the floor's sides, an enclosure's underside, approach walls, pedestals and observer stands.", "bedrockHidden");

    /// <summary>A fluid faces air only over the void or where it falls to fluid below.</summary>
    public static readonly Criterion FluidHeld = Block("fluidHeld",
        "A fluid faces air only over the void or where it falls to fluid below.", "fluidHeld");

    /// <summary>A fluid block meets another fluid block along a face.</summary>
    public static readonly Criterion FluidNotAlone = Block("fluidNotAlone",
        "A fluid block meets another fluid block along a face.", "fluidJoined");

    /// <summary>Every block criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [GroundPainted, BedrockWhereAllowed, SurfaceOneCourse, BedrockHidden, FluidHeld, FluidNotAlone];

    private static Criterion Block(string name, string asks, string reads) =>
        Criterion.Complaint(name, CriteriaGroups.Blocks, asks, Subject.Map, reads) with { Grain = Grain.Block };
}
