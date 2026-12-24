using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;
using PgmStudio.Geom.Render;
using PgmStudio.Build.Paint;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>
/// How steeply the ground is inclined, cell by cell, as characters — <b>the angle a slope band is picked
/// by</b>, in the grid a reader with no eye on a picture can act on.
///
/// <para>A cell's character is the <em>tens</em> of its angle: <c>0</c> is ground under ten degrees from
/// level, <c>4</c> is ground between forty and fifty, <c>8</c> is a face. So the glyph is the number and
/// needs no key, and an author holding a mask cut at 20 and 45 reads its two boundaries straight off the
/// page as the step from <c>1</c> to <c>2</c> and from <c>4</c> to <c>5</c>.</para>
///
/// <para>It answers the same <see cref="TerrainProfile.SlopeAt(Func{int, int, int}, int)"/> the painter resolves against, over the same
/// terrain surface, so a band that came out wrong and the number that chose it cannot disagree; the one place
/// the painter reads differently is a tread level with three of its neighbours, which it takes as a ledge of at
/// most <see cref="TerrainProfile.LedgeTread"/> degrees below <see cref="TerrainProfile.LedgeFace"/>. Fluids,
/// houses and the map's own spawns and goals overprint as they do on the heightmap, because ground under
/// something that matters is read differently from ground that is merely steep.</para>
/// </summary>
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
