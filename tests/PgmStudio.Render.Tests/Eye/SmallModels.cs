using PgmStudio.Render.Eye;

namespace PgmStudio.Render.Tests.Eye;

/// <summary>State files and models a test writes, in the game's own form, for the few blocks a picture test
/// stands up.</summary>
internal static class SmallModels
{
    public static BlockModelSet Set { get; } = Build();

    private static BlockModelSet Build()
    {
        var states = new Dictionary<string, string>();
        var models = new Dictionary<string, string>
        {
            ["cube"] = Model(Element("[0,0,0]", "[16,16,16]",
                "down:#down up:#up north:#side south:#side west:#side east:#side")),
        };

        void Cube(string state, string top, string side, string? variants = null)
        {
            models[state] = "{\"parent\":\"block/cube\",\"textures\":{\"down\":\"blocks/" + top
                + "\",\"up\":\"blocks/" + top + "\",\"side\":\"blocks/" + side + "\"}}";
            states[state] = variants ?? "{\"variants\":{\"normal\":{\"model\":\"" + state + "\"}}}";
        }

        Cube("stone", "stone", "stone");
        Cube("cobblestone", "cobblestone", "cobblestone");
        Cube("glass", "glass", "glass");
        Cube("red_stained_glass", "glass_red", "glass_red");
        Cube("gold_block", "gold_block", "gold_block");
        Cube("dirt", "dirt", "dirt");
        Cube("oak_leaves", "leaves_oak", "leaves_oak");
        Cube("oak_log", "log_oak_top", "log_oak", """
            {"variants":{"axis=y":{"model":"oak_log"},"axis=x":{"model":"oak_log","x":90,"y":90},
             "axis=z":{"model":"oak_log","x":90},"axis=none":{"model":"oak_log"}}}
            """);

        models["slab_bottom"] = Model(Element("[0,0,0]", "[16,8,16]", All("blocks/stone_slab_side")));
        models["slab_top"] = Model(Element("[0,8,0]", "[16,16,16]", All("blocks/stone_slab_side")));
        states["stone_slab"] = """{"variants":{"half=bottom":{"model":"slab_bottom"},"half=top":{"model":"slab_top"}}}""";

        models["post"] = Model(Element("[6,0,6]", "[10,16,10]", All("blocks/planks_oak")));
        foreach (var joined in Enumerable.Range(0, 16))
        {
            var elements = new List<string> { Element("[6,0,6]", "[10,16,10]", All("blocks/planks_oak")) };
            foreach (var (bit, from, to) in (ReadOnlySpan<(int, string, string)>)
                     [(1, "[7,6,0]", "[9,9,9]"), (2, "[7,6,7]", "[16,9,9]"), (4, "[7,6,7]", "[9,9,16]"), (8, "[0,6,7]", "[9,9,9]")])
                if ((joined & bit) != 0)
                {
                    elements.Add(Element(from, to, All("blocks/planks_oak")));
                    elements.Add(Element(Raised(from), Raised(to), All("blocks/planks_oak")));
                }
            models[$"fence_{joined}"] = Model(string.Join(',', elements));
        }
        states["fence"] = "{\"variants\":{" + string.Join(',', Enumerable.Range(0, 16).Select(joined =>
            $"\"east={Word(joined, 2)},north={Word(joined, 1)},south={Word(joined, 4)},west={Word(joined, 8)}\":{{\"model\":\"fence_{joined}\"}}")) + "}}";

        models["torch"] = """{"textures":{"torch":"blocks/torch_on"},"elements":[""" +
            Element("[7,0,0]", "[9,16,16]", "west:#torch east:#torch", shade: false) + "," +
            Element("[0,0,7]", "[16,16,9]", "north:#torch south:#torch", shade: false) + "]}";
        states["torch"] = """{"variants":{"facing=up":{"model":"torch"}}}""";

        models["wire"] = Model(Element("[0,0.25,0]", "[16,0.25,16]", "up:blocks/redstone_dust_cross", tinted: true));
        states["redstone_wire"] = """{"variants":{"east=none,north=none,south=none,west=none":{"model":"wire"}}}""";

        models["ladder"] = Model(Element("[0,0,15.2]", "[16,16,15.2]", "north:blocks/ladder south:blocks/ladder"));
        states["ladder"] = """{"variants":{"facing=north":{"model":"ladder"},"facing=south":{"model":"ladder","y":180}}}""";

        models["carpet"] = Model(Element("[0,0,0]", "[16,1,16]", All("blocks/wool_colored_red")));
        states["red_carpet"] = """{"variants":{"normal":{"model":"carpet"}}}""";

        return BlockModelSet.Of(states, models);
    }

    private static string Word(int bits, int bit) => (bits & bit) != 0 ? "true" : "false";

    private static string Raised(string point)
    {
        var parts = point.Trim('[', ']').Split(',');
        return $"[{parts[0]},{int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) + 6},{parts[2]}]";
    }

    private static string Model(string elements) => "{\"elements\":[" + elements + "]}";

    private static string All(string texture) => string.Join(' ', ModelElement.Sides.Select(side => $"{side}:{texture}"));

    private static string Element(string from, string to, string faces, bool shade = true, bool tinted = false)
    {
        var sides = faces.Split(' ').Select(face => face.Split(':'))
            .Select(face => $"\"{face[0]}\":{{\"texture\":\"{face[1]}\"{(tinted ? ",\"tintindex\":0" : "")}}}");
        return "{\"from\":" + from + ",\"to\":" + to + ",\"shade\":" + (shade ? "true" : "false")
            + ",\"faces\":{" + string.Join(',', sides) + "}}";
    }
}
