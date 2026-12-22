using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using fNbt;
using PgmStudio.Minecraft.Anvil;

namespace PgmStudio.Criteria;

/// <summary>The criterion every chest of the built world is judged by against what it holds.</summary>
public static class ChestCriteria
{
    /// <summary>Every chest holds at least one item stack.</summary>
    public static readonly Criterion ChestFilled = Criterion.Complaint("chestFilled", CriteriaGroups.Pieces,
        "Every chest holds at least one item stack.", Subject.Each(PieceKinds.Chest), null);

    /// <summary>Every chest criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ChestFilled];

    /// <summary>Every chest holding no item, each its own judgement at its block.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space) =>
    [
        .. (space.World is { } world ? world.Chunks.Values : []).SelectMany(chunk => chunk.TileEntities)
            .Where(tile => tile.Get<NbtString>("id")?.Value == "Chest" && (tile.Get<NbtList>("Items")?.Count ?? 0) == 0)
            .Select(tile => (X: tile.Get<NbtInt>("x")!.Value, Y: tile.Get<NbtInt>("y")!.Value, Z: tile.Get<NbtInt>("z")!.Value))
            .OrderBy(block => block.X).ThenBy(block => block.Z)
            .Select(block => ChestFilled.Fails(Subject.Region($"chest at {block.X},{block.Y},{block.Z}"), [block])),
    ];
}
