using System.Text;
using PgmStudio.Geom;

namespace PgmStudio.Build.Render;

/// <summary>
/// The parts every text grid draws the same way, so a reader learns one shape and reads every grid the
/// studio answers in it: a ruler of two lines over the columns, each row opened with its own coordinate,
/// and one alphabet for a value a cell prints as a single character. A coordinate is read off the picture
/// rather than counted from an edge.
/// </summary>
public static class TextGrid
{
    /// <summary>The margin the ruler and every row label take, so a column lines up under its ruler digit.</summary>
    private const string Margin = "     ";

    /// <summary>A value as one character: <c>0</c>–<c>9</c>, then <c>a</c>–<c>z</c> for 10 to 35. Below zero
    /// prints <c>0</c> and above 35 prints <c>z</c>, so a grid never fails over an outlier.</summary>
    public static char Base36(int value) =>
        value <= 0 ? '0' : value < 10 ? (char)('0' + value) : value < 36 ? (char)('a' + value - 10) : 'z';

    /// <summary>Two ruler lines: tens where a step reaches a multiple of ten, after a <c>-</c> when negative, over units.</summary>
    public static void Ruler(StringBuilder text, string prefix, int first, int columns, int every, string suffix = "")
    {
        text.Append(prefix);
        for (var column = 0; column < columns; column++)
        {
            var at = first + column * every;
            text.Append(TenReached(at, every) is { } ten ? (char)('0' + Math.Abs(ten / 10) % 10)
                : TenReached(at + every, every) is { } coming && coming < 0 ? '-' : ' ');
        }
        text.Append(suffix).Append('\n');

        text.Append(prefix);
        for (var column = 0; column < columns; column++) text.Append((char)('0' + Math.Abs(first + column * every) % 10));
        text.Append(suffix).Append('\n');
    }

    private static int? TenReached(int at, int every)
    {
        var ten = at - ((at % 10) + 10) % 10;
        return ten > at - every ? ten : null;
    }

    /// <summary>The ruler and the rows as one frame: a five-character margin over the ruler, then every row
    /// opened with its own z right-aligned in four characters and a space, and one character per column from
    /// <paramref name="glyphAt"/>, called with the column then the row.</summary>
    public static void Frame(StringBuilder text, int minX, int minZ, int width, int height, int every,
        Func<int, int, char> glyphAt)
    {
        Ruler(text, Margin, minX, width, every);
        for (var row = 0; row < height; row++)
        {
            text.Append($"{new Column(minX, minZ).Toward(Side.South, row * every).Z,4} ");
            for (var column = 0; column < width; column++) text.Append(glyphAt(column, row));
            text.Append('\n');
        }
    }
}
