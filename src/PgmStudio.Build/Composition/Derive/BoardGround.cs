namespace PgmStudio.Build.Composition.Derive;

/// <summary>The ground a board's structure is read off, in cells.</summary>
/// <param name="Cell">How many blocks a cell spans.</param>
/// <param name="Filled">The land, by owner and symmetry image.</param>
/// <param name="Build">The cells a player may build in.</param>
/// <param name="SpawnOwners">The owners a spawn stands on.</param>
/// <param name="WoolOwners">The owners a wool room stands on.</param>
/// <param name="WoolRooms">Each wool's room at each image.</param>
public sealed record BoardGround(
    int Cell,
    Dictionary<(int X, int Z), (string Owner, int K)> Filled,
    HashSet<(int X, int Z)> Build,
    IReadOnlySet<string> SpawnOwners,
    IReadOnlySet<string> WoolOwners,
    IReadOnlyList<BoardWoolRoom> WoolRooms);

/// <summary>One wool's room at one image, in cells.</summary>
/// <param name="Cells">The cells the room covers.</param>
/// <param name="Walls">The cells that bar the way round an enclosure, or null.</param>
public sealed record BoardWoolRoom(HashSet<(int X, int Z)> Cells, IReadOnlySet<(int X, int Z)>? Walls = null);
