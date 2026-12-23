namespace PgmStudio.Build.Composition.Derive;

/// <summary>The ground a board's structure is read off, in cells, as a sketch states it and the deriver reads it.</summary>
/// <param name="Cell">How many blocks a cell spans.</param>
/// <param name="Filled">Every standing cell, with its owner and its orbit image.</param>
/// <param name="Build">The cells a player may build in.</param>
/// <param name="DeclaredVoid">The empty cells an author meant to leave empty.</param>
/// <param name="SpawnOwners">The owners a spawn stands on.</param>
/// <param name="WoolOwners">The owners a wool room stands on.</param>
/// <param name="WoolRooms">Each wool's room at each image, the first image's first.</param>
/// <param name="UnitFilled">The standing cells of the authored image alone.</param>
public sealed record BoardGround(
    int Cell,
    Dictionary<(int, int), (string Owner, int K)> Filled,
    HashSet<(int, int)> Build,
    HashSet<(int, int)> DeclaredVoid,
    IReadOnlySet<string> SpawnOwners,
    IReadOnlySet<string> WoolOwners,
    IReadOnlyList<BoardWoolRoom> WoolRooms,
    HashSet<(int, int)> UnitFilled);

/// <summary>One wool's room at one image: the cells it covers and its marker, in cells.</summary>
/// <param name="Wool">Which wool this is, counted in the order the board states them.</param>
/// <param name="K">Which orbit image.</param>
/// <param name="Cells">The cells the room covers.</param>
/// <param name="MarkerX">The wool's marker, east to west, in cells.</param>
/// <param name="MarkerZ">The marker, north to south.</param>
/// <param name="Walls">The cells that bar the way round an enclosure, or null.</param>
public sealed record BoardWoolRoom(int Wool, int K, HashSet<(int, int)> Cells, double MarkerX, double MarkerZ, IReadOnlySet<(int, int)>? Walls = null);
