using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures;

/// <summary>The height differences where one stretch of ground meets the next, over the ground's tops.</summary>
public static class GroundJoins
{
    /// <summary>The least drop a lip is measured over: one more than a climb.</summary>
    public const int LipDrop = Step.MaxClimb + 1;

    /// <summary>How far past the inclines on both sides a drop reaches to be a lip.</summary>
    public const int LipExcess = 3;

    /// <summary>The blocks on each side of a drop its inclines are averaged over.</summary>
    public const int LipReach = 2;

    /// <summary>The fewest columns at one height, each with all eight neighbours at it, that make a flat.</summary>
    public const int FlatLeast = 40;

    /// <summary>How far out from a flat's rim the ground beside it is read.</summary>
    public const int FaceReach = 3;

    /// <summary>The least height the ground beside a flat stands above or below it for the rim to be a face.</summary>
    public const int FaceRise = 5;

    /// <summary>The columns of <paramref name="surface"/> a player can stand on, whatever hangs over them or lies on them.</summary>
    /// <param name="world">The built blocks.</param>
    /// <param name="surface">The first course over each column's ground.</param>
    public static IReadOnlyDictionary<(int X, int Z), int> Ground(IBlockSource world, IReadOnlyDictionary<(int X, int Z), int> surface)
    {
        return surface.Where(column => Stops(column.Key, column.Value - 1) && !InTheWay(column.Key, column.Value))
            .ToDictionary(column => column.Key, column => column.Value);

        bool InTheWay((int X, int Z) cell, int course) =>
            BlockRead.Of(world, cell.X, course, cell.Z) is { IsAir: false } block && !block.Is(BlockTag.Passed);

        bool Stops((int X, int Z) cell, int course) =>
            InTheWay(cell, course) && !BlockRead.Of(world, cell.X, course, cell.Z).Is(BlockTag.Liquid);
    }

    /// <summary>Each column above a drop steeper than the slopes beside it by <see cref="LipExcess"/> or more, with the drop.</summary>
    /// <param name="ground">The course each column of ground tops at.</param>
    public static IReadOnlyDictionary<(int X, int Z), int> Lips(IReadOnlyDictionary<(int X, int Z), int> ground)
    {
        var lips = new Dictionary<(int X, int Z), int>();
        foreach (var (cell, top) in ground)
            foreach (var (dx, dz) in Column.Steps(Neighbours.Four))
            {
                var under = ((Column)cell).Shifted(dx, dz);
                if (!ground.TryGetValue(under, out var beside) || top - beside < LipDrop) continue;
                var leadsIn = Math.Max(Incline(ground, cell, (-dx, -dz)) ?? 0, -(Incline(ground, under, (dx, dz)) ?? 0));
                if (top - beside - Math.Max(0, leadsIn) >= LipExcess) lips[cell] = Math.Max(top - beside, lips.GetValueOrDefault(cell));
            }
        return lips;
    }

    /// <summary>Each rim column of a flat with ground <see cref="FaceRise"/> or more off beside it, with how far off.</summary>
    /// <param name="ground">The course each column of ground tops at.</param>
    public static IReadOnlyDictionary<(int X, int Z), int> FlatFaces(IReadOnlyDictionary<(int X, int Z), int> ground)
    {
        var faces = new Dictionary<(int X, int Z), int>();
        var level = Columns.Of(ground.Where(column => ((Column)column.Key).Beside(Neighbours.Eight)
            .All(beside => ground.TryGetValue(beside, out var top) && top == column.Value)).Select(column => (Column)column.Key));
        foreach (var flat in level.Stretches(FlatLeast).Named)
            foreach (var cell in flat)
                foreach (var (dx, dz) in Column.Steps(Neighbours.Four))
                    if (!flat.Contains(cell.Shifted(dx, dz)) && ground.TryGetValue(Onward(cell, (dx, dz)).ElementAt(FaceReach), out var outside)
                        && Math.Abs(outside - ground[cell]) is var rise and >= FaceRise)
                        faces[cell] = Math.Max(rise, faces.GetValueOrDefault(cell));
        return faces;
    }

    private static double? Incline(IReadOnlyDictionary<(int X, int Z), int> ground, Column from, (int X, int Z) away)
    {
        var line = Onward(from, away).Take(LipReach + 1).Select(cell => ground.TryGetValue(cell, out var top) ? top : (int?)null).ToList();
        return line.Zip(line.Skip(1), (near, far) => far - near).Average();
    }

    private static IEnumerable<Column> Onward(Column from, (int X, int Z) step)
    {
        for (var at = from; ; at = at.Shifted(step.X, step.Z)) yield return at;
    }
}
