using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Render;

/// <summary>
/// What a map's ground is made of, once the things standing on it are set aside.
///
/// <para><b>Decoration is read as a layer, not as the surface.</b> A fern is not what the ground is made of,
/// but which ground an author puts a fern on is a decision worth recovering, so a column reports its ground
/// material and, separately, whatever is growing on it. The same column shape answers the riverbed: a fluid is
/// stepped through to the first solid block, and the depth standing over it is kept, so a bed reads as its own
/// material rather than as a sheet of blue.</para>
///
/// <para><b>Patchiness is measured, not assumed.</b> Whether a material was scattered or laid in fields cannot
/// be seen in a histogram — two maps with identical proportions can look nothing alike. The test is how often
/// a cell of one material neighbours its own kind against how often it would by chance: a material covering a
/// tenth of the ground and finding its own kind in a tenth of its neighbours is scattered, and one finding its
/// own kind in nine neighbours out of ten is laid in fields. Component counts and their median size then give
/// the scale of the field, which is what tells a broad wash from a fine speckle at the same clustering.</para>
/// </summary>
public static class SurfaceReport
{
    /// <summary>
    /// The family a block reads as. The vocabulary itself is <see cref="TerrainPalette.Families"/> — the same
    /// table the paint picker offers, so what a report measures and what an author paints cannot drift apart.
    ///
    /// <para>A block outside it is not forced into a family, and the two ways of being outside it are told
    /// apart because they mean different things. A <b>partial block</b> is not a failure of the vocabulary: a
    /// stair or a slab found on the surface is something standing on the ground, and the vocabulary names only
    /// full blocks by design. <b>Unnamed</b> is the narrower answer it leaves behind — a full block of something
    /// no family covers, which is a gap worth looking at.</para>
    /// </summary>
    private static string ToneName(int id, int data) =>
        TerrainPalette.FamilyOf(id, data) ?? (Blocks.Is(id, BlockTag.Full) ? Unnamed : PartialBlock);

    private static bool IsDecoration(int id) => Blocks.Is(id, BlockTag.Growing | BlockTag.Placed);

    private static bool IsCanopy(int id) => Blocks.Is(id, BlockTag.Tree);

    private static bool IsBuilt(int id) =>
        Blocks.Is(id, BlockTag.Stair | BlockTag.Slab | BlockTag.Glass | BlockTag.Pane)
        || id is Blocks.DoubleStoneSlab or Blocks.DoubleWoodenSlab or Blocks.Planks or Blocks.Wool or Blocks.StoneBricks
            or Blocks.Bookshelf or Blocks.CraftingTable or Blocks.Furnace or Blocks.FurnaceLit;

    private readonly record struct Cell(int Ground, int GroundData, int GroundY, int Decor, int DecorData,
                                        int Depth, int Bed, int BedData, bool Built, bool Shaded);

    /// <summary>The open ground of a board by block.</summary>
    /// <param name="Ground">The block on top of every column that is open ground.</param>
    /// <param name="ColumnCount">How many columns hold a block.</param>
    /// <param name="Unnamed">The full cubes no <see cref="TerrainPalette"/> family names, most first.</param>
    public sealed record Result(IReadOnlyDictionary<(int X, int Z), (int Id, int Data)> Ground, int ColumnCount,
        IReadOnlyList<(string Name, int Count)> Unnamed);

    /// <summary>What a column with something other than open ground on it is called.</summary>
    public const string Structure = "structure", UnderFluid = "under fluid", PartialBlock = "partial block", Unnamed = "unnamed block";

    /// <summary>Every column by the paint family of its ground, or by what covers it.</summary>
    public static IReadOnlyDictionary<(int X, int Z), string> Parts(VoxelWorld world)
        => Scanned(AnvilRegion.FromWorld(world)).ToDictionary(entry => entry.Key, entry => entry.Value switch
        {
            { Built: true } => Structure,
            { Depth: > 0 } => UnderFluid,
            var open => ToneName(open.Ground, open.GroundData),
        });

    /// <summary>Prints the ground tables of a built region directory.</summary>
    public static int Run(string regionDir, int topMaterials)
    {
        if (!Directory.Exists(regionDir)) { Console.Error.WriteLine($"no region dir: {regionDir}"); return 1; }
        var mcas = Directory.GetFiles(regionDir, "*.mca");
        if (mcas.Length == 0) { Console.Error.WriteLine($"no region files in {regionDir}"); return 1; }

        var columns = Scanned(mcas.SelectMany(AnvilRegion.ReadChunks));
        if (columns.Count == 0) { Console.Error.WriteLine("no columns decoded"); return 1; }
        var ground = OpenGround(columns);
        ReportMaterials(columns, ground, topMaterials);
        ReportTones(ground);
        ReportUnnamed(ground, UnnamedMaterials(ground));
        ReportDecoration(columns);
        ReportBeds(columns);
        ReportPatchiness(ground, topMaterials);
        ReportTonePatchiness(ground);
        ReportRelief(columns);
        return 0;
    }

