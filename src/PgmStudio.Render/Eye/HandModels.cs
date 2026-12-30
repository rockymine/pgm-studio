using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Render.Eye;

/// <summary>The shapes of the blocks the game has no model for: a chest, a sign, a banner, a head, water and
/// lava.</summary>
public static class HandModels
{
    /// <summary>The boxes of <paramref name="id"/>:<paramref name="data"/>, or null for a block not listed
    /// here.</summary>
    public static IReadOnlyList<ModelElement>? Of(int id, int data,
                                                  IReadOnlyDictionary<string, string>? around = null) => id switch
    {
        Blocks.Water or Blocks.StationaryWater => [Box(0, 0, 0, 16, Height(data, around), 16, "water_still", tinted: true)],
        Blocks.Lava or Blocks.StationaryLava => [Box(0, 0, 0, 16, Height(data, around), 16, "lava_still")],
        Blocks.Chest => Chest("normal", data),
        Blocks.TrappedChest => Chest("trapped", data),
        Blocks.EnderChest => Chest("ender", data),
        Blocks.StandingSign => OnPost(data, 8, "planks_oak"),
        Blocks.WallSign => [Against(data, 2, 4, 12, "planks_oak")],
        Blocks.StandingBanner => OnPost(data, 3, "wool_colored_white", tinted: true),
        Blocks.WallBanner => [Against(data, 2, 0, 16, "wool_colored_white", tinted: true)],
        Blocks.MobHead => [Skull(data)],
        _ => null,
    };

    /// <summary>How high a liquid stands in its cell, in sixteenths.</summary>
    internal static double Height(int data, IReadOnlyDictionary<string, string>? around) =>
        around?.GetValueOrDefault("full") == "true" ? 16 : Math.Round(14.0 * (8 - (data >= 8 ? 0 : data)) / 8);

    private static ModelElement Box(double x1, double y1, double z1, double x2, double y2, double z2, string texture,
                                    bool tinted = false) =>
        new(new Vec3(x1, y1, z1), new Vec3(x2, y2, z2),
            ModelElement.Sides.ToDictionary(side => side, _ => new ModelFace(texture, Tinted: tinted)));

    private static ModelElement[] Chest(string kind, int data)
    {
        var facing = (BlockGeometry.Front(data) ?? Side.North).ToString().ToLowerInvariant();
        var faces = ModelElement.Sides.ToDictionary(side => side, side => new ModelFace(
            side is "up" or "down" ? $"chest_{kind}_top" : side == facing ? $"chest_{kind}_front" : $"chest_{kind}_side"));
        return [new ModelElement(new Vec3(1, 0, 1), new Vec3(15, 14, 15), faces)];
    }

    private static ModelElement[] OnPost(int data, double boardLow, string texture, bool tinted = false)
    {
        var acrossX = (((data & 15) + 2) / 4 & 1) == 0;
        return
        [
            Box(7, 0, 7, 9, boardLow, 9, texture, tinted),
            acrossX ? Box(0, boardLow, 7, 16, 16, 9, texture, tinted) : Box(7, boardLow, 0, 9, 16, 16, texture, tinted),
        ];
    }

    private static ModelElement Against(int data, double thickness, double low, double high, string texture,
                                        bool tinted = false) => (data & 7) switch
    {
        2 => Box(0, low, 16 - thickness, 16, high, 16, texture, tinted),
        3 => Box(0, low, 0, 16, high, thickness, texture, tinted),
        4 => Box(16 - thickness, low, 0, 16, high, 16, texture, tinted),
        _ => Box(0, low, 0, thickness, high, 16, texture, tinted),
    };

    private static ModelElement Skull(int data) => (data & 7) switch
    {
        2 => Box(4, 4, 8, 12, 12, 16, "stone"),
        3 => Box(4, 4, 0, 12, 12, 8, "stone"),
        4 => Box(8, 4, 4, 16, 12, 12, "stone"),
        5 => Box(0, 4, 4, 8, 12, 12, "stone"),
        _ => Box(4, 0, 4, 12, 8, 12, "stone"),
    };
}
