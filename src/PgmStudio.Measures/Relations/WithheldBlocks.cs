using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>Reads the blocks a piece states and never laid where another piece held the place.</summary>
internal static class WithheldBlocks
{
    /// <summary>One reading for each piece <paramref name="keeper"/> names that kept blocks of a stated piece.</summary>
    internal static IEnumerable<Reading> Of(Space space, IEnumerable<StatedPiece> pieces, Other keeper)
    {
        foreach (var stated in pieces)
        {
            var kept = space.Once($"{nameof(WithheldBlocks)} {stated.Piece}", () => Kept(space, stated))
                .Where(block => keeper.Names(space.Record, block.Keeper, block.Part)).GroupBy(block => block.Keeper);
            foreach (var by in kept)
            {
                var ofWater = by.Any(block => Wet(BlockRead.Of(space.World!, block.Held.X, block.Held.Y, block.Held.Z)));
                var blocks = by.Where(block => !ofWater || !Bridged(space, block.Held)).Select(block => block.At).ToList();
                if (blocks.Count > 0)
                    yield return new Reading(Value: blocks.Count, Where: blocks, Subject: stated.Piece, Against: new Subject(by.Key),
                        Says: $"{Wording.Count(blocks.Count, "block")} not laid where {by.Key.Stated} holds the place, first at ({blocks[0].X}, {blocks[0].Y}, {blocks[0].Z})"
                            + (ofWater ? $"; the road would take away {blocks.Count} of its {Wording.Count(Wide(space, by.Key), "column")}" : ""));
            }
        }
    }

    private static List<(BlockPlace At, BlockPlace Held, PieceId Keeper, string? Part)> Kept(Space space, StatedPiece stated)
    {
        var missing = Contents.Missing(space.World!, stated);
        if (missing.Count == 0) return [];
        var laid = space.Record.Steps.Where(step => step.Piece == stated.Piece).SelectMany(step => step.Laid.Concat(step.Coloured)).ToList();
        return [.. from at in missing
                   where !laid.Any(part => part.Columns.TryGetValue((at.X, at.Z), out var courses) && courses.Contains(at.Y))
                   let holder = space.Record.BlockAt(at.X, at.Y, at.Z) is not null ? at : FluidUnder(space, at)
                   where holder is not null
                   let held = space.Record.BlockAt(holder.Value.X, holder.Value.Y, holder.Value.Z)
                   where held is not null
                   select (at, holder.Value, space.Record.WholePieceOf(held.Value.Piece), held.Value.Part)];
    }

    private static BlockPlace? FluidUnder(Space space, BlockPlace place)
    {
        for (var y = place.Y; y >= 0; y--)
        {
            var block = BlockRead.Of(space.World!, place.X, y, place.Z);
            if (Wet(block)) return place with { Y = y };
            if (!block.IsAir) return null;
        }
        return null;
    }

    private static bool Wet(BlockRead block) => Blocks.Is(block.Id, BlockTag.Liquid);

    private static bool Bridged(Space space, BlockPlace water) => space.Record.StackAt(water.X, water.Z)
        .Any(held => held.Courses.Highest > water.Y && !held.Piece.Grown);

    private static int Wide(Space space, PieceId fluid) =>
        BlockRead.Among(space.World!, space.Record.WholeOf(fluid).Select(held => new BlockPlace(held.Key.X, held.Value.Highest, held.Key.Z)), Wet).Count();
}
