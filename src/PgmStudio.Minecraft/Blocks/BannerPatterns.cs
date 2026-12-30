namespace PgmStudio.Minecraft.Palette;

/// <summary>The patterns a banner takes.</summary>
public static class BannerPatterns
{
    /// <summary>Each pattern's code and the name of its texture, in the game's order.</summary>
    public static readonly IReadOnlyList<(string Code, string Texture)> All =
    [
        ("bs", "stripe_bottom"), ("ts", "stripe_top"), ("ls", "stripe_left"), ("rs", "stripe_right"),
        ("cs", "stripe_center"), ("ms", "stripe_middle"), ("drs", "stripe_downright"), ("dls", "stripe_downleft"),
        ("ss", "small_stripes"), ("cr", "cross"), ("sc", "straight_cross"), ("ld", "diagonal_left"),
        ("rud", "diagonal_right"), ("lud", "diagonal_up_left"), ("rd", "diagonal_up_right"), ("vh", "half_vertical"),
        ("vhr", "half_vertical_right"), ("hh", "half_horizontal"), ("hhb", "half_horizontal_bottom"),
        ("bl", "square_bottom_left"), ("br", "square_bottom_right"), ("tl", "square_top_left"),
        ("tr", "square_top_right"), ("bt", "triangle_bottom"), ("tt", "triangle_top"), ("bts", "triangles_bottom"),
        ("tts", "triangles_top"), ("mc", "circle"), ("mr", "rhombus"), ("bo", "border"), ("cbo", "curly_border"),
        ("bri", "bricks"), ("gra", "gradient"), ("gru", "gradient_up"), ("cre", "creeper"), ("sku", "skull"),
        ("flo", "flower"), ("moj", "mojang"),
    ];
}
