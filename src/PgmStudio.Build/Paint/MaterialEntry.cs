using PgmStudio.Build.Painting;

namespace PgmStudio.Build.Paint;

/// <summary>One material another one picks from.</summary>
/// <param name="Field">The field that states it, from the material holding it.</param>
/// <param name="Material">What it lays, or null where the document left it out.</param>
/// <param name="Fallback">Whether it shows only where the pattern claims nothing.</param>
public readonly record struct MaterialEntry(string Field, TerrainMaterial? Material, bool Fallback = false)
{
    /// <summary>The entries of a list field, or one empty entry where the list is missing.</summary>
    public static IReadOnlyList<MaterialEntry> Listed<T>(string field, IReadOnlyList<T>? list, Func<T, TerrainMaterial?> material) =>
        list is null ? [new(field, null)] : [.. list.Select((stated, at) => new MaterialEntry($"{field}[{at}]", material(stated)))];
}

/// <summary>How a sampled pattern reads its field.</summary>
/// <param name="PeriodField">The field stating the period.</param>
/// <param name="Period">The width of one patch in blocks.</param>
/// <param name="Rise">The height of one patch in blocks, zero for a flat field.</param>
public readonly record struct Sampling(string PeriodField, int Period, int Rise);
