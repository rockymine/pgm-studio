using System.Text.Json.Serialization;
using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Migrations.Migrations.M0110;

using PgmStudio.Pgm;
using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Derive;

internal sealed class BoardModel
{
    [JsonPropertyName("plan")]       public int Version { get; set; } = CurrentVersion;

    public const int CurrentVersion = 2;

    [JsonPropertyName("meta")]       public BoardMeta? Meta { get; set; }

    [JsonPropertyName("globals")]    public BoardGlobals Globals { get; set; } = new();

    [JsonPropertyName("pieces")]     public List<BoardPiece> Pieces { get; set; } = [];

    [JsonPropertyName("zones")]      public List<BoardZone> Zones { get; set; } = [];

    [JsonPropertyName("placements")] public BoardPlacements Placements { get; set; } = new();

    [JsonPropertyName("walls")]      public List<BoardWall> Walls { get; set; } = [];

    [JsonPropertyName("boxes")]      public List<BoardBox> Boxes { get; set; } = [];

    // Terrain-paint theming lives on the sketch model, not here:
    // the plan is the structural layer a generator emits, and paint is authored on the sketch where the
    // geometry is final. Any `themes`/`mapTheme`/`themeScopes` on a plan blob are simply ignored on parse.

    [JsonPropertyName("reference")]  public BoardReference? Reference { get; set; }

    [JsonIgnore] public IEnumerable<BoardZone> BuildZones => Zones.Where(z => z.IsBuild);

    [JsonIgnore] public IEnumerable<BoardZone> WaterLanes => Zones.Where(z => z.IsWaterLane);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        NewLine = "\n",
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static BoardModel? Parse(string json)
    {
        var model = JsonSerializer.Deserialize<BoardModel>(json, Json);
        model?.EnsureReadable();
        model?.Normalize();
        return model;
    }

    private void EnsureReadable()
    {
        if (Globals is null) throw new PgmStudio.Domain.DocumentFault("globals", "is null");
        foreach (var (field, list) in new (string, object?)[]
                 {
                     ("pieces", Pieces), ("zones", Zones), ("boxes", Boxes), ("placements", Placements),
                 })
            if (list is null) throw new PgmStudio.Domain.DocumentFault(field, "is null");
        foreach (var (field, list) in new (string, object?)[]
                 {
                     ("placements.spawns", Placements.Spawns), ("placements.wools", Placements.Wools),
                     ("placements.iron", Placements.Iron), ("placements.destroyables", Placements.Destroyables),
                     ("placements.cores", Placements.Cores),
                 })
            if (list is null) throw new PgmStudio.Domain.DocumentFault(field, "is null");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < Pieces.Count; i++)
        {
            if (Pieces[i] is not { } piece) throw new PgmStudio.Domain.DocumentFault($"pieces[{i}]", "is null");
            if (piece.Id is null) throw new PgmStudio.Domain.DocumentFault($"pieces[{i}].id", "is not stated");
            if (!ids.Add(piece.Id)) throw new PgmStudio.Domain.DocumentFault($"pieces[{i}].id", $"is '{piece.Id}', the same as another piece's");
        }

        foreach (var (field, markers) in new (string, IReadOnlyList<IBoardMarker?>)[]
                 {
                     ("placements.spawns", Placements.Spawns), ("placements.wools", Placements.Wools),
                     ("placements.iron", Placements.Iron), ("placements.destroyables", Placements.Destroyables),
                     ("placements.cores", Placements.Cores),
                 })
            for (var i = 0; i < markers.Count; i++)
            {
                if (markers[i] is not { } marker) throw new PgmStudio.Domain.DocumentFault($"{field}[{i}]", "is null");
                if (marker.Piece is null) throw new PgmStudio.Domain.DocumentFault($"{field}[{i}].piece", "is not stated");
                if (marker.At is not [_, _])
                    throw new PgmStudio.Domain.DocumentFault($"{field}[{i}].at", $"holds {marker.At?.Length ?? 0} numbers, not 2");
            }
    }

    private void Normalize()
    {
        foreach (var p in Pieces) p.Role = PieceRoles.Canonical(p.Role);
        foreach (var b in Boxes) b.Kind = BoardBoxKinds.Canonical(b.Kind);
        foreach (var z in Zones) z.Kind = BoardZoneKinds.Stored(z.Kind);
        MintMarkerIds();
    }

    private void MintMarkerIds()
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (_, marker) in Placements.All())
            if (marker.Id.Length > 0 && !taken.Add(marker.Id)) marker.Id = "";   // a duplicate is not an id
        foreach (var (kind, marker) in Placements.All())
        {
            if (marker.Id.Length > 0) continue;
            var next = 1;
            while (!taken.Add($"{kind}-{next}")) next++;
            marker.Id = $"{kind}-{next}";
        }
    }
}

