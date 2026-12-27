using System.Globalization;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Colour;
using PgmStudio.Geom;
using PgmStudio.Render.Isometric;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Services;

/// <summary>How the picture of a record question is asked for.</summary>
/// <param name="Tone">One of <see cref="RecordPicture.Tones"/>, or null to pick.</param>
/// <param name="Quarter">The <see cref="BoardIsometric.Corners"/> index the picture is seen from.</param>
/// <param name="Scale">How many pixels half a cube is across.</param>
/// <param name="Upside">Whether the lowest block is drawn highest.</param>
/// <param name="Copies">The copies the question names by number, or null.</param>
public sealed record PictureAsk(string? Tone, int Quarter, int Scale, bool Upside, IReadOnlyList<PieceWord>? Copies = null);

/// <summary>The blocks of a record question's steps as a picture, coloured by the last step that touched each.</summary>
public static class RecordPicture
{
    /// <summary>What a picture is coloured by.</summary>
    public const string Did = "did", Kind = "kind", Piece = "piece", Stage = "stage";

    /// <summary>Every word <c>tone=</c> takes.</summary>
    public static readonly string[] Tones = [Did, Kind, Piece, Stage];

    /// <summary>The picture, or null where the steps hold no block.</summary>
    /// <param name="steps">The steps of the answer, in record order.</param>
    /// <param name="ask">How to draw them.</param>
    /// <param name="caption">What was asked.</param>
    public static byte[]? Draw(IReadOnlyList<BuildStep> steps, PictureAsk ask, string caption)
    {
        var (blocks, legend, unseen) = Coloured(steps, ask.Tone, ask.Copies);
        if (unseen > 0) caption = $"{caption} - {unseen.ToString(CultureInfo.InvariantCulture)} laid and taken away again are not drawn";
        return BoardIsometric.Cubes(blocks, legend, ask.Quarter, ask.Scale, ask.Upside, caption);
    }

    private const int Ground = 0xECE9E2, LegendRows = 20;

    /// <summary>The standing blocks in colour on white ground, or null for none.</summary>
    /// <param name="answer">The answer, cut to what stands.</param>
    /// <param name="built">The finished world, for its biomes.</param>
    /// <param name="ask">How to draw them.</param>
    /// <param name="caption">What was asked.</param>
    public static byte[]? DrawStanding(RecordAnswer answer, VoxelWorld built, PictureAsk ask, string caption)
    {
        var drawn = new Dictionary<BlockPlace, int>();
        var counted = new Dictionary<string, (int Color, int Blocks)>(StringComparer.Ordinal);
        foreach (var (cell, courses) in answer.Steps.SelectMany(step => step.Laid.Concat(step.Coloured)).SelectMany(part => part.Columns))
            foreach (var y in courses.Courses())
            {
                var read = BlockRead.Of(answer.End, cell.X, y, cell.Z);
                var (id, data) = (read.Id, read.Data);
                var color = BiomeColours.PackedRgb(id, data, built.GetBiome(cell.X, cell.Z), cell.X, cell.Z);
                drawn[new BlockPlace(cell.X, y, cell.Z)] = color;
                var name = Blocks.Name(id, data);
                counted[name] = (color, counted.GetValueOrDefault(name).Blocks + 1);
            }
        if (drawn.Count == 0) return null;

        foreach (var cell in answer.Ended.Every.Select(held => held.Cell).Distinct())
        {
            var ground = RuledGround.GroundAt(answer.Ended, cell);
            foreach (var y in answer.Ended.StackAt(cell.X, cell.Z).SelectMany(held => held.Courses.Courses()).Distinct())
            {
                var read = BlockRead.Of(answer.End, cell.X, y, cell.Z);
                var (id, data) = (read.Id, read.Data);
                if (read.Is(BlockTag.Liquid))
                    drawn.TryAdd(new BlockPlace(cell.X, y, cell.Z), BiomeColours.PackedRgb(id, data, built.GetBiome(cell.X, cell.Z), cell.X, cell.Z));
                else if (ground.Contains(y)) drawn.TryAdd(new BlockPlace(cell.X, y, cell.Z), Ground);
            }
        }
        var legend = counted.OrderByDescending(row => row.Value.Blocks).ThenBy(row => row.Key, StringComparer.Ordinal).Take(LegendRows)
            .Select(row => new BoardIsometric.LegendRow(row.Key, row.Value.Color, row.Value.Blocks)).ToList();
        return BoardIsometric.Cubes(drawn, legend, ask.Quarter, ask.Scale, ask.Upside, caption);
    }

