using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>A narrow stretch of land along a way, between wider land on both sides.</summary>
/// <param name="At">The station of its narrowest land.</param>
/// <param name="Width">The narrowest land's breadth.</param>
/// <param name="Wider">The widest land within <see cref="Necks.Beyond"/> stations past it.</param>
/// <param name="First">The first station of land no wider than half again the neck.</param>
/// <param name="Last">The last such station.</param>
public sealed record Neck(int At, int Width, int Wider, int First, int Last);

/// <summary>Finds the narrow stretches of a way over land.</summary>
public static class Necks
{
    /// <summary>The most a neck holds of the breadth on either side, as a share.</summary>
    public const double Dip = 0.6;

    /// <summary>How many stations past a neck its wider side is read over.</summary>
    public const int Beyond = 30;

    /// <summary>How far round a station a square of land holding it is looked for.</summary>
    public const int Reach = 40;

    /// <summary>The first neck along <paramref name="breadth"/>, or null.</summary>
    public static Neck? Find(IReadOnlyList<int> breadth)
    {
        for (var station = 3; station < breadth.Count; station++)
        {
            var before = breadth.Take(station).Max();
            if (breadth[station] > Dip * before) continue;
            var narrowest = station;
            while (narrowest + 1 < breadth.Count && breadth[narrowest + 1] <= breadth[narrowest]) narrowest++;
            var wider = breadth.Skip(narrowest).Take(Beyond).Max();
            if (breadth[narrowest] > Dip * wider) continue;
            var (first, last) = (narrowest, narrowest);
            while (last + 1 < breadth.Count && breadth[last + 1] <= 1.5 * breadth[narrowest]) last++;
            while (first - 1 >= 0 && breadth[first - 1] <= 1.5 * breadth[narrowest]) first--;
            return new Neck(narrowest, breadth[narrowest], wider, first, last);
        }
        return null;
    }
}
