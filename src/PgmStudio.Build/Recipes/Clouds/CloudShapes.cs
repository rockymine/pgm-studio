using PgmStudio.Build.Reading;
using PgmStudio.Geom;

namespace PgmStudio.Build.Recipes.Clouds;

/// <summary>The lobes that make each <see cref="CloudForm"/>, domes centred on one flat base, the first the main lobe.</summary>
public static class CloudShapes
{
    /// <summary>How much shallower a lobe is across than along.</summary>
    public const double Depth = 0.86;

    private static readonly (double X, double Z, double Span, double Rise)[][] Puffs =
    [
        [(0, 0, 11, 5), (-6, -3, 7, 8), (5, 2, 8, 7), (10, -2, 5, 4), (-11, 3, 5, 4), (2, -7, 5, 5)],
        [(0, 0, 13, 4), (-4, 4, 8, 8), (7, -3, 7, 6), (-12, -2, 6, 4), (13, 3, 5, 4)],
        [(0, 0, 9, 6), (-7, 2, 8, 5), (6, -4, 6, 8), (12, 2, 5, 4), (-13, -3, 4, 4), (0, 8, 5, 4)],
        [(0, 0, 12, 5), (-8, -4, 6, 7), (6, 5, 7, 8), (-14, 3, 5, 4), (11, -5, 4, 4)],
    ];

    /// <summary>The lobes of a cloud whose main lobe spans <paramref name="size"/> blocks, lying one of eight ways by its seed.</summary>
    public static IReadOnlyList<Ellipsoid> Of(CloudForm form, double size, uint seed)
    {
        var puff = Puffs[Math.Clamp((int)form, 0, Puffs.Length - 1)];
        var scale = size / puff[0].Span;
        var turn = (seed / 4 % 2 == 1 ? Turn.FlipX : Turn.None).Then(Turns.Quarters((int)(seed % 4)));
        return
        [
            .. puff.Select(lobe => new Ellipsoid(
                new Vec3(lobe.X, 0, lobe.Z).Turned(turn) * scale,
                (turn.Transposes() ? new Vec3(lobe.Span * Depth, lobe.Rise, lobe.Span) : new Vec3(lobe.Span, lobe.Rise, lobe.Span * Depth)) * scale)),
        ];
    }
}
