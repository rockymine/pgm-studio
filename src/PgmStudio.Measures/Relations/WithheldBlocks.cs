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
                .Where(block => keeper.Names(space.Record, block.Keeper, block.Part)).GroupBy(block => block.Keeper, block => block.At);
            foreach (var by in kept)
            {
                var ofWater = by.Any(at => Wet(BlockRead.Of(space.World!, at.X, at.Y, at.Z)));
                var blocks = ofWater ? [.. by.Where(at => !Bridged(space, at))] : by.ToList();
                if (blocks.Count > 0)
                    yield return new Reading(Value: blocks.Count, Where: blocks, Subject: stated.Piece, Against: new Subject(by.Key),
                        Says: $"{Wording.Count(blocks.Count, "block")} not laid where {by.Key} holds the place, first at ({blocks[0].X}, {blocks[0].Y}, {blocks[0].Z})"
                            + (ofWater ? Sides(space, by.Key, stated) : ""));
            }
        }
    }

    private static List<(BlockPlace At, PieceId Keeper, string? Part)> Kept(Space space, StatedPiece stated)
    {
        var missing = Contents.Missing(space.World!, stated);
        if (missing.Count == 0) return [];
        var laid = space.Record.Steps.Where(step => step.Piece == stated.Piece).SelectMany(step => step.Laid).ToList();
        return [.. from at in missing
                   where !laid.Any(part => part.Columns.TryGetValue((at.X, at.Z), out var courses) && courses.Contains(at.Y))
                   let held = space.Record.BlockAt(at.X, at.Y, at.Z)
                   where held is not null
                   select (at, space.Record.WholePieceOf(held.Value.Piece), held.Value.Part)];
    }

    private static bool Wet(BlockRead block) => Blocks.Is(block.Id, BlockTag.Liquid);

    private static bool Bridged(Space space, BlockPlace water) => space.Record.StackAt(water.X, water.Z)
        .Any(held => held.Courses.Highest > water.Y && !held.Piece.Grown);

    private static string Sides(Space space, PieceId fluid, StatedPiece road)
    {
        var wet = Columns.Of(BlockRead.Among(space.World!, space.Record.WholeOf(fluid).Select(held => new BlockPlace(held.Key.X, held.Value.Highest, held.Key.Z)),
            Wet).Select(block => new Column(block.At.X, block.At.Z)));
        var band = road.Blocks.Select(block => new Column(block.X, block.Z)).ToHashSet();
        var sides = wet.Components().Where(water => water.Any(band.Contains))
            .SelectMany(water => Columns.Of(water.Where(cell => !band.Contains(cell))).Components()).OrderBy(side => side.Count).ToList();
        return sides.Count == 0 ? "; the road covers all of it"
            : $"; beside the road lie {string.Join(" and ", sides.Select(side => $"{Wording.Count(side.Count, "column")} of it at ({side.First().X}, {side.First().Z})"))}";
    }
}
