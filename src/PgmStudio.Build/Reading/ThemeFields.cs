using PgmStudio.Build.Painting;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The checked fields of a palette.</summary>
public static class ThemeFields
{
    /// <summary>The material of every entry of every pattern; a wall that is off is not asked.</summary>
    public static IReadOnlyList<FieldRow<TerrainTheme>> Rows { get; } =
    [
        new FieldRow<TerrainTheme, object?>("palette", "rim, surface, fill, wall and every entry of a pattern", "material",
            TerrainThemeRules.MaterialMissing, Severity.Refusal, new AnyValue(),
            theme => Buckets(theme).SelectMany(bucket => TerrainThemeValidation.Nodes(bucket.Material, bucket.Field))
                .Select(node => new FieldPlace<object?>(node.Path, node.Material, $"the entry at `{node.Path}`")), MustState: true),
    ];

    private static IEnumerable<(string Field, TerrainMaterial? Material)> Buckets(TerrainTheme theme)
    {
        yield return ("rim", theme.Rim.Material);
        yield return ("surface", theme.Surface.Material);
        yield return ("fill", theme.Fill);
        if (theme.WallEnabled) yield return ("wall", theme.Wall);
    }
}
