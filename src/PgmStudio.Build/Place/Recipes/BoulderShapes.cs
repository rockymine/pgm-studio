using PgmStudio.Build.Brushes;
using PgmStudio.Build.Reading;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build;

/// <summary>The parts of the boulder brush (<see cref="Boulder"/>) that make each <see cref="BoulderForm"/>.</summary>
public static class BoulderShapes
{
    /// <summary>The largest piece of a boulder on ground rising <paramref name="rise"/> per block, <c>y = 0</c> the first course over it.</summary>
    public static List<(int X, int Y, int Z, bool Buried)> Body(BoulderStyle style, uint seed, (double X, double Z) rise) =>
        Boulder.Laid(Proportioned(Of(style.Form, style.Reach, seed), style.Proportion), seed, rise);

    /// <summary><paramref name="parts"/> with their widths, their heights and the heights of their centres multiplied by <paramref name="proportion"/>.</summary>
    public static IReadOnlyList<BoulderPart> Proportioned(IReadOnlyList<BoulderPart> parts, (double Width, double Height) proportion) =>
        [.. parts.Select(part => part with
        {
            Stretch = (part.Stretch ?? new Vec3(1, 1, 1)).Scaled(new Vec3(proportion.Width, proportion.Height, 1)),
            Offset = part.Offset.Scaled(new Vec3(1, proportion.Height, 1)),
        })];

    /// <summary>The parts of a boulder reaching <paramref name="size"/> blocks from the anchor on the ground course, bearings hashed by <paramref name="seed"/>.</summary>
    public static IReadOnlyList<BoulderPart> Of(BoulderForm form, double size, uint seed) => form switch
    {
        BoulderForm.Angular => Erratic(size, AngularLumps),
        BoulderForm.Outcrop =>
        [
            Part(size, 1.2, new Vec3(1.45, 0.55, 1.2), default),
            Part(size, 1.2, new Vec3(0.8, 0.42, 0.7), Thrown(seed, 3) * size * 0.7 + new Vec3(0, size * 0.16, 0)),
        ],
        BoulderForm.Cairn =>
        [
            Part(size, CairnLumps, new Vec3(0.9, 0.62, 0.9), new Vec3(0, size * 0.35, 0)),
            Part(size, CairnLumps, new Vec3(0.6, 0.45, 0.6), new Vec3(-size * 0.15, size * 1.1, size * 0.1)),
            Part(size, CairnLumps, new Vec3(0.36, 0.3, 0.36), new Vec3(-size * 0.3, size * 1.7, size * 0.2)),
        ],
        _ => Erratic(size, 1),
    };

    /// <summary>The share of an erratic's height that stands below the ground.</summary>
    public const double Bed = 0.25;

    /// <summary>How lumpy an angular rock is against the brush's own lumps.</summary>
    public const double AngularLumps = 2;

    /// <summary>How lumpy a cairn's stones are against the brush's own lumps.</summary>
    public const double CairnLumps = 0.6;

    private static IReadOnlyList<BoulderPart> Erratic(double size, double lumps)
    {
        const double tall = 0.95;
        return [Part(size, lumps, new Vec3(1, tall, 0.92), new Vec3(0, size * tall * (1 - 2 * Bed), 0))];
    }

    private static Vec3 Thrown(uint seed, int part) => new Vec3(1, 0, 0).Turned(PatternNoise.Unit(part, 61, seed));

    private static BoulderPart Part(double size, double lumps, Vec3 share, Vec3 offset) => new(2 * size, lumps, share, offset);
}
