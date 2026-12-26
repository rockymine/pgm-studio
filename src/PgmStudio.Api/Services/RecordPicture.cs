using System.Globalization;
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
        var (blocks, legend) = Coloured(steps, ask.Tone, ask.Copies);
        return BoardIsometric.Cubes(blocks, legend, ask.Quarter, ask.Scale, ask.Upside, caption);
    }

    /// <summary>The colour of every block the steps touched, and one row a colour, most blocks first.</summary>
    /// <param name="steps">The steps of the answer, in record order.</param>
    /// <param name="tone">What to colour by; null takes deed or kind.</param>
    /// <param name="copies">The copies that take a row of their own, or null.</param>
    /// <returns>Each row counts its steps' blocks as the text does.</returns>
    public static (IReadOnlyDictionary<BlockPlace, int> Blocks, IReadOnlyList<BoardIsometric.LegendRow> Legend) Coloured(
        IReadOnlyList<BuildStep> steps, string? tone, IReadOnlyList<PieceWord>? copies = null)
    {
        tone ??= steps.Select(step => step.Piece.Kind).Distinct().Count() > 1 ? Kind : Did;
        var last = new Dictionary<BlockPlace, string>();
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
                        foreach (var y in courses.Courses()) last[new BlockPlace(cell.X, y, cell.Z)] = label;
                    }
            }

        var taken = new HashSet<string>(StringComparer.Ordinal);
        var colours = new Dictionary<string, int>(StringComparer.Ordinal);
        var legend = new List<BoardIsometric.LegendRow>();
        foreach (var (label, row) in counted.OrderByDescending(row => row.Value.Blocks).ThenBy(row => row.Key, StringComparer.Ordinal))
        {
            var color = row.Color;
            for (var again = 1; !taken.Add(color); again++) color = DebugTones.Hashed($"{label}/{again}");
            colours[label] = int.Parse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            legend.Add(new BoardIsometric.LegendRow(label, colours[label], row.Blocks));
        }
        return (last.ToDictionary(block => block.Key, block => colours[block.Value]), legend);
    }
}
