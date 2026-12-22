using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Derive;

/// <summary>The structure of one board as <see cref="BoardDeriver.Derive(BoardGround)"/> reads it, in cells.</summary>
public sealed record BoardStructure(
    int Cell,
    Dictionary<(int, int), (string Owner, int K)> Filled,
    HashSet<(int, int)> Build,
    Dictionary<(int, int), string> BuildKindOf,
    List<(string Kind, int Neutrals, int Width, int IfaceMin, int IfaceMax, HashSet<(int, int)> Cells, HashSet<int> Owned)> Zones,
    string MidForm,
    List<HashSet<(int, int)>> Islands,
    Dictionary<(int, int), int> IslandOf,
    string[] Roles,
    string[] SteppingKind,
    List<(int Island, double Bx, double Bz, int Count)> Approaches,
    List<(string Shape, int Width)> WoolShapes,
    List<(int X1, int Z1, int X2, int Z2)> FrontEdges,
    List<(int X1, int Z1, int X2, int Z2)> IntraEdges,
    List<(int X1, int Z1, int X2, int Z2)> SelfEdges,
    List<(BoardWoolRoom Room, HashSet<(int, int)> Cells, List<BlockEdge> Mouth)> Lanes,
    List<(HashSet<(int, int)> Cells, bool Declared, string Class, int CrossRoutes)> Voids,
    List<(int Team, int Width, string Profile, int X1, int Z1, int X2, int Z2, List<BlockEdge> Edges)> FrontlineRuns,
    IReadOnlyList<NegativeSpace> Spaces);