    /// <summary>The colour of every block the steps touched, and one row a colour, most blocks first.</summary>
    /// <param name="steps">The steps of the answer, in record order.</param>
    /// <param name="tone">What to colour by; null takes deed or kind.</param>
    /// <param name="copies">The copies that take a row of their own, or null.</param>
    /// <returns>Rows count as the text does; <c>Unseen</c> blocks came and went.</returns>
    public static (IReadOnlyDictionary<BlockPlace, int> Blocks, IReadOnlyList<BoardIsometric.LegendRow> Legend, int Unseen) Coloured(
        IReadOnlyList<BuildStep> steps, string? tone, IReadOnlyList<PieceWord>? copies = null)
    {
        tone ??= steps.Select(step => step.Piece.Kind).Distinct().Count() > 1 ? Kind : Did;
        var last = new Dictionary<BlockPlace, string>();
        var (added, gone) = (new HashSet<BlockPlace>(), new HashSet<BlockPlace>());
        var counted = new Dictionary<string, (string Color, int Blocks)>(StringComparer.Ordinal);
        foreach (var step in steps)
            foreach (var (did, parts) in (ReadOnlySpan<(string, IReadOnlyList<StepPart>)>)
                     [(StepBlocks.Removed, step.Removed), (StepBlocks.Laid, step.Laid), (StepBlocks.Painted, step.Coloured)])
            {
                var (label, color) = tone switch
                {
                    Did => DebugTones.DidOf(did),
                    Kind => DebugTones.KindOf(step.Piece.Kind),
                    Piece => copies?.Any(copy => copy.Meets(PieceWord.Of(step.Piece.ToString()))) == true
                        ? (step.Piece.ToString(), DebugTones.PieceOf(step.Piece).Color) : DebugTones.PieceOf(step.Piece),
                    _ => DebugTones.StageOf(step.Stage),
                };
                foreach (var part in parts)
                    foreach (var (cell, courses) in part.Columns)
                    {
                        counted[label] = (color, counted.GetValueOrDefault(label).Blocks + courses.Count);
                        foreach (var y in courses.Courses())
                        {
                            var place = new BlockPlace(cell.X, y, cell.Z);
                            if (did == StepBlocks.Laid && !last.ContainsKey(place)) added.Add(place);
                            if (did == StepBlocks.Removed) gone.Add(place);
                            else gone.Remove(place);
                            last[place] = label;
                        }
                    }
            }

        var colours = new Dictionary<string, int>(StringComparer.Ordinal);
        var legend = new List<BoardIsometric.LegendRow>();
        foreach (var (label, row) in counted.OrderByDescending(row => row.Value.Blocks).ThenBy(row => row.Key, StringComparer.Ordinal))
        {
            colours[label] = Apart(label, row.Color, [.. legend.Select(above => above.Rgb)]);
            legend.Add(new BoardIsometric.LegendRow(label, colours[label], row.Blocks));
        }
        var drawn = last.Where(block => !(added.Contains(block.Key) && gone.Contains(block.Key)))
            .ToDictionary(block => block.Key, block => colours[block.Value]);
        return (drawn, legend, last.Count - drawn.Count);
    }

    /// <summary>How far apart two rows' colours stand at least, as a distance in red, green and blue.</summary>
    public const int Apartness = 40;

    private const int Candidates = 200;

    private static int Apart(string label, string color, IReadOnlyList<int> above)
    {
        var (best, farthest) = (0, -1.0);
        for (var index = 0; index <= Candidates; index++)
        {
            var candidate = int.Parse((index == 0 ? color : DebugTones.Hashed($"{label}/{index}")).AsSpan(1),
                NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var nearest = above.Count == 0 ? double.MaxValue : above.Min(other => Distance(candidate, other));
            if (nearest >= Apartness) return candidate;
            if (nearest > farthest) (best, farthest) = (candidate, nearest);
        }
        return best;
    }

    private static double Distance(int one, int other) => new Vec3(Channel(one, 16) - Channel(other, 16),
        Channel(one, 8) - Channel(other, 8), Channel(one, 0) - Channel(other, 0)).Length;

    private static int Channel(int color, int shift) => (color >> shift) & 0xFF;
}