    /// <summary>The open ground of the chunks, or null where they hold no column.</summary>
    public static Result? Read(IEnumerable<AnvilRegion.Chunk> chunks)
    {
        var columns = Scanned(chunks);
        if (columns.Count == 0) return null;
        var ground = OpenGround(columns);
        return new Result(ground, columns.Count, UnnamedMaterials(ground));
    }

    private static Dictionary<(int X, int Z), Cell> Scanned(IEnumerable<AnvilRegion.Chunk> chunks)
    {
        var columns = new Dictionary<(int X, int Z), Cell>();
        foreach (var chunk in chunks) Scan(chunk, columns);
        return columns;
    }

    private static Dictionary<(int X, int Z), (int Id, int Data)> OpenGround(Dictionary<(int X, int Z), Cell> columns) =>
        columns.Where(entry => !entry.Value.Built && entry.Value.Depth == 0)
            .ToDictionary(entry => entry.Key, entry => (entry.Value.Ground, entry.Value.GroundData));

    /// <summary>The full cubes standing on this board's ground that <see cref="TerrainPalette.Families"/> does
    /// not name — the vocabulary gap made countable rather than left to read as a family that silently failed
    /// to apply. A partial block is excluded: the vocabulary only ever named full cubes by design, so a stair
    /// or a slab belongs under its own legend colour, not under this one.</summary>
    private static IReadOnlyList<(string Name, int Count)> UnnamedMaterials(Dictionary<(int X, int Z), (int Id, int Data)> ground) =>
        [.. ground.Values
            .Where(entry => TerrainPalette.FamilyOf(entry.Id, entry.Data) is null && Blocks.Is(entry.Id, BlockTag.Full))
            .GroupBy(entry => Material(entry.Id, entry.Data))
            .Select(group => (Name: group.Key, Count: group.Count()))
            .OrderByDescending(entry => entry.Count)];

    private static void ReportUnnamed(Dictionary<(int X, int Z), (int Id, int Data)> ground,
        IReadOnlyList<(string Name, int Count)> unnamed)
    {
        var total = unnamed.Sum(entry => entry.Count);
        Console.WriteLine($"\n=== {unnamed.Count} block(s) no family claims " +
            $"({total} columns, {total * 100.0 / ground.Count:0.0}% of the ground) ===");
        if (unnamed.Count == 0) { Console.WriteLine("  none — every ground column resolves to a tone family"); return; }
        foreach (var (name, count) in unnamed)
            Console.WriteLine($"  {name,-28} {count,7} {count * 100.0 / ground.Count,5:0.0}%");
    }

    private static void Scan(AnvilRegion.Chunk chunk, Dictionary<(int X, int Z), Cell> columns)
    {
        var ids = new ushort[256 * 256];
        var data = new byte[256 * 256];
        foreach (var section in AnvilRegion.Sections(chunk))
        {
            var yStart = section.SectionY * 16;
            if (yStart is < 0 or >= 256) continue;
            Array.Copy(section.Ids, 0, ids, yStart * 256, 4096);
            Array.Copy(section.Data, 0, data, yStart * 256, 4096);
        }

        for (var lz = 0; lz < 16; lz++)
            for (var lx = 0; lx < 16; lx++)
            {
                var col = (lz << 4) | lx;
                int decor = 0, decorData = 0, depth = 0, bed = 0, bedData = 0;
                bool built = false, shaded = false;

                for (var y = 255; y >= 0; y--)
                {
                    var id = ids[(y << 8) | col];
                    if (id == 0) continue;
                    if (IsCanopy(id)) { shaded = true; continue; }
                    if (IsDecoration(id)) { if (decor == 0) { decor = id; decorData = data[(y << 8) | col]; } continue; }
                    if (Blocks.Is(id, BlockTag.Liquid)) { depth++; continue; }
                    if (IsBuilt(id)) { built = true; continue; }

                    if (depth > 0) { bed = id; bedData = data[(y << 8) | col]; }
                    columns[(chunk.ChunkX * 16 + lx, chunk.ChunkZ * 16 + lz)] =
                        new Cell(id, data[(y << 8) | col], y, decor, decorData, depth, bed, bedData, built, shaded);
                    break;
                }
            }
    }

