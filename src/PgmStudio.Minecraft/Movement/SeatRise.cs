using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>How high the seat at a goal stands over the columns round it.</summary>
/// <param name="Rise">The median drop from the seat to the ground, in blocks.</param>
/// <param name="FallenShare">The share of columns too deep to climb back from, void included.</param>
/// <param name="VoidShare">The share of columns with no ground.</param>
/// <param name="Columns">How many columns were read.</param>
/// <param name="Platform">How many columns hold ground within a step of the seat.</param>
public sealed record SeatRise(int Rise, double FallenShare, double VoidShare, int Columns, int Platform)
{
    /// <summary>How far round a goal's box its ground is read, in columns.</summary>
    public const int Margin = 4;

    /// <summary>The rise of <paramref name="seat"/> over the ground round <paramref name="box"/>.</summary>
    public static SeatRise Of(BlockCuboid box, WalkPlace seat, WalkGround ground)
    {
        var drops = new List<int>();
        int columns = 0, fallen = 0, empty = 0, platform = 0;
        foreach (var cell in Geom.Columns.Of(box.Footprint.Grown(Margin)).Where(cell => !box.Footprint.Contains(cell)))
        {
            columns++;
            if (!ground.Floors.TryGetValue(cell, out var floors) || floors.Length == 0)
            {
                empty++;
                fallen++;
                continue;
            }
            if (floors.Any(place => Math.Abs(place.Y - seat.Y) <= Step.MaxWalk)) platform++;
            var under = floors.Where(place => place.Y <= seat.Y + Step.MaxWalk).Select(place => place.Y)
                .DefaultIfEmpty(seat.Y).Max();
            var drop = Math.Max(0, seat.Y - under);
            drops.Add(drop);
            if (drop > Step.OneBlockClimb) fallen++;
        }
        drops.Sort();
        return new SeatRise(drops.Count == 0 ? 0 : drops[drops.Count / 2], columns == 0 ? 0 : (double)fallen / columns,
            columns == 0 ? 0 : (double)empty / columns, columns, platform);
    }
}
