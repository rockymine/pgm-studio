namespace PgmStudio.Minecraft.Palette;

public static partial class Blocks
{
    /// <summary>One past the highest id a world can hold.</summary>
    public const int IdCount = 256;

    private const int DataCount = 16;

    private const int PlantUpperHalf = 8;

    private static readonly int[] KindBits = new int[IdCount];
    private static readonly BlockTag[] TagsById = new BlockTag[IdCount];
    private static readonly Block?[] ById = new Block?[IdCount];
    private static readonly Block?[] ByData = new Block?[IdCount * DataCount];
    private static readonly Dictionary<string, Block> ByName = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Block> ByMaterial = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Block> SlabByMaterial = [];
    private static readonly Dictionary<string, Block> StairByMaterial = [];
    private static readonly Dictionary<string, Block> WholeByMaterial = [];

    static Blocks()
    {
        Array.Fill(TagsById, Cube);
        foreach (var row in Rows)
        {
            var id = row.Fallback.Id;
            KindBits[id] = row.KindBits;
            TagsById[id] = row.Kinds.Aggregate(row.Fallback.Tags, (shared, kind) => shared & kind.Tags);
            ById[id] = row.Fallback;
            foreach (var block in row.Kinds) ByName.Add(block.Name, block);
            for (var data = 0; data < DataCount; data++)
                ByData[id * DataCount + data] = row.Kinds.FirstOrDefault(kind => kind.Data == KindOf(id, data)) ?? row.Fallback;
        }
        All = [.. Rows.SelectMany(row => row.Kinds)];
        foreach (var row in Rows) ByName.TryAdd(row.Fallback.Name, row.Fallback);
        foreach (var block in All)
        {
            ByMaterial.TryAdd(Spoken(block.Material), block);
            if (block.CutFrom is null) continue;
            if (block.Tags.HasFlag(BlockTag.Slab)) SlabByMaterial[block.CutFrom] = block;
            if (block.Tags.HasFlag(BlockTag.Stair)) StairByMaterial[block.CutFrom] = block;
            if (block.Tags.HasFlag(BlockTag.Full) && !block.Tags.HasFlag(BlockTag.DoubleSlab)) WholeByMaterial.TryAdd(block.CutFrom, block);
        }
    }

    /// <summary>Every block with every kind its data picks, by id and then data.</summary>
    public static IReadOnlyList<Block> All { get; }

    /// <summary>The entry of a block; negative data asks for its family, and an id outside the catalogue answers null.</summary>
    public static Block? At(int id, int data) =>
        (uint)id >= IdCount ? null : data < 0 ? ById[id] : ByData[id * DataCount + (data & (DataCount - 1))];

    /// <summary>The ids that carry any of <paramref name="tags"/> in every kind.</summary>
    public static IEnumerable<int> Ids(BlockTag tags) => Rows.Select(row => row.Fallback.Id).Where(id => Is(id, tags));

    /// <summary>Whether every kind of the id carries any of <paramref name="tags"/>.</summary>
    public static bool Is(int id, BlockTag tags) => ((uint)id < IdCount ? TagsById[id] : Cube) is var own && (own & tags) != 0;

    /// <summary>Whether the block carries any of <paramref name="tags"/>.</summary>
    public static bool Is(int id, int data, BlockTag tags) => ((At(id, data)?.Tags ?? Cube) & tags) != 0;

    /// <summary>Whether grass dies under the id: a full block that is no leaves and no snow.</summary>
    public static bool Smothers(int id) => id != SnowBlock && Is(id, BlockTag.Full) && !Is(id, BlockTag.Leaves);

    /// <summary>What the data of the id states beyond its kind.</summary>
    public static DataMeaning MeaningOf(int id) => (uint)id < IdCount && ById[id] is { } block ? block.Meaning : DataMeaning.None;

    /// <summary>The data with only the bits that pick the kind; direction, half, growth and power are gone.</summary>
    public static int KindOf(int id, int data)
    {
        if (data <= 0 || (uint)id >= IdCount) return 0;
        var kind = data & KindBits[id];
        return id switch
        {
            QuartzBlock => Math.Min(data & (DataCount - 1), 2),
            DoublePlant when (data & PlantUpperHalf) != 0 => PlantUpperHalf,
            _ => kind,
        };
    }

    /// <summary>Whether the data of the id picks between kinds.</summary>
    public static bool HasKinds(int id) => (uint)id < IdCount && KindBits[id] != 0;

    /// <summary>The game's name of a block.</summary>
    public static string Name(int id, int data) => At(id, data)?.Name ?? $"Block {id}";

    /// <summary>The block of a game name, letter case aside, or null; a family's name answers the family.</summary>
    public static Block? Named(string name) => ByName.GetValueOrDefault(name.Trim());

    /// <summary>Whether a player on foot is stopped by the block; water stops one, for it is swum.</summary>
    public static bool InTheWay(int id) => id != Air && !Is(id, BlockTag.Passed);

    /// <summary>Whether a player's hand stops at the block: every block with a shape to click, glass and panes too.</summary>
    public static bool StopsHand(int id) => id != Air && id != Fire && !Is(id, BlockTag.Liquid);

    /// <summary>Whether a block covers the ground and a player walks through it: a plant or a snow layer, no vine.</summary>
    public static bool IsGroundCover(int id) => id == SnowLayer || (Is(id, BlockTag.Growing) && Is(id, BlockTag.Passed) && !Is(id, BlockTag.Climbable));

    /// <summary>Whether the block is the terrain itself: not air, liquid, built, or standing on the ground.</summary>
    public static bool IsNaturalGround(int id) =>
        id != Air && !Is(id, BlockTag.OnGround | BlockTag.Built | BlockTag.Liquid);

    /// <summary>The material a block is cut from; a block that comes in one shape is its own.</summary>
    public static string CutFrom(int id, int data) => At(id, Math.Max(data, 0))?.CutFrom ?? $"{id}:{KindOf(id, data)}";

    /// <summary>Whether two blocks are cut from one material.</summary>
    public static bool SameMaterial(int id, int data, int otherId, int otherData) =>
        CutFrom(id, data) == CutFrom(otherId, otherData);

    /// <summary>The single slab cut from the material of a block, or null.</summary>
    public static (int Id, int Data)? SlabOf(int id, int data) =>
        SlabByMaterial.TryGetValue(CutFrom(id, data), out var slab) ? (slab.Id, slab.Data) : null;

    /// <summary>The stair cut from the material of a block, or null.</summary>
    public static int? StairOf(int id, int data) => StairByMaterial.GetValueOrDefault(CutFrom(id, data))?.Id;

    /// <summary>The whole block a stair or a single slab is cut from, or null where cutting it gives another block.</summary>
    public static (int Id, int Data)? WholeOf(int id, int data)
    {
        if (!WholeByMaterial.TryGetValue(CutFrom(id, data), out var whole)) return null;
        var cut = Is(id, data, BlockTag.Stair) ? StairOf(whole.Id, whole.Data) == id : SlabOf(whole.Id, whole.Data) == (id, KindOf(id, data));
        return cut ? (whole.Id, whole.Data) : null;
    }

    /// <summary>The items a world of these ids can yield that build nothing, each once.</summary>
    public static List<string> NonBuildingDrops(IEnumerable<int> ids) =>
        [.. ids.SelectMany(id => At(id, 0)?.Drops ?? []).Distinct()];
}
