using PgmStudio.Intent;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Signs;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.StageCopies;

/// <summary>Builds a whole world as one stamp, signed with the stage it was built to.</summary>
public static class StageCopyRecipe
{
    /// <summary>The characters a sign line holds.</summary>
    public const int SignLineLength = 15;

    /// <summary>Every block and tile entity of the world where it stands, with its signs on bedrock past its south edge.</summary>
    public static Stamp Build(StageCopySettings copy)
    {
        var body = StatedRecipe.Part(StampParts.Body, WorldColumns.Of(copy.World).SelectMany(column => column.Runs.SelectMany(run =>
                Enumerable.Range(run.YBottom, run.YTopCourse - run.YBottom + 1).Select(y => new LaidBlock(column.X, y, column.Z, run.BlockId, run.BlockData)))))
            with { Tiles = Contents.Tiles(copy.World), Figures = Contents.Figures(copy.World) };
        if (copy.World.ChunkBounds is not { } bounds) return new Stamp([body]);

        var signs = Signs(copy.Number, copy.Stage);
        var (holders, front) = (bounds.Strip(Side.South, 2).LastZ, bounds.Strip(Side.South, 3).LastZ);
        var first = (int)(bounds.CentreX - 0.5) - (signs.Count - 1) / 2;
        return new Stamp(
        [
            body,
            StampPart.Of(StampParts.Holders, Enumerable.Range(first, signs.Count).Select(x => new BlockPlace(x, 1, holders)), Blocks.Bedrock),
            SignRecipe.OnWalls(StampParts.Signs, [.. signs.Select((lines, at) => new WallSign((first + at, 1, front), Side.South, lines))]),
        ]);
    }

    /// <summary>The signs that name a stage, left to right: its number, then the name wrapped by words.</summary>
    /// <param name="number">The number of the copy, counted from 1.</param>
    /// <param name="stage">The name, a word longer than a line cut across lines.</param>
    public static IReadOnlyList<IReadOnlyList<SignLine>> Signs(int number, string stage)
    {
        var lines = new List<SignLine> { new($"stage {number}", Bold: true) };
        var line = "";
        foreach (var word in stage.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > SignLineLength) { lines.Add(new SignLine(line)); line = ""; }
            line = line.Length == 0 ? word : $"{line} {word}";
            while (line.Length > SignLineLength)
            {
                lines.Add(new SignLine(line[..SignLineLength]));
                line = line[SignLineLength..];
            }
        }
        if (line.Length > 0) lines.Add(new SignLine(line));
        return [.. lines.Chunk(4).Select(sign => (IReadOnlyList<SignLine>)sign)];
    }
}
