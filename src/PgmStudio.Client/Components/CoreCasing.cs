namespace PgmStudio.Client.Components;

/// <summary>
/// The casing a core's interior implies, for the client; <c>CoreCasingDriftTests</c> holds it to
/// <c>ObjectiveDefaults.CoreCasing</c>.
/// </summary>
public static class CoreCasing
{
    private const int Shell = 1;

    /// <summary>The casing's footprint and height around <paramref name="lava"/> blocks of lava,
    /// <paramref name="lavaHeight"/> courses deep.</summary>
    public static (int Size, int Height) Of(int lava, int lavaHeight, bool openTop)
        => (lava + 2 * Shell, lavaHeight + (openTop ? Shell : 2 * Shell));
}
