using PgmStudio.Geom;

namespace PgmStudio.Domain;

/// <summary>The record of a stepwise ground: one entry per step in the order the steps ran. A block's owner is
/// the step whose entry placed it last and that no later entry cut.</summary>
/// <param name="Entries">The entries in the order the steps ran.</param>
public sealed record GroundRecord(IReadOnlyList<StepEntry> Entries)
{
    /// <summary>The entry of the step named <paramref name="name"/>, or null where no step of that name ran.</summary>
    public StepEntry? Entry(string name) => Entries.FirstOrDefault(entry => entry.Name == name);
}

/// <summary>What one step of a stepwise ground did, over the drawn part.</summary>
/// <param name="Name">The step's name.</param>
/// <param name="Read">The places the step read, by id, in the order it read them.</param>
/// <param name="Placed">The runs of blocks the step placed and still owned when it ended; each run's layer is the
/// step's name.</param>
/// <param name="Cut">The runs of blocks the step took from earlier steps, by cutting them or by placing over them;
/// each run's layer is the name of the step that owned them.</param>
public sealed record StepEntry(
    string Name, IReadOnlyList<string> Read, IReadOnlyList<ColumnSegment> Placed, IReadOnlyList<ColumnSegment> Cut);
