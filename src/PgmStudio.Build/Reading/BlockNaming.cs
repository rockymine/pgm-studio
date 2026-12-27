using System.Text.Json.Nodes;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Reads the block names a document states beside or in place of a block's id and data.</summary>
public static class BlockNaming
{
    private static readonly (string Id, string? Data, string Name)[] Fields =
    [
        ("block", "data", "blockName"),
        ("hostBlock", "hostData", "hostBlockName"),
        ("fillBlock", "fillData", "fillBlockName"),
        ("slab", "slabData", "slabName"),
        ("stair", null, "stairName"),
        ("railBlock", null, "railBlockName"),
    ];

    private static readonly HashSet<string> Named = [MaterialKind.Solid, MaterialKind.LogChecker, MaterialKind.LaidLog];

    /// <summary>The field in which a material of this kind states its block by name.</summary>
    /// <param name="kind">The material kind.</param>
    public static string? NameField(string kind) =>
        kind == MaterialKind.TeamTint ? "blockName" : Named.Contains(kind) ? "name" : null;

    /// <summary>The field that may name the block <paramref name="field"/> states by number, or null.</summary>
    /// <param name="shape">The material or house part that carries the field.</param>
    /// <param name="field">The field, as a document writes it.</param>
    public static string? Beside(Type shape, string field) =>
        shape == typeof(SolidMaterial) || shape == typeof(LaidLogMaterial) || shape == typeof(LogCheckerMaterial)
            ? field == "id" ? "name" : null
        : shape == typeof(TeamTintedMaterial) ? field == "blockId" ? "blockName" : null
        : shape.Namespace == typeof(HouseStyle).Namespace ? Fields.FirstOrDefault(known => known.Id == field).Name : null;

    /// <summary>Writes the numbers each stated name means and takes the name out, in one object of a document.</summary>
    /// <param name="node">The object, changed in place.</param>
    /// <param name="path">Where it stands in the document.</param>
    /// <exception cref="DocumentFault">The name is no block's, or the numbers beside it are another's.</exception>
    public static void Resolve(JsonObject node, string path)
    {
        var kind = node["kind"].Word();
        if (kind is not null && NameField(kind) is { } named)
            Resolve(node, path, kind == MaterialKind.TeamTint ? "blockId" : "id", kind == MaterialKind.TeamTint ? null : "data", named);
        foreach (var (id, data, name) in Fields) Resolve(node, path, id, data, name);
    }

    private static void Resolve(JsonObject node, string path, string idField, string? dataField, string nameField)
    {
        if (node[nameField].Word() is not { } name) return;
        var where = path.Length == 0 ? nameField : $"{path}.{nameField}";
        if (Blocks.Named(name) is not { } block)
            throw new DocumentFault(where, $"names '{name}', which is no block of the catalogue at GET /api/blocks");

        var id = node[idField].Number() ?? block.Id;
        var data = dataField is null ? null : node[dataField].Number();
        if (!Means(id, data ?? block.Data, name))
            throw new DocumentFault(where, $"names '{name}', which is {block.Id}:{block.Data}, and the numbers beside it are "
                + $"{id}{(data is { } stated ? $":{stated}" : "")}, which is '{Blocks.Name(id, data ?? 0)}'");

        node[idField] = id;
        if (dataField is not null) node[dataField] = data ?? block.Data;
        node.Remove(nameField);
    }

    private static bool Means(int id, int data, string name) =>
        Blocks.Named(name) is { } block && block.Id == id
        && (block == Blocks.At(id, data) || (block == Blocks.At(id, -1) && block != Blocks.At(id, 0)));
}
