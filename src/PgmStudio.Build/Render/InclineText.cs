using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Paint;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>The slope of the ground as characters, each the tens of its angle in degrees, read by the painter's formula.</summary>
public static class InclineText
{
    /// <summary>The slopes as text, or null for a board without ground.</summary>
    public static string? Render(IReadOnlyDictionary<Column, int> surface, WorldProvenance provenance,
        IReadOnlyList<(string Kind, int X, int Z)> markers, int every,
        int window = TerrainProfile.SlopeWindow)
    {
        if (surface.Count == 0) return null;
        window = Math.Max(1, window);

        var sampled = SampledCells.Of(surface, every);
        var glyphs = new char[sampled.Cells.Area];

        // How much ground stands in each ten degrees, which is what says whether a cut lands where the
        // author thinks it does. A distribution is the reading here — the picture says where, this says how
        // much, and a mask is chosen on the second.
        var decade = new int[9];
        var ground = 0;

        var standing = SampledCells.Standing(provenance);
        foreach (var cell in sampled.Cells.Cells())
        {
            var (block, index) = (sampled.Block(cell), sampled.Cells.IndexOf(cell));
            if (!surface.ContainsKey(block)) { glyphs[index] = ' '; continue; }

            var tens = Math.Clamp(SurfaceGradient.Degrees(surface, block.X, block.Z, window) / 10, 0, 8);
            decade[tens]++;
            ground++;
            glyphs[index] = standing(block) ?? (char)('0' + tens);
        }
        sampled.Mark(glyphs, markers);

        var text = new System.Text.StringBuilder();
        text.Append($"INCLINE  1 char = {sampled.Every}x{sampled.Every} blocks (the top-left block of each)  ")
            .Append(sampled.Extent);
        text.Append($"KEY  char = tens of degrees from level, read {window} cell(s) either side: ")
            .Append("0 = 0..9°, 4 = 40..49°, 8 = 80°+;  H house or hall  ~ water or lava  @ spawn point  ")
            .Append("! goal  space = void\n");
        sampled.Write(text, glyphs);

        if (ground > 0)
        {
            text.Append("ground by angle: ");
            for (var tens = 0; tens < decade.Length; tens++)
                if (decade[tens] > 0)
                    text.Append($"{tens}0-{tens}9° {100.0 * decade[tens] / ground:0.#}%  ");
            text.Append('\n');
            var steep = decade.Skip(4).Sum();
            text.Append($"{ground} sampled cell(s); {100.0 * steep / ground:0.#}% at 40° or steeper\n");
        }
        return text.ToString();
    }
}
