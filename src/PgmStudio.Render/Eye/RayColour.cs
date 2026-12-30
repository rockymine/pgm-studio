namespace PgmStudio.Render.Eye;

/// <summary>The colour a ray gathers from front to back, until what it has met lets nothing more through.</summary>
internal struct RayColour()
{
    private const double Shut = 0.02;

    private double _red, _green, _blue;

    private double _through = 1;

    /// <summary>Whether nothing behind can change the colour.</summary>
    public readonly bool Full => _through < Shut;

    /// <summary>Lays a colour behind what was gathered, covering <paramref name="alpha"/> of what shows
    /// through.</summary>
    public void Add(int colour, double alpha)
    {
        var share = _through * alpha;
        _red += ((colour >> 16) & 0xFF) * share;
        _green += ((colour >> 8) & 0xFF) * share;
        _blue += (colour & 0xFF) * share;
        _through -= share;
    }

    /// <summary>The colour with <paramref name="behind"/> showing through what is left.</summary>
    public readonly int Over(int behind)
    {
        var red = Math.Min(255, _red + ((behind >> 16) & 0xFF) * _through);
        var green = Math.Min(255, _green + ((behind >> 8) & 0xFF) * _through);
        var blue = Math.Min(255, _blue + (behind & 0xFF) * _through);
        return ((int)Math.Round(red) << 16) | ((int)Math.Round(green) << 8) | (int)Math.Round(blue);
    }
}
