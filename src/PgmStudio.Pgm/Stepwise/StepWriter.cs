using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Stepwise;

/// <summary>The one way a step changes a <see cref="GroundVolume"/>: it reads places, places blocks and cuts them,
/// and the writer keeps the step's entry in the record. A position is a world position, folded onto the drawn part,
/// and a position off the board is passed over.</summary>
public sealed class StepWriter
{
    private readonly GroundVolume volume;
    private readonly GroundRecord record;
    private readonly short owner;
    private readonly string name;
    private readonly List<string> read = [];
    private readonly Dictionary<long, short> ownerBefore = [];

    internal StepWriter(GroundVolume volume, GroundRecord record, string name)
    {
        this.volume = volume;
        this.record = record;
        this.name = name;
        owner = (short)record.Entries.Count;
    }

    /// <summary>The board's place <paramref name="placeId"/>, noted as read by the step. Throws where the board has
    /// no such place.</summary>
    public Place Read(string placeId)
    {
        var place = volume.Board.PlaceOf(placeId)
            ?? throw new ArgumentException($"step '{name}' reads the place '{placeId}', which the board does not have", nameof(placeId));
        if (!read.Contains(placeId)) read.Add(placeId);
        return place;
    }

    /// <summary>Place <paramref name="block"/> at a world position, the step owning it.</summary>
    public void Place(int x, int y, int z, (int Id, int Data) block)
    {
        if (volume.IndexOf(x, y, z) is not { } index) return;
        ownerBefore.TryAdd(index, volume.Owner(index));
        volume.Set(index, block, owner);
    }

    /// <summary>Cut the block at a world position to air.</summary>
    public void Cut(int x, int y, int z)
    {
        if (volume.IndexOf(x, y, z) is not { } index) return;
        ownerBefore.TryAdd(index, volume.Owner(index));
        volume.Set(index, (0, 0), owner);
    }

    /// <summary>The step's entry: what it read, the runs it owns that it placed, and the runs it took from the steps
    /// before it, each named by the step it took them from.</summary>
    internal StepEntry Entry()
    {
        var placed = new List<(int X, int Y, int Z, string Layer)>();
        var cut = new List<(int X, int Y, int Z, string Layer)>();
        foreach (var (index, before) in ownerBefore)
        {
            var now = volume.Owner(index);
            var (x, y, z) = volume.PositionOf(index);
            if (now == owner && before != owner) placed.Add((x, y, z, name));
            if (before != GroundVolume.Nobody && before != owner && now != before) cut.Add((x, y, z, record.Entries[before].Name));
        }
        return new StepEntry(name, [.. read], Runs(placed), Runs(cut));
    }

    private static List<ColumnSegment> Runs(List<(int X, int Y, int Z, string Layer)> blocks)
    {
        var runs = new List<ColumnSegment>();
        foreach (var column in blocks.GroupBy(block => (block.X, block.Z, block.Layer)).OrderBy(group => group.Key.X).ThenBy(group => group.Key.Z).ThenBy(group => group.Key.Layer, StringComparer.Ordinal))
        {
            var courses = column.Select(block => block.Y).Order().ToList();
            var floor = courses[0];
            for (var i = 1; i <= courses.Count; i++)
            {
                if (i < courses.Count && courses[i] == courses[i - 1] + 1) continue;
                runs.Add(new ColumnSegment(column.Key.X, column.Key.Z, floor, courses[i - 1] + 1, column.Key.Layer));
                if (i < courses.Count) floor = courses[i];
            }
        }
        return runs;
    }
}
