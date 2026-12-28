/// <summary>The world-scan parquet a check reads, in the shape the scan writes it.</summary>
public static class FeatureData
{
    public static async Task<List<Dictionary<string, object?>>> ReadParquet(string path)
    {
        await using var stream = File.OpenRead(path);
        var result = await Parquet.Serialization.ParquetSerializer.DeserializeUntypedAsync(stream);
        return [.. result.Data.Select(row => row.ToDictionary(cell => cell.Key, cell => (object?)cell.Value))];
    }
}
