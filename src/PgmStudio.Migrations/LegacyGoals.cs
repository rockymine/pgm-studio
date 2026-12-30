using System.Text.Json.Nodes;
using PgmStudio.Geom;

namespace PgmStudio.Migrations;

/// <summary>The blocks a goal stated by the fields before recipes was built as, written as a recipe.</summary>
internal static class LegacyGoals
{
    private const int Obsidian = 49, EmeraldBlock = 133, GoldBlock = 41, EnderStone = 121, Bedrock = 7;
    private const int ObsidianLimit = 3, StationaryLava = 11;

    private static readonly (string Word, int Id)[] Materials =
        [("obsidian", Obsidian), ("emerald block", EmeraldBlock), ("gold block", GoldBlock), ("ender stone", EnderStone)];

    /// <summary>A goal's recipe: its name, its parts as a document states them, and the material it counts.</summary>
    public sealed record Recipe(string Name, JsonObject Stated, string? Material = null);

    /// <summary>The recipe of a monument, or null where the studio built none of it.</summary>
    /// <param name="style">The stored <c>style</c>, null where none is stated.</param>
    /// <param name="size">The stored size in the recipe's own frame, or null.</param>
    /// <param name="core">The stored bedrock centre in the recipe's own frame, or null.</param>
    /// <param name="materials">The stored material match, or null.</param>
    public static Recipe? Monument(string? style, BlockSize? size, BlockSize? core, string? materials)
    {
        var word = (style ?? "pillar-3").ToLowerInvariant();
        BlockSize? preset = word switch
        {
            "pillar-1" => new(1, 1, 1), "pillar-2" => new(1, 2, 1), "pillar-3" => new(1, 3, 1),
            "cube-3" => new(3, 3, 3), "cube-4" => new(4, 4, 4), _ => null,
        };
        if (preset is null && word != "block") return null;
        if (size is { IsSolid: false } || word == "block" && size is null) return null;
        var outer = size ?? preset!.Value;
        var centre = core is { } stated ? stated.IsSolid ? stated : (BlockSize?)null
            : word switch { "cube-3" => new BlockSize(1, 1, 1), "cube-4" => new BlockSize(2, 2, 2), _ => null };
        if (centre is { } inner && !inner.Within(outer)) return null;

        var (material, id) = Built(materials, outer.Volume - (centre?.Volume ?? 0));
        var box = ColumnRect.FromSize(0, 0, 1, 1).Middle(outer.Width, outer.Depth).Box(0, outer.Height - 1);
        var bedrock = centre is { } held ? box.Centred(held) : (BlockCuboid?)null;
        var parts = new JsonArray(Part("body", box.Blocks().Where(at => bedrock?.Contains(at.X, at.Y, at.Z) != true), id));
        if (bedrock is { } laid) parts.Add(Part("core", laid.Blocks(), Bedrock));

        var named = $"{outer.Width}x{outer.Height}x{outer.Depth}";
        var presetCore = word switch { "cube-3" => new BlockSize(1, 1, 1), "cube-4" => new BlockSize(2, 2, 2), _ => (BlockSize?)null };
        var library = (outer, centre, id) == (new BlockSize(1, 1, 1), null, Obsidian) ? "pillar-1"
            : (outer, centre, id) == (new BlockSize(1, 2, 1), null, Obsidian) ? "pillar-2"
            : (outer, centre, id) == (new BlockSize(1, 3, 1), null, Obsidian) ? "pillar-3"
            : (outer, centre, id) == (new BlockSize(3, 3, 3), new BlockSize(1, 1, 1), EnderStone) ? "cube-3"
            : (outer, centre, id) == (new BlockSize(4, 4, 4), new BlockSize(2, 2, 2), EnderStone) ? "cube-4" : null;
        var name = library ?? $"monument-{named}-{material.Replace(' ', '-')}"
            + (centre is { } c && centre != presetCore ? $"-bedrock-{c.Width}x{c.Height}x{c.Depth}" : centre is null && presetCore is not null ? "-solid" : "");
        return new Recipe(name, new JsonObject { ["kind"] = "blocks", ["parts"] = parts }, material);
    }

    /// <summary>The recipe of a core, or null where its lava has no side.</summary>
    /// <param name="lava">The stored width of its lava.</param>
    /// <param name="lavaHeight">The stored courses of its lava.</param>
    /// <param name="openTop">Whether its lava is open to the sky.</param>
    public static Recipe? Core(int lava, int lavaHeight, bool openTop)
    {
        if (lava < 1 || lavaHeight < 1) return null;
        int side = lava + 2, height = lavaHeight + (openTop ? 1 : 2);
        var box = ColumnRect.FromSize(0, 0, 1, 1).Middle(side, side).Box(0, height - 1);
        var held = box.Expand(-1);
        if (openTop) held = held with { MaxY = box.MaxY };
        var parts = new JsonArray(
            Part("casing", box.Blocks().Where(at => !held.Contains(at.X, at.Y, at.Z)), Obsidian),
            Part("lava", held.Blocks(), StationaryLava));

        var library = (lava, lavaHeight, openTop) switch
        {
            (3, 3, false) => "core-5", (3, 3, true) => "core-5-open", (2, 2, false) => "core-4",
            (4, 4, false) => "core-6", (5, 5, false) => "core-7", _ => null,
        };
        var name = library ?? $"core-{side}x{height}x{side}" + (openTop ? "-open" : "");
        return new Recipe(name, new JsonObject { ["kind"] = "blocks", ["parts"] = parts });
    }

    private static (string Material, int Id) Built(string? materials, int blocks)
    {
        var (word, id) = Match(materials) ?? ("obsidian", Obsidian);
        var stored = Match(materials) is null ? word : materials!;
        return id == Obsidian && blocks > ObsidianLimit ? ("ender stone", EnderStone) : (stored, id);
    }

    private static (string Word, int Id)? Match(string? materials) => string.IsNullOrWhiteSpace(materials) ? null
        : PgmStudio.Minecraft.Palette.Blocks.Matching(materials)
            .Where(block => (block.Data ?? 0) == 0 && Materials.Any(known => known.Id == block.Id))
            .Select(block => ((string, int)?)(Materials.First(known => known.Id == block.Id))).FirstOrDefault();

    private static JsonObject Part(string name, IEnumerable<BlockPlace> blocks, int id) => new()
    {
        ["name"] = name,
        ["blocks"] = new JsonArray([.. blocks.Select(at => (JsonNode)new JsonArray(at.X, at.Y, at.Z, id, 0))]),
    };
}
