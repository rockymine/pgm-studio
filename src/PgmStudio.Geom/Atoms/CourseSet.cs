using System.Numerics;

namespace PgmStudio.Geom;

/// <summary>A set of courses of one column, 0 to 255, equal to another set with the same members.</summary>
public readonly record struct CourseSet
{
    /// <summary>The number of courses a column holds.</summary>
    public const int Height = 256;

    private readonly ulong _first, _second, _third, _fourth;

    private CourseSet(ulong first, ulong second, ulong third, ulong fourth) =>
        (_first, _second, _third, _fourth) = (first, second, third, fourth);

    /// <summary>Every course from <paramref name="floor"/> to <paramref name="top"/>, both included.</summary>
    public static CourseSet Span(int floor, int top)
    {
        return new CourseSet(Bits(0), Bits(64), Bits(128), Bits(192));

        ulong Bits(int start)
        {
            var (from, to) = (Math.Max(floor - start, 0), Math.Min(top - start, 63));
            return from > to ? 0 : (ulong.MaxValue << from) & (ulong.MaxValue >> (63 - to));
        }
    }

    /// <summary>This set with <paramref name="course"/> added.</summary>
    public CourseSet With(int course)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(course);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(course, Height);
        var bit = 1UL << (course & 63);
        return (course >> 6) switch
        {
            0 => new CourseSet(_first | bit, _second, _third, _fourth),
            1 => new CourseSet(_first, _second | bit, _third, _fourth),
            2 => new CourseSet(_first, _second, _third | bit, _fourth),
            _ => new CourseSet(_first, _second, _third, _fourth | bit),
        };
    }

    /// <summary>Every course in this set or in <paramref name="other"/>.</summary>
    public CourseSet Union(CourseSet other) =>
        new(_first | other._first, _second | other._second, _third | other._third, _fourth | other._fourth);

    /// <summary>Every course in this set and in <paramref name="other"/>.</summary>
    public CourseSet Intersect(CourseSet other) =>
        new(_first & other._first, _second & other._second, _third & other._third, _fourth & other._fourth);

    /// <summary>Every course in this set and not in <paramref name="other"/>.</summary>
    public CourseSet Except(CourseSet other) =>
        new(_first & ~other._first, _second & ~other._second, _third & ~other._third, _fourth & ~other._fourth);

    /// <summary>Whether <paramref name="course"/> is in the set.</summary>
    public bool Contains(int course) => course is >= 0 and < Height && (Word(course >> 6) & (1UL << (course & 63))) != 0;

    /// <summary>Whether the set holds no course.</summary>
    public bool IsEmpty => (_first | _second | _third | _fourth) == 0;

    /// <summary>How many courses the set holds.</summary>
    public int Count => BitOperations.PopCount(_first) + BitOperations.PopCount(_second)
                        + BitOperations.PopCount(_third) + BitOperations.PopCount(_fourth);

    /// <summary>The lowest course in the set, or -1 for an empty set.</summary>
    public int Lowest
    {
        get
        {
            for (var word = 0; word < 4; word++)
                if (Word(word) is not 0 and var bits) return word * 64 + BitOperations.TrailingZeroCount(bits);
            return -1;
        }
    }

    /// <summary>The highest course in the set, or -1 for an empty set.</summary>
    public int Highest
    {
        get
        {
            for (var word = 3; word >= 0; word--)
                if (Word(word) is not 0 and var bits) return word * 64 + 63 - BitOperations.LeadingZeroCount(bits);
            return -1;
        }
    }

    /// <summary>Whether the set is one unbroken run of courses.</summary>
    public bool IsRun => !IsEmpty && Count == Highest - Lowest + 1;

    /// <summary>The set as unbroken runs of courses, lowest first.</summary>
    public IEnumerable<(int Floor, int TopCourse)> Runs()
    {
        var floor = -1;
        for (var course = Math.Max(Lowest, 0); course <= Highest + 1; course++)
        {
            var held = Contains(course);
            if (held && floor < 0) floor = course;
            else if (!held && floor >= 0)
            {
                yield return (floor, course - 1);
                floor = -1;
            }
        }
    }

    /// <summary>Every course in the set, lowest first.</summary>
    public IEnumerable<int> Courses()
    {
        foreach (var (floor, top) in Runs())
            for (var course = floor; course <= top; course++) yield return course;
    }

    /// <summary>This set moved one course up, the top course dropping off.</summary>
    public CourseSet Up() =>
        new(_first << 1, (_second << 1) | (_first >> 63), (_third << 1) | (_second >> 63), (_fourth << 1) | (_third >> 63));

    /// <summary>This set moved one course down, course 0 dropping off.</summary>
    public CourseSet Down() =>
        new((_first >> 1) | (_second << 63), (_second >> 1) | (_third << 63), (_third >> 1) | (_fourth << 63), _fourth >> 1);

    /// <summary>This set moved <paramref name="by"/> courses up, or down where it is negative.</summary>
    public CourseSet Shifted(int by)
    {
        var moved = this;
        for (var step = 0; step < Math.Abs(by); step++) moved = by > 0 ? moved.Up() : moved.Down();
        return moved;
    }

    /// <summary>The fewest courses from this set to <paramref name="other"/>, 0 when sharing one, -1 when either is empty.</summary>
    public int NearestTo(CourseSet other)
    {
        if (IsEmpty || other.IsEmpty) return -1;
        var (up, down) = (this, this);
        for (var apart = 0; ; apart++)
        {
            if (!up.Intersect(other).IsEmpty || !down.Intersect(other).IsEmpty) return apart;
            (up, down) = (up.Up(), down.Down());
        }
    }

    private ulong Word(int index) => index switch { 0 => _first, 1 => _second, 2 => _third, _ => _fourth };
}
