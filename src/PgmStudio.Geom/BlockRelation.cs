namespace PgmStudio.Geom;

/// <summary>How two block sets lie in space: the steps and straight distance between their nearest blocks, and the faces they share.</summary>
/// <param name="Reach">Fewest steps over the 26 neighbours, 0 when sharing a block.</param>
/// <param name="Distance">Straight length of the air between their nearest blocks.</param>
/// <param name="Faces">How many block faces the two sets share.</param>
public readonly record struct BlockRelation(int Reach, double Distance, int Faces)
{
    /// <summary>What an empty set answers against anything.</summary>
    public static readonly BlockRelation Unrelated = new(int.MaxValue, double.PositiveInfinity, 0);

    /// <summary>Whether they share a block.</summary>
    public bool Overlaps => Reach == 0;

    /// <summary>Whether they touch in any way, along a face, an edge or at a corner.</summary>
    public bool Touches => Reach <= 1;

    /// <summary>Whether they touch only along an edge or at a corner, sharing no face and no block.</summary>
    public bool TouchesOnlyAtCorners => Reach == 1 && Faces == 0;

    /// <summary>The blocks between them along the fewest steps: 0 where they touch, 1 where one block of air parts them.</summary>
    public int Gap => Math.Max(0, Reach - 1);

    /// <summary>The relation of two sets of blocks, each a column with the courses it holds.</summary>
    public static BlockRelation Of(IReadOnlyDictionary<(int X, int Z), CourseSet> a, IReadOnlyDictionary<(int X, int Z), CourseSet> b)
    {
        var (reach, distance, faces) = (int.MaxValue, double.PositiveInfinity, 0);
        foreach (var (from, here) in a)
        {
            if (here.IsEmpty) continue;
            foreach (var (to, there) in b)
            {
                if (there.IsEmpty) continue;
                int acrossX = Math.Abs(from.X - to.X), acrossZ = Math.Abs(from.Z - to.Z);
                var plan = Math.Max(acrossX, acrossZ);
                if (plan > reach && plan - 1 > distance) continue;
                if (acrossX + acrossZ == 0)
                    faces += here.Up().Intersect(there).Count + here.Down().Intersect(there).Count;
                else if (acrossX + acrossZ == 1)
                    faces += here.Intersect(there).Count;
                var rise = here.NearestTo(there);
                reach = Math.Min(reach, Math.Max(plan, rise));
                distance = Math.Min(distance, Straight(acrossX - 1, rise - 1, acrossZ - 1));
            }
        }
        return reach == int.MaxValue ? Unrelated : new(reach, reach <= 1 ? 0 : distance, faces);
    }

    private static double Straight(int gapX, int gapY, int gapZ)
    {
        (gapX, gapY, gapZ) = (Math.Max(0, gapX), Math.Max(0, gapY), Math.Max(0, gapZ));
        return Math.Sqrt((double)gapX * gapX + (double)gapY * gapY + (double)gapZ * gapZ);
    }
}
