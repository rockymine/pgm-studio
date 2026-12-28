using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>Writes the pieces the dressing declined to place, as a file beside the region files.</summary>
public static class DressingReportFile
{
    private const string FileName = "dressing-report.json";

    private sealed record Sidecar(
        [property: JsonPropertyName("dropped")] IReadOnlyList<Finding> Dropped);

    /// <summary>Web defaults, so the keys are the camelCase ones the same findings carry over HTTP.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Write the report into <paramref name="regionDir"/> when anything was dropped; remove a stale
    /// one when nothing was, so a rebuild that fixed every drop does not leave last build's report standing.</summary>
    public static void Write(IReadOnlyList<Finding>? declines, string regionDir)
    {
        var path = Path.Combine(regionDir, FileName);
        if (declines is not { Count: > 0 })
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        Directory.CreateDirectory(regionDir);
        File.WriteAllText(path, JsonSerializer.Serialize(new Sidecar(declines), Json));
    }
}