    private static string Material(int id, int data) => Blocks.Name(id, data);

    private static void ReportMaterials(Dictionary<(int X, int Z), Cell> columns,
                                        Dictionary<(int X, int Z), (int Id, int Data)> ground, int top)
    {
        Console.WriteLine($"=== ground material ({ground.Count} open columns of {columns.Count}; " +
            $"{columns.Count(entry => entry.Value.Built)} carry structure, " +
            $"{columns.Count(entry => entry.Value.Shaded && !entry.Value.Built)} stand under a canopy and are counted, " +
            $"{columns.Count(entry => entry.Value.Depth > 0)} lie under liquid) ===");
        foreach (var group in ground.Values.GroupBy(entry => Material(entry.Id, entry.Data))
                     .OrderByDescending(group => group.Count()).Take(top))
            Console.WriteLine($"  {group.Key,-26} {group.Count(),7} " +
                $"{group.Count() * 100.0 / ground.Count,5:0.0}%");
    }

    private static void ReportTones(Dictionary<(int X, int Z), (int Id, int Data)> ground)
    {
        Console.WriteLine($"\n=== the same ground by tone ===");
        foreach (var group in ground.Values.GroupBy(entry => ToneName(entry.Id, entry.Data))
                     .OrderByDescending(group => group.Count()))
        {
            var members = group.GroupBy(entry => Material(entry.Id, entry.Data))
                .OrderByDescending(inner => inner.Count()).Take(4)
                .Select(inner => $"{inner.Key} {inner.Count() * 100 / group.Count()}%");
            Console.WriteLine($"  {group.Key,-12} {group.Count(),7} {group.Count() * 100.0 / ground.Count,5:0.0}%   " +
                $"{string.Join(", ", members)}");
        }
    }

    /// <summary>The same clustering question asked of tones rather than blocks. A field of one tone laid in
    /// four textures scores as four scattered materials and one solid field; only the second is the layout.</summary>
    private static void ReportTonePatchiness(Dictionary<(int X, int Z), (int Id, int Data)> ground)
    {
        Console.WriteLine($"\n=== the fields themselves, once texture within a tone stops counting as a boundary ===");
        Console.WriteLine($"  {"tone",-12} {"share",6} {"own neighbours",15} {"vs chance",10} {"fields",7} {"median",7} {"largest",8}");
        foreach (var group in ground.GroupBy(entry => ToneName(entry.Value.Id, entry.Value.Data))
                     .OrderByDescending(group => group.Count()))
        {
            var cells = new HashSet<(int X, int Z)>(group.Select(entry => entry.Key));
            var share = cells.Count / (double)ground.Count;
            var same = 0;
            foreach (var cell in cells)
                foreach (var (dx, dz) in Column.Steps(Neighbours.Four))
                    if (cells.Contains((cell.X + dx, cell.Z + dz))) same++;
            var neighbourly = same / (4.0 * cells.Count);
            var sizes = Columns.Of(cells.Select(column => (Column)column)).Components().Select(part => part.Count).Order().ToList();
            Console.WriteLine($"  {group.Key,-12} {share * 100,5:0.0}% {neighbourly * 100,14:0.0}% " +
                $"{neighbourly / Math.Max(1e-9, share),9:0.0}x {sizes.Count,7} {sizes[sizes.Count / 2],7} {sizes[^1],8}");
        }
    }

    /// <summary>Where each tone sits in the landscape rather than on the plan. Height says which band of the
    /// terrain a tone belongs to; the steepest step to a neighbour says whether it was laid on flat ground or
    /// used to face something. A tone that marks cliffs and rocks has to show up as steep however common it
    /// is, and one that makes the landscape has to show up as flat however rare.</summary>
    private static void ReportRelief(Dictionary<(int X, int Z), Cell> columns)
    {
        var open = columns.Where(entry => !entry.Value.Built && entry.Value.Depth == 0).ToList();
        if (open.Count == 0) return;
        var height = open.ToDictionary(entry => entry.Key, entry => entry.Value.GroundY);
        var all = height.Values.OrderBy(y => y).ToList();

        Console.WriteLine($"\n=== where each tone sits: height band and the steepest step to a neighbour ===");
        Console.WriteLine($"  {"tone",-12} {"height p10..p90",16} {"median",7} {"slope median",13} {"steep (3+)",11}");
        Console.WriteLine($"  {"— whole map —",-12} {$"{all[all.Count / 10]}..{all[all.Count * 9 / 10]}",16} {all[all.Count / 2],7}");

        foreach (var group in open.GroupBy(entry => ToneName(entry.Value.Ground, entry.Value.GroundData))
                     .OrderByDescending(group => group.Count()))
        {
            var heights = group.Select(entry => entry.Value.GroundY).OrderBy(y => y).ToList();
            var slopes = new List<int>();
            foreach (var entry in group)
            {
                var steepest = 0;
                foreach (var (dx, dz) in Column.Steps(Neighbours.Four))
                    if (height.TryGetValue((entry.Key.X + dx, entry.Key.Z + dz), out var other))
                        steepest = Math.Max(steepest, Math.Abs(other - entry.Value.GroundY));
                slopes.Add(steepest);
            }
            slopes.Sort();
            var steep = slopes.Count(slope => slope >= 3) * 100.0 / slopes.Count;
            Console.WriteLine($"  {group.Key,-12} {$"{heights[heights.Count / 10]}..{heights[heights.Count * 9 / 10]}",16} " +
                $"{heights[heights.Count / 2],7} {slopes[slopes.Count / 2],13} {steep,10:0.0}%");
        }
    }

