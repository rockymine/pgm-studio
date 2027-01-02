using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using fNbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>The one writer of blocks: it sets a piece's blocks in the world and appends the step that says so.</summary>
public static class Commit
{
    /// <summary>Writes <paramref name="laid"/> and <paramref name="coloured"/> for <paramref name="piece"/>, or nothing where one block lies outside the world.</summary>
    /// <param name="world">The world written.</param>
    /// <param name="record">The record the step is appended to, whose stage it takes.</param>
    /// <param name="operation">What the step does, a <see cref="Vocabulary.BuildOperations"/> word.</param>
    /// <param name="piece">The piece the blocks belong to.</param>
    /// <param name="laid">Its parts, a later part's block replacing an earlier one's.</param>
    /// <param name="coloured">The standing blocks it gives another material, by part.</param>
    /// <param name="tiles">The tile entities of the blocks laid.</param>
    /// <param name="parent">The piece it belongs to, whose inside it may fill, or null.</param>
    /// <param name="move">The ground move the step is laid by, or null.</param>
    /// <param name="figures">The entities of the piece, stood where its blocks are written.</param>
    /// <returns>Whether the blocks were written.</returns>
    public static bool Write(VoxelWorld world, WorldProvenance record, string operation, PieceId piece,
        IReadOnlyList<(string? Part, IReadOnlyList<LaidBlock> Blocks)> laid,
        IReadOnlyList<(string? Part, IReadOnlyList<LaidBlock> Blocks)>? coloured = null,
        IEnumerable<NbtCompound>? tiles = null, PieceId? parent = null, string? move = null,
        IEnumerable<NbtCompound>? figures = null)
    {
        coloured ??= [];
        laid = [.. laid.Select(part => (part.Part, (IReadOnlyList<LaidBlock>)[.. part.Blocks.Where(block => !Spares(record, piece, parent, part.Part, block))]))];
        if (!Fits(record, piece, laid.Concat(coloured).SelectMany(part => part.Blocks))) return false;

        var step = Step(record, operation, piece, laid, coloured) with { Move = move };
        foreach (var block in laid.SelectMany(part => part.Blocks)) world.DropTileEntity(block.X, block.Y, block.Z);
        foreach (var block in laid.Concat(coloured).SelectMany(part => part.Blocks)) world.SetBlock(block.X, block.Y, block.Z, block.Id, block.Data);
        if (step.Laid.Count > 0 || step.Coloured.Count > 0 || step.Removed.Count > 0) record.AddStep(step);
        Clear(world, record, step, parent);
        foreach (var tile in tiles ?? [])
        {
            var (x, y, z) = (tile.Get<NbtInt>("x")!.Value, tile.Get<NbtInt>("y")!.Value, tile.Get<NbtInt>("z")!.Value);
            if (record.BlockAt(x, y, z)?.Piece == piece) world.AddTileEntity(x, z, tile);
        }
        foreach (var figure in figures ?? []) world.AddEntity(figure);
        return true;
    }

    /// <summary>Gives <paramref name="columns"/> their biomes for <paramref name="piece"/> and appends its step, which holds no block.</summary>
    public static void Tint(VoxelWorld world, WorldProvenance record, PieceId piece, IEnumerable<Column> columns, Func<Column, byte> biomeAt)
    {
        foreach (var column in columns) world.SetBiome(column.X, column.Z, biomeAt(column));
        record.AddStep(new BuildStep(record.Stage, BuildOperations.Paint, piece));
    }

    private static bool Spares(WorldProvenance record, PieceId piece, PieceId? parent, string? part, LaidBlock block) =>
        StampParts.KeepsClear(part) ? block.Id == Blocks.Air && record.BlockAt(block.X, block.Y, block.Z)?.Laid.MayStandInside == true
        : !StampParts.StandsInside(record.Stage, piece.Kind) && record.HeldInside(piece, parent, block.X, block.Y, block.Z);

    private static void Clear(VoxelWorld world, WorldProvenance record, BuildStep step, PieceId? parent)
    {
        foreach (var clearing in record.ClearedAfter(step, parent))
        {
            record.AddStep(clearing);
            foreach (var (cell, courses) in clearing.Removed.SelectMany(part => part.Columns))
                foreach (var y in courses.Courses()) world.SetBlock(cell.X, y, cell.Z, Blocks.Air, 0);
        }
    }