internal sealed class BoardMeta
{
    [JsonPropertyName("name")]  public string Name { get; set; } = "";

    [JsonPropertyName("notes")] public string? Notes { get; set; }

    [JsonPropertyName("authors")] public List<PgmStudio.Pgm.Authoring.AuthorIntent>? Authors { get; set; }

    [JsonPropertyName("contributors")] public List<PgmStudio.Pgm.Authoring.AuthorIntent>? Contributors { get; set; }
}

internal sealed class BoardReference
{
    [JsonPropertyName("map")]     public string Map { get; set; } = "";

    [JsonPropertyName("offset")]  public double[] Offset { get; set; } = [0, 0];

    [JsonPropertyName("scale")]   public double Scale { get; set; } = 1;

    [JsonPropertyName("opacity")] public double Opacity { get; set; } = 0.5;
}

internal sealed class BoardGlobals
{
    [JsonPropertyName("cell")]       public int Cell { get; set; } = 4;

    [JsonPropertyName("symmetry")]   public string Symmetry { get; set; } = "rot_180";

    [JsonPropertyName("maxPlayers")] public int MaxPlayers { get; set; } = 12;

    [JsonPropertyName("surface")]    public int Surface { get; set; } = 9;

    [JsonPropertyName("observerY")]  public int? ObserverY { get; set; }
}

internal sealed class BoardPiece
{
    [JsonPropertyName("id")]      public string Id { get; set; } = "";

    [WordSet(typeof(PieceRoles))]
    [JsonPropertyName("role")]    public string Role { get; set; } = PieceRoles.Piece;

    [JsonPropertyName("rect")]    public CellRect Rect { get; set; }

    [JsonPropertyName("surface")] public int? Surface { get; set; }

    [JsonPropertyName("mirrors")] public bool? Mirrors { get; set; }

    [JsonIgnore] public bool MirrorsOrDefault => Mirrors ?? true;
}

internal static class BoardZoneKinds
{
    public const string Build = "build";
    public const string WaterLane = "water-lane";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Build, WaterLane };

    public static string Canonical(string? kind) =>
        kind is not null && All.Contains(kind) ? kind : Build;

    public static string? Stored(string? kind) => Canonical(kind) == Build ? null : Canonical(kind);
}

internal sealed class BoardZone
{
    [JsonPropertyName("id")]    public string Id { get; set; } = "";

    [JsonPropertyName("rect")]  public CellRect Rect { get; set; }

    [JsonPropertyName("holes")] public List<CellRect> Holes { get; set; } = [];

    [WordSet(typeof(BoardZoneKinds))]
    [JsonPropertyName("kind")]  public string? Kind { get; set; }

    [JsonIgnore] public string KindOrDefault => BoardZoneKinds.Canonical(Kind);
    [JsonIgnore] public bool IsWaterLane => KindOrDefault == BoardZoneKinds.WaterLane;
    [JsonIgnore] public bool IsBuild => !IsWaterLane;
}

internal sealed class BoardBox
{
    [JsonPropertyName("id")]      public string Id { get; set; } = "";

    [WordSet(typeof(BoardBoxKinds))]
    [JsonPropertyName("kind")]    public string Kind { get; set; } = BoardBoxKinds.Mid;

    [JsonPropertyName("rect")]    public CellRect Rect { get; set; }

    [JsonPropertyName("members")] public List<string>? Members { get; set; }
}

internal interface IBoardMarker
{
    string Id { get; set; }
    string Piece { get; }
    double[] At { get; }
}

internal sealed class BoardPlacements
{
    [JsonPropertyName("spawns")]       public List<SpawnMarker> Spawns { get; set; } = [];

    [JsonPropertyName("wools")]        public List<WoolMarker> Wools { get; set; } = [];

    [JsonPropertyName("iron")]         public List<IronMarker> Iron { get; set; } = [];

    [JsonPropertyName("destroyables")] public List<DestroyableMarker> Destroyables { get; set; } = [];

