using System.Globalization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The range a measured value is held to.</summary>
/// <param name="Name">The limit's name, as the constant holding it is named.</param>
/// <param name="Low">Its lower edge, itself allowed, or null where open.</param>
/// <param name="High">Its upper edge, itself allowed, or null where open.</param>
/// <param name="Unit">The unit of its numbers.</param>
/// <param name="Counts">The things a count adds up, or null.</param>
public sealed record Limit(string Name, double? Low, double? High, MeasureUnit Unit, string? Counts = null)
{
    /// <summary>A limit met from <paramref name="low"/> up.</summary>
    public static Limit Least(string name, double low, MeasureUnit unit, string? counts = null) => new(name, low, null, unit, counts);

    /// <summary>A limit met up to <paramref name="high"/>.</summary>
    public static Limit Most(string name, double high, MeasureUnit unit, string? counts = null) => new(name, null, high, unit, counts);

    /// <summary>A limit met by <paramref name="value"/> alone.</summary>
    public static Limit Exactly(string name, double value, MeasureUnit unit, string? counts = null) => new(name, value, value, unit, counts);

    /// <summary>Its lower edge as a whole number, 0 where open.</summary>
    public int Lowest => (int)(Low ?? 0);

    /// <summary>Its upper edge as a whole number, 0 where open.</summary>
    public int Highest => (int)(High ?? 0);

    /// <summary>The range in words, without its unit: "3 to 4", "exactly 3", "at least 3" or "at most 4".</summary>
    public string Words => (Low, High) switch
    {
        ({ } low, { } high) when low == high => $"exactly {Number(low)}",
        ({ } low, { } high) => $"{Number(low)} to {Number(high)}",
        ({ } low, null) => $"at least {Number(low)}",
        (null, { } high) => $"at most {Number(high)}",
        _ => "any",
    };

    /// <summary>The range in words with its unit: "3 to 4 times".</summary>
    public string Spoken => $"{Words} {Counts ?? Unit.Spoken()}";

    /// <summary>The first whole value past the limit, past its upper edge where it has one.</summary>
    public int Broken => (int)(High + 1 ?? Low - 1 ?? 0);

    /// <summary>How far <paramref name="value"/> lies outside, counted in half the range's width, or a tenth of the edge without one.</summary>
    public double Outside(double value) =>
        value < Low ? (Low.Value - value) / HalfWidth
        : value > High ? (value - High.Value) / HalfWidth
        : 0;

    private double HalfWidth
    {
        get
        {
            if (High - Low is { } width && width / 2 > Flat) return width / 2;
            var tenth = Math.Abs(High ?? Low ?? 0) * 0.1;
            return tenth > Flat ? tenth : 1;
        }
    }

    private const double Flat = 1e-9;

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
