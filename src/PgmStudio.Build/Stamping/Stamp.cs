using fNbt;
using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>One named part of a stamp: its blocks and their tile entities.</summary>
/// <param name="Name">The part's name, which its claims carry.</param>
/// <param name="Blocks">Every block the part lays, air included.</param>
/// <param name="Tiles">Its blocks' tile entities, each naming its own x, y, z.</param>
public sealed record StampPart(string Name, IReadOnlyList<LaidBlock> Blocks, IReadOnlyList<NbtCompound>? Tiles = null)
{
    /// <summary>A part laying <paramref name="block"/> in every one of <paramref name="cells"/>.</summary>
    public static StampPart Of(string name, IEnumerable<(int X, int Y, int Z)> cells, int block, int data = 0) =>
        new(name, [.. cells.Select(cell => new LaidBlock(cell.X, cell.Y, cell.Z, block, data))]);
}

/// <summary>What a recipe answers: the thing it builds, the pass it claims as, and its parts in laying order.</summary>
/// <param name="Owner">The thing the stamp builds, or null for one nothing claims.</param>
/// <param name="Pass">The pass its columns are claimed as.</param>
/// <param name="Parts">Its parts, laid first to last.</param>
/// <param name="Aloft">Whether it floats, claimed as held courses over a column.</param>
public sealed record Stamp(StampId? Owner, ProvenancePass Pass, IReadOnlyList<StampPart> Parts, bool Aloft = false);

/// <summary>Lays a stamp into a world and claims it in the build record.</summary>
public static class Placer
{
    /// <summary>Lay every block and tile of every part, and claim each part's courses for the owner under the part's name.</summary>
    public static void Place(VoxelWorld world, WorldProvenance? record, Stamp stamp)
    {
        foreach (var part in stamp.Parts)
        {
            var courses = new Dictionary<(int X, int Z), CourseSet>();
            foreach (var block in part.Blocks)
            {
                world.SetBlock(block.X, block.Y, block.Z, block.Id, block.Data);
                courses[(block.X, block.Z)] = courses.TryGetValue((block.X, block.Z), out var held)
                    ? held.With(block.Y) : default(CourseSet).With(block.Y);
            }
            foreach (var tile in part.Tiles ?? [])
                world.AddTileEntity(tile.Get<NbtInt>("x")!.Value, tile.Get<NbtInt>("z")!.Value, tile);
            if (record is null || courses.Count == 0) continue;
            if (stamp.Aloft)
            {
                var spans = courses.ToDictionary(column => column.Key, column => (column.Value.Lowest, column.Value.Highest));
                if (stamp.Owner is { } aloftOwner) record.ClaimAloftFor(aloftOwner, stamp.Pass, spans);
                else record.ClaimAloft(spans);
            }
            else if (stamp.Owner is { } owner)
                record.Claim(courses.Keys, courses, stamp.Pass, owner, part.Name);
        }
    }
}
