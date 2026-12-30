using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Render.Eye;

/// <summary>The shapes of the blocks the game has no model for: a chest, a sign, a banner, a head, water and
/// lava.</summary>
public static class HandModels
{
    /// <summary>The boxes of <paramref name="id"/>:<paramref name="data"/>, or null for a block not listed
    /// here.</summary>
    /// <param name="id">The block.</param>
    /// <param name="data">The data.</param>
    /// <param name="around">The state words the neighbours add.</param>
    /// <param name="head">A skull's kind and floor rotation.</param>
    public static IReadOnlyList<ModelElement>? Of(int id, int data, IReadOnlyDictionary<string, string>? around = null,
                                                  (int Kind, int Rotation)? head = null) => id switch
    {
        Blocks.Water or Blocks.StationaryWater => [Box(0, 0, 0, 16, Height(data, around), 16, "water_still", tinted: true)],
        Blocks.Lava or Blocks.StationaryLava => [Box(0, 0, 0, 16, Height(data, around), 16, "lava_still")],
        Blocks.Chest => Chest("normal", data),
        Blocks.TrappedChest => Chest("trapped", data),
        Blocks.EnderChest => Chest("ender", data),
        Blocks.StandingSign => StandingSign(data & 15),
        Blocks.WallSign => WallSign(Yaw(data)),
        Blocks.StandingBanner => StandingBanner(data & 15),
        Blocks.WallBanner => WallBanner(Yaw(data)),
        Blocks.MobHead => [Head(data, head ?? (TileReads.PlayerHead, 0))],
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

    private static double Yaw(int data) => (data & 7) switch { 2 => 180, 4 => 90, 5 => 270, _ => 0 };

    private static ModelElement[] StandingSign(int step)
    {
        var yaw = step * 22.5;
        return
        [
            Turned(7.33, 0, 7.33, 8.67, 9.33, 8.67, yaw, _ => "sign_stick"),
            Turned(0, 9.33, 7.33, 16, 17.33, 8.67, yaw, SignSide),
        ];
    }

    private static ModelElement[] WallSign(double yaw) => [Turned(0, 4.33, 0.33, 16, 12.33, 1.67, yaw, SignSide)];

    private static ModelElement[] StandingBanner(int step)
    {
        var yaw = step * 22.5;
        return
        [
            Turned(7.33, 0, 7.33, 8.67, 28, 8.67, yaw, _ => "banner_pole"),
            Turned(1.33, 28, 7.33, 14.67, 29.33, 8.67, yaw, _ => "banner_bar"),
            Turned(1.33, 2.67, 8.67, 14.67, 29.33, 9.33, yaw, ClothSide),
        ];
    }

    private static ModelElement[] WallBanner(double yaw) =>
    [
        Turned(1.33, 12.33, 0.33, 14.67, 13.67, 1.67, yaw, _ => "banner_bar"),
        Turned(1.33, -13, 1.67, 14.67, 13.67, 2.33, yaw, ClothSide),
    ];

    private static string SignSide(string side) => side == "south" ? "sign_face" : "sign_board";

    private static string ClothSide(string side) => side == "north" ? "banner_back" : "banner_front";

    private static ModelElement Head(int data, (int Kind, int Rotation) head)
    {
        var kind = EntitySprites.HeadKind(head.Kind);
        string Face(string side) => $"head_{kind}_" + side switch
        {
            "south" => "front", "north" => "back", "west" => "right", "east" => "left", "up" => "top", _ => "bottom",
        };
        return (data & 7) switch
        {
            >= 2 and <= 5 => Turned(4, 4, 0, 12, 12, 8, Yaw(data), Face),
            _ => Turned(4, 0, 4, 12, 8, 12, head.Rotation * 22.5 + 180, Face),
        };
    }

    private static ModelElement Turned(double x1, double y1, double z1, double x2, double y2, double z2, double yaw,
                                       Func<string, string> texture) =>
        new(new Vec3(x1, y1, z1), new Vec3(x2, y2, z2),
            ModelElement.Sides.ToDictionary(side => side, side => new ModelFace(texture(side), Uv: [0, 0, 16, 16])),
            new ModelRotation(new Vec3(8, 8, 8), 'y', -yaw, Rescale: false));
}