    [JsonPropertyName("cores")]        public List<CoreMarker> Cores { get; set; } = [];

    [JsonPropertyName("controlPoints")] public int? ControlPoints { get; set; }

    public IEnumerable<(string Kind, IBoardMarker Marker)> All()
    {
        foreach (var spawn in Spawns) yield return ("spawn", spawn);
        foreach (var wool in Wools) yield return ("wool", wool);
        foreach (var iron in Iron) yield return ("iron", iron);
        foreach (var destroyable in Destroyables) yield return ("destroyable", destroyable);
        foreach (var core in Cores) yield return ("core", core);
    }
}

internal sealed class SpawnMarker : IBoardMarker
{
    [JsonPropertyName("id")]     public string Id { get; set; } = "";

    [JsonPropertyName("piece")]  public string Piece { get; set; } = "";

    [JsonPropertyName("at")]     public double[] At { get; set; } = [0, 0];

    [WordSet(typeof(SpawnFacings))]
    [JsonPropertyName("facing")] public string Facing { get; set; } = SpawnFacings.Front;

    [JsonPropertyName("footprint")] public double[]? Footprint { get; set; }
}

internal sealed class WoolMarker : IBoardMarker
{
    [JsonPropertyName("id")]     public string Id { get; set; } = "";

    [JsonPropertyName("piece")] public string Piece { get; set; } = "";

    [JsonPropertyName("at")]    public double[] At { get; set; } = [0, 0];

    [JsonPropertyName("color")] public string? Color { get; set; }

    [JsonPropertyName("footprint")] public double[]? Footprint { get; set; }
}

internal sealed class IronMarker : IBoardMarker
{
    [JsonPropertyName("id")]     public string Id { get; set; } = "";

    [JsonPropertyName("piece")] public string Piece { get; set; } = "";

    [JsonPropertyName("at")]    public double[] At { get; set; } = [0, 0];
}

internal sealed class DestroyableMarker : IBoardMarker
{
    [JsonPropertyName("id")]     public string Id { get; set; } = "";

    [JsonPropertyName("piece")]     public string Piece { get; set; } = "";

    [JsonPropertyName("at")]        public double[] At { get; set; } = [0, 0];
    [JsonPropertyName("layer")]    public string? Layer { get; set; }

    [JsonPropertyName("style")]     public string? Style { get; set; }
    [JsonPropertyName("size")]      public BlockSize? Size { get; set; }
    [JsonPropertyName("core")]      public BlockSize? Core { get; set; }
    [JsonPropertyName("materials")] public string? Materials { get; set; }
    [JsonPropertyName("float")]     public int? Float { get; set; }
    [JsonPropertyName("name")]      public string? Name { get; set; }
}

internal sealed class CoreMarker : IBoardMarker
{
    [JsonPropertyName("id")]     public string Id { get; set; } = "";

    [JsonPropertyName("piece")]    public string Piece { get; set; } = "";

    [JsonPropertyName("at")]       public double[] At { get; set; } = [0, 0];
    [JsonPropertyName("layer")]    public string? Layer { get; set; }

    [JsonPropertyName("lava")]       public int? Lava { get; set; }
    [JsonPropertyName("lavaHeight")] public int? LavaHeight { get; set; }
    [JsonPropertyName("openTop")]  public bool? OpenTop { get; set; }
    [JsonPropertyName("float")]    public int? Float { get; set; }
    [JsonPropertyName("leak")]     public int? Leak { get; set; }
    [JsonPropertyName("name")]     public string? Name { get; set; }
}

internal sealed class BoardWall
{
    [JsonPropertyName("a")] public string A { get; set; } = "";

    [JsonPropertyName("b")] public string B { get; set; } = "";

}

internal static class BoardMarkers
{
    public static (double X, double Z) Block(ColumnRect piece, double[] at) =>
        (piece.MinX + at[0], piece.MinZ + at[1]);

    public static (double X, double Z) Cell(CellRect rect, double[] at, int cell) =>
        (rect.X + at[0] / (double)cell, rect.Z + at[1] / (double)cell);

    public static ColumnRect? Footprint(ColumnRect piece, double[]? footprint)
    {
        if (footprint is not { Length: >= 4 }) return null;
        var minX = (int)(piece.MinX + footprint[0]);
        var minZ = (int)(piece.MinZ + footprint[1]);
        return new ColumnRect(minX, minZ, minX + (int)footprint[2], minZ + (int)footprint[3]);
    }
}
