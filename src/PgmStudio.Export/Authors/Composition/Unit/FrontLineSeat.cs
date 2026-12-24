using PgmStudio.Geom;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Where a front line lies along the front of its hub.</summary>
/// <param name="Face">The stretch it takes, counted from the hub's low corner.</param>
/// <param name="Ground">The stretches of the hub's front that hold ground, in order.</param>
/// <param name="Length">How long the hub's front is.</param>
public sealed record FrontLineSeat(Span Face, IReadOnlyList<Span> Ground, int Length)
{
    /// <summary>How far it reaches past the two corners of the hub together.</summary>
    public int PastHub => Math.Max(0, -Face.Min) + Math.Max(0, Face.Max - Length);

    /// <summary>How far its middle lies from the middle of the hub.</summary>
    public double OffMiddle => Math.Abs(Face.Min - (Length - Face.Length) / 2.0);

    /// <summary>Whether it shares ground with the hub, and every stretch it shares is <paramref name="lane"/> wide.</summary>
    public bool Meets(int lane)
    {
        var shared = Ground.Select(ground => ground.Shared(Face)).Where(length => length > 0).ToList();
        return shared.Count > 0 && shared.All(length => length >= ComposerNumbers.FrontLineShared.Lowest * lane);
    }

    /// <summary>Whether one of its ends touches the ground of the hub at a corner only.</summary>
    public bool TouchesACorner => (Holds(Face.Min - 1) && !Holds(Face.Min)) || (Holds(Face.Max) && !Holds(Face.Last));

    /// <summary>Whether it closes every bay in the front of the hub.</summary>
    public bool ClosesBays => Ground.Zip(Ground.Skip(1)).All(bay => Face.Min <= bay.First.Max && Face.Max >= bay.Second.Min);

    private bool Holds(int at) => Ground.Any(ground => ground.Contains(at));
}
