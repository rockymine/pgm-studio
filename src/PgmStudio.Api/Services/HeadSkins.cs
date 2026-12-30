using System.Collections.Concurrent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Render.Eye;
using PgmStudio.Render.Image;

namespace PgmStudio.Api.Services;

/// <summary>The skins player heads wear, fetched from Mojang's texture server before a picture is drawn.</summary>
public sealed class HeadSkins(IServiceScopeFactory scopes, ILogger<HeadSkins> log)
{
    private const int MostAtOnce = 64;

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5), Retry = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _missed = new(StringComparer.Ordinal);

    /// <summary>Fills <paramref name="set"/> with the skins of <paramref name="world"/>'s heads it lacks.</summary>
    public async Task FetchAsync(BlockTextureSet set, VoxelWorld world, CancellationToken ct)
    {
        var wanted = set.SkinsLacking(world)
            .Where(hash => !(_missed.TryGetValue(hash, out var at) && DateTimeOffset.UtcNow - at < Retry))
            .Take(MostAtOnce).ToList();
        if (wanted.Count == 0) return;

        using var scope = scopes.CreateScope();
        var mojang = scope.ServiceProvider.GetRequiredService<MojangClient>();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Wait);
        await Task.WhenAll(wanted.Select(async hash =>
        {
            try
            {
                if (await mojang.TextureAsync(hash, limit.Token) is { } png)
                {
                    set.Skins[hash] = PngReader.Decode(png);
                    return;
                }
            }
            catch (Exception fault) when (fault is HttpRequestException or TaskCanceledException or FormatException
                                              or IOException or InvalidDataException)
            {
                ct.ThrowIfCancellationRequested();
                log.LogWarning(fault, "A head's skin did not come: {Hash}", hash);
            }
            _missed[hash] = DateTimeOffset.UtcNow;
        }));
    }
}
