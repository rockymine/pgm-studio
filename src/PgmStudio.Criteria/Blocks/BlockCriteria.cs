using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged block by block over a built world and the record of who laid each block.</summary>
public static class BlockCriteria
{
    /// <summary>The top block of the ground was laid by a theme the map states or by a paint rule.</summary>
    public static readonly Criterion GroundPainted = Block("ground painted",
        "The top block of the ground was laid by a theme the map states or by a paint rule.", "groundPainted") with { Against = Other.AnyOf([PieceKinds.Paint, PieceKinds.Path]), Fix = "For example, add a paint rule with a material for the unpainted ground to a theme of the map." };

    /// <summary>Bedrock stands only where a piece's kind and part allow it, or as the world's floor.</summary>
    public static readonly Criterion BedrockWhereAllowed = Block("bedrock where allowed",
        "Bedrock stands only where a piece's kind and part allow it, or as the world's floor.", "bedrockWhereAllowed") with
    {
        Against = Other.AnyOf(Subject.Each(PieceKinds.Enclosure), Subject.Each(PieceKinds.Wall, StampParts.Wall),
            Subject.Each(PieceKinds.WoolMonument, StampParts.Pedestal), Subject.Each(PieceKinds.WoolMonument, StampParts.Plate),
            Subject.Each(PieceKinds.Destroyable, StampParts.Plate), Subject.Each(PieceKinds.Destroyable, StampParts.Core),
            Subject.Each(PieceKinds.Core, StampParts.Plate), Subject.Each(PieceKinds.Observer, StampParts.Floor),
            Subject.Each(PieceKinds.Observer, StampParts.Holders)),
            Fix = "For example, change the bedrock in the material to stone.",
        };

    /// <summary>A surfacing block, grass or podzol among them, tops its ground and lies on no other.</summary>
    public static readonly Criterion SurfaceOneCourse = Block("surface one course",
        "A surfacing block, grass or podzol among them, lies on no other and has only plants, leaves and snow over it.", "surfaceOneCourse") with { Fix = "For example, add a depth mask with `to` 1 to the paint rule that lays the grass or podzol." };

    /// <summary>No side of the ground shows ice on top of snow.</summary>
    public static readonly Criterion IceOffSnow = Block("ice off snow", "No side of the ground shows ice with snow under it.", "iceOffSnow") with { Fix = "For example, lay stone under the ice in place of snow." };

    /// <summary>Ice lies in sheets and not as single blocks among stone.</summary>
    public static readonly Criterion IceTogether = Block("ice together",
        "At least half of the ice in the ground lies in patches with more blocks than stone at their sides.", "iceTogether") with { Fix = "For example, raise the `scale` of the noise mask that lays the ice, so that the ice lies in larger patches." };

    /// <summary>No bedrock is seen, save the floor's sides, an enclosure's underside and parts allowed to show it.</summary>
    public static readonly Criterion BedrockHidden = Block("bedrock hidden",
        "No bedrock is seen, save the floor's sides, an enclosure's underside, approach walls, pedestals and observer stands.", "bedrockHidden") with
    {
        Against = Other.AnyOf(Subject.Each(PieceKinds.Wall, StampParts.Wall), Subject.Each(PieceKinds.WoolMonument, StampParts.Pedestal),
            Subject.Each(PieceKinds.Observer, StampParts.Floor), Subject.Each(PieceKinds.Observer, StampParts.Holders),
            Subject.Each(PieceKinds.Enclosure) with { Face = new BlockStep(0, -1, 0) }),
            Fix = "For example, cover the face that shows bedrock with ground.",
        };

    /// <summary>A fluid faces air only over the void or where it falls to fluid below.</summary>
    public static readonly Criterion FluidHeld = Block("fluid held",
        "A fluid faces air only over the void or where it falls to fluid below.", "fluidHeld") with { Fix = "For example, raise the ground beside the fluid to the height of its surface." };

    /// <summary>A fluid block meets another fluid block along a face.</summary>
    public static readonly Criterion FluidNotAlone = Block("fluid not alone",
        "A fluid block meets another fluid block along a face.", "fluidJoined") with { Fix = "For example, widen the pool until each fluid block meets another fluid block." };

    /// <summary>A torch has something that holds it: a top under it or a wall beside it.</summary>
    public static readonly Criterion TorchHeld = Block("torch held",
        "A torch hangs on an opaque full block, or stands on one, glass, a fence or a wall.", "torchHeld") with { Fix = "For example, move the torch onto the top of a full block." };

    /// <summary>Every block criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [GroundPainted, BedrockWhereAllowed, SurfaceOneCourse, IceOffSnow, IceTogether, BedrockHidden, FluidHeld, FluidNotAlone, TorchHeld];

    private static Criterion Block(string name, string asks, string reads) =>
        Criterion.Complaint(name, CriteriaGroups.Blocks, asks, Subject.Map, reads) with { Grain = Grain.Block };
}