    private static void ReportDecoration(Dictionary<(int X, int Z), Cell> columns)
    {
        var decorated = columns.Values.Where(cell => cell.Decor != 0 && cell.Depth == 0).ToList();
        if (decorated.Count == 0) return;
        Console.WriteLine($"\n=== decoration ({decorated.Count} columns, " +
            $"{decorated.Count * 100.0 / columns.Count:0.0}% of the map) and the soil under each ===");
        foreach (var group in decorated.GroupBy(cell => Material(cell.Decor, cell.DecorData))
                     .OrderByDescending(group => group.Count()).Take(8))
        {
            var soils = group.GroupBy(cell => Material(cell.Ground, cell.GroundData))
                .OrderByDescending(inner => inner.Count()).Take(3)
                .Select(inner => $"{inner.Key} {inner.Count() * 100 / group.Count()}%");
            Console.WriteLine($"  {group.Key,-24} {group.Count(),6}  on {string.Join(", ", soils)}");
        }
    }

    private static void ReportBeds(Dictionary<(int X, int Z), Cell> columns)
    {
        var flooded = columns.Values.Where(cell => cell.Depth > 0).ToList();
        if (flooded.Count == 0) return;
        var depths = flooded.Select(cell => cell.Depth).OrderBy(depth => depth).ToList();
        Console.WriteLine($"\n=== what lies under a fluid ({flooded.Count} columns, depth " +
            $"{depths[0]}..{depths[^1]}, {depths[depths.Count / 2]} typical) ===");
        foreach (var group in flooded.GroupBy(cell => Material(cell.Bed, cell.BedData))
                     .OrderByDescending(group => group.Count()).Take(8))
            Console.WriteLine($"  {group.Key,-26} {group.Count(),6} " +
                $"{group.Count() * 100.0 / flooded.Count,5:0.0}%   depth " +
                $"{group.Select(cell => cell.Depth).OrderBy(depth => depth).ElementAt(group.Count() / 2)} typical");
    }

    /// <summary>How often each material neighbours its own kind, against how often it would by chance.</summary>
    private static void ReportPatchiness(Dictionary<(int X, int Z), (int Id, int Data)> ground, int top)
    {
        Console.WriteLine($"\n=== is it scattered or laid in fields? ===");
        Console.WriteLine($"  {"material",-26} {"share",6} {"own neighbours",15} {"vs chance",10} {"patches",8} {"median",7}");

        foreach (var group in ground.GroupBy(entry => Material(entry.Value.Id, entry.Value.Data))
                     .OrderByDescending(group => group.Count()).Take(top))
        {
            var cells = new HashSet<(int X, int Z)>(group.Select(entry => entry.Key));
            var share = cells.Count / (double)ground.Count;

            var same = 0;
            foreach (var cell in cells)
                foreach (var (dx, dz) in Column.Steps(Neighbours.Four))
                    if (cells.Contains((cell.X + dx, cell.Z + dz))) same++;
            var neighbourly = same / (4.0 * cells.Count);

            var sizes = Columns.Of(cells.Select(column => (Column)column)).Components().Select(part => part.Count).Order().ToList();
            Console.WriteLine($"  {group.Key,-26} {share * 100,5:0.0}% " +
                $"{neighbourly * 100,14:0.0}% {neighbourly / Math.Max(1e-9, share),9:0.0}x {sizes.Count,8} " +
                $"{sizes[sizes.Count / 2],7}");
        }
        Console.WriteLine("  (1x is what random scattering gives; higher means the material is laid in fields)");
    }
}
