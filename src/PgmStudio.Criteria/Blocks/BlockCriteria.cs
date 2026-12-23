using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged block by block over a built world and the record of who laid each block.</summary>
public static class BlockCriteria
{
    /// <summary>The top block of the ground was laid by paint of a theme the map states.</summary>
    public static readonly Criterion GroundPainted = Block("ground painted",
        "The top block of the ground was laid by paint of a theme the map states.", "groundPainted");

    /// <summary>Bedrock stands only where a thing's kind and part allow it, or as the world's floor.</summary>
    public static readonly Criterion BedrockWhereAllowed = Block("bedrock where allowed",
        "Bedrock stands only where a thing's kind and part allow it, or as the world's floor.", "bedrockWhereAllowed");

    /// <summary>A surfacing block, grass or podzol among them, tops its ground and lies on no other.</summary>
    public static readonly Criterion SurfaceOneCourse = Block("surface one course",
        "A surfacing block, grass or podzol among them, lies on no other and has only plants, leaves and snow over it.", "surfaceOneCourse");

    /// <summary>No side of the ground shows ice between snow and another block.</summary>
    public static readonly Criterion IceOffSnow = Block("ice off snow", "No side of the ground shows a layer of ice between snow and another block over it.", "iceOffSnow");

    /// <summary>Ice lies in sheets and not as single blocks among stone.</summary>
    public static readonly Criterion IceTogether = Block("ice together",
        "At least half of the ice in the ground lies in patches with more blocks than stone at their sides.", "iceTogether");

    /// <summary>Bedrock faces no air, save the floor's sides, an enclosure's underside and parts allowed to show it.</summary>
    public static readonly Criterion BedrockHidden = Block("bedrock hidden",
        "Bedrock faces no air, save the floor's sides, an enclosure's underside, approach walls, pedestals and observer stands.", "bedrockHidden");

    /// <summary>A fluid faces air only over the void or where it falls to fluid below.</summary>
    public static readonly Criterion FluidHeld = Block("fluid held",
        "A fluid faces air only over the void or where it falls to fluid below.", "fluidHeld");

    /// <summary>A fluid block meets another fluid block along a face.</summary>
    public static readonly Criterion FluidNotAlone = Block("fluid not alone",
        "A fluid block meets another fluid block along a face.", "fluidJoined");

    /// <summary>Every block criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [GroundPainted, BedrockWhereAllowed, SurfaceOneCourse, IceOffSnow, IceTogether, BedrockHidden, FluidHeld, FluidNotAlone];

    private static Criterion Block(string name, string asks, string reads) =>
        Criterion.Complaint(name, CriteriaGroups.Blocks, asks, Subject.Map, reads) with { Grain = Grain.Block };
}