    /// <summary>The step that writing these blocks appends, with no block written.</summary>
    public static BuildStep Step(WorldProvenance record, string operation, PieceId piece,
        IReadOnlyList<(string? Part, IReadOnlyList<LaidBlock> Blocks)> laid,
        IReadOnlyList<(string? Part, IReadOnlyList<LaidBlock> Blocks)>? coloured = null)
    {
        var (parts, removed) = Parts(laid);
        var (dyed, bleached) = Parts(coloured ?? []);
        return new BuildStep(record.Stage, operation, piece) { Laid = parts, Coloured = dyed, Removed = [.. removed, .. bleached] };
    }

    /// <summary>Whether <paramref name="blocks"/> all lie inside the world; the record notes a <paramref name="piece"/> that reaches out of it.</summary>
    public static bool Fits(WorldProvenance record, PieceId piece, IEnumerable<LaidBlock> blocks)
    {
        foreach (var block in blocks)
            if (block.Y is < 0 or >= VoxelWorld.MaxHeight)
            {
                record.TurnAway(piece, (block.X, block.Y, block.Z));
                return false;
            }
        return true;
    }

    private static (List<StepPart> Solid, List<StepPart> Air) Parts(IReadOnlyList<(string? Part, IReadOnlyList<LaidBlock> Blocks)> parts)
    {
        var written = parts.Select(part =>
        {
            var columns = new Dictionary<Column, (CourseSet Solid, CourseSet Air)>();
            foreach (var (x, y, z, id, _) in part.Blocks)
            {
                ref var column = ref CollectionsMarshal.GetValueRefOrAddDefault(columns, (x, z), out _);
                var block = default(CourseSet).With(y);
                column = id == Blocks.Air ? (column.Solid.Except(block), column.Air.Union(block))
                                          : (column.Solid.Union(block), column.Air.Except(block));
            }
            return columns;
        }).ToList();

        var (solid, air) = (new List<StepPart>(), new List<StepPart>());
        var taken = new Dictionary<Column, CourseSet>();
        for (var at = parts.Count - 1; at >= 0; at--)
        {
            var (kept, removed) = (new Dictionary<Column, CourseSet>(), new Dictionary<Column, CourseSet>());
            foreach (var (cell, column) in written[at])
            {
                var later = taken.GetValueOrDefault(cell);
                if (column.Solid.Except(later) is { IsEmpty: false } stands) kept[cell] = stands;
                if (column.Air.Except(later) is { IsEmpty: false } opened) removed[cell] = opened;
                if (at > 0) taken[cell] = later.Union(column.Solid).Union(column.Air);
            }
            if (kept.Count > 0) solid.InsertRange(0, ByBlock(parts[at].Part, parts[at].Blocks, kept));
            if (removed.Count > 0) air.Insert(0, new StepPart(parts[at].Part, removed));
        }
        return (solid, air);
    }

    private static IEnumerable<StepPart> ByBlock(string? part, IReadOnlyList<LaidBlock> blocks, Dictionary<Column, CourseSet> kept)
    {
        if (OneBlock(blocks) is { } only) return [new StepPart(part, kept) { Block = only }];

        var byBlock = new Dictionary<(int Id, int Data), Dictionary<Column, CourseSet>>();
        (int Id, int Data) last = default;
        Dictionary<Column, CourseSet>? columns = null;
        for (var at = blocks.Count - 1; at >= 0; at--)
        {
            var (x, y, z, id, data) = blocks[at];
            ref var open = ref CollectionsMarshal.GetValueRefOrNullRef(kept, (x, z));
            if (Unsafe.IsNullRef(ref open) || !open.Contains(y)) continue;
            open = open.Except(default(CourseSet).With(y));
            if (columns is null || last != (id, data))
            {
                last = (id, data);
                if (!byBlock.TryGetValue(last, out columns)) byBlock[last] = columns = [];
            }
            ref var held = ref CollectionsMarshal.GetValueRefOrAddDefault(columns, (x, z), out _);
            held = held.With(y);
        }
        return byBlock.Select(one => new StepPart(part, one.Value) { Block = one.Key });
    }

    private static (int Id, int Data)? OneBlock(IReadOnlyList<LaidBlock> blocks)
    {
        (int Id, int Data)? one = null;
        foreach (var block in blocks)
        {
            if (block.Id == Blocks.Air) continue;
            if (one is null) one = (block.Id, block.Data);
            else if (one != (block.Id, block.Data)) return null;
        }
        return one;
    }
}
