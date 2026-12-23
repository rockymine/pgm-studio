using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Derive;

/// <summary>What a build zone joins.</summary>
public enum ZoneJoin
{
    /// <summary>The land of two teams.</summary>
    Teams,

    /// <summary>The parts of one team's side, on its way from its spawn to its wool.</summary>
    OwnSide,

    /// <summary>Neither.</summary>
    Neither,
}

/// <summary>Who reaches an island without a spawn or a wool.</summary>
public enum StoneReach
{
    /// <summary>The island has a spawn or a wool.</summary>
    NoStone,

    /// <summary>One team, on its way from its spawn to its wool.</summary>
    OneTeam,

    /// <summary>Anyone.</summary>
    Shared,
}

/// <summary>One connected build zone.</summary>
/// <param name="Joins">What it joins.</param>
/// <param name="Cells">Its cells.</param>
/// <param name="Owned">The islands beside it that a team owns, by index.</param>
public sealed record BoardZone(ZoneJoin Joins, HashSet<(int X, int Z)> Cells, IReadOnlySet<int> Owned);

/// <summary>The structure of one board as <see cref="BoardDeriver.Derive"/> reads it, in cells.</summary>
/// <param name="Cell">The blocks of a cell.</param>
/// <param name="Filled">The land's cells, each with its owner and image.</param>
/// <param name="Build">The cells a player may build in.</param>
/// <param name="Islands">The connected parts of the land.</param>
/// <param name="IslandOf">The island each standing cell lies on.</param>
/// <param name="Stones">Who reaches each island.</param>
/// <param name="Zones">The build zones.</param>
/// <param name="WoolRooms">The room of each wool at each image.</param>
/// <param name="Fronts">The edges of each front line.</param>
/// <param name="Holes">The empty places land and build zones enclose.</param>
/// <param name="Spaces">The empty spaces between the owners.</param>
public sealed record BoardStructure(
    int Cell,
    IReadOnlyDictionary<(int X, int Z), (string Owner, int K)> Filled,
    IReadOnlySet<(int X, int Z)> Build,
    IReadOnlyList<HashSet<(int X, int Z)>> Islands,
    IReadOnlyDictionary<(int X, int Z), int> IslandOf,
    IReadOnlyList<StoneReach> Stones,
    IReadOnlyList<BoardZone> Zones,
    IReadOnlyList<BoardWoolRoom> WoolRooms,
    IReadOnlyList<IReadOnlyList<BlockEdge>> Fronts,
    IReadOnlyList<Columns> Holes,
    IReadOnlyList<NegativeSpace> Spaces);
