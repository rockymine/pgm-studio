using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Measures;

/// <summary>One walk to what is sought.</summary>
/// <param name="From">The spawn it starts at.</param>
/// <param name="Places">Its places in order.</param>
/// <param name="Length">Its length in blocks.</param>
/// <param name="SeenAhead">The share walked when first seen looking ahead, or null.</param>
/// <param name="SeenAround">The share walked when first seen turning round, or null.</param>
/// <param name="Hiders">What hides it at each place before it is seen ahead.</param>
public sealed record Approach(Placed From, IReadOnlyList<WalkPlace> Places, int Length, double? SeenAhead, double? SeenAround, IReadOnlyList<BlockPlace> Hiders);

/// <summary>One place of a way with what a player meets there.</summary>
/// <param name="Glance">What the player sees of the target.</param>
/// <param name="Roofed">Whether something solid stands over it.</param>
/// <param name="Width">The widest free square through it, at most <see cref="WayStations.WidestRead"/> blocks.</param>
/// <param name="Grade">The slope of the stretch ahead in degrees, negative where it falls.</param>
/// <param name="Breadth">The ground across the way, in blocks.</param>
public sealed record WayStation(Glance Glance, bool Roofed, int Width, int Grade, int Breadth);

/// <summary>A way read at each of its places.</summary>
/// <param name="Each">Its places in order, at least one.</param>
/// <param name="Climb">Its steepest climb, or null.</param>
/// <param name="Narrowest">Its narrowest stretch, or null.</param>
public sealed record WayStations(IReadOnlyList<WayStation> Each, WalkClimb? Climb, WalkNarrow? Narrowest)
{
    /// <summary>The share of its places under a roof.</summary>
    public double Roofed => (double)Each.Count(station => station.Roofed) / Each.Count;

    /// <summary>How often it passes between open sky and a roof.</summary>
    public int SkySwitches => Each.Zip(Each.Skip(1)).Count(step => step.First.Roofed != step.Second.Roofed);

    /// <summary>The open blocks over a free square.</summary>
    public const int ClearHigh = 3;

    /// <summary>The widest free square a station reads, in blocks.</summary>
    public const int WidestRead = 8;

    /// <summary>The first narrowest place further than <see cref="WalkWidth.Allowed"/> from both ends, or null where the way has none.</summary>
    public WayStation? Tightest => Each
        .Where(station => Far(station, Each[0]) && Far(station, Each[^1]))
        .MinBy(station => station.Width);

    private static bool Far(WayStation station, WayStation end) => station.Glance.Place.Cell.StepsTo(end.Glance.Place.Cell) > WalkWidth.Allowed;

    /// <summary>What a player walking <paramref name="places"/> to <paramref name="sought"/> meets.</summary>
    public static WayStations Of(Space space, Sought sought, IReadOnlyList<WalkPlace> places)
    {
        var (world, ground) = (space.World!, sought.Ground);
        var (grades, breadths) = (WalkGrade.Grades(places, ground.BlocksPerCell), places.Select((_, index) => WalkGrade.Breadth(places, index, ground)).ToList());
        return new WayStations(
        [
            .. Sight.Along(places, ground.BlocksPerCell, sought.Box, Sightline.Stops(world)).Select((glance, index) =>
                new WayStation(glance, !ground.UnderSky(glance.Place), WalkWidth.Across(ground, glance.Place, ClearHigh, WidestRead), grades[index], breadths[index])),
        ], WalkGrade.Steepest(places, ground.BlocksPerCell), WalkGrade.Narrowest(places, breadths, ground.BlocksPerCell));
    }
}
