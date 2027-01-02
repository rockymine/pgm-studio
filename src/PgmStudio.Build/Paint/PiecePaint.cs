using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>Lays a paint rule on the blocks of a placed piece, the same on every copy of it.</summary>
public static class PiecePaint
{
    private const int LogLie = 12;

    /// <summary>Paints every piece <paramref name="target"/> names, on every copy that was placed.</summary>
    /// <returns>Whether a block was taken away, which changes what stands round it.</returns>
    public static bool Lay(BuildSite site, PaintRule rule, PaintTarget target)
    {
        var copies = site.Map.Pieces.Where(piece => piece.Settings is PlacedPiece && PiecePlaces.IsNamed(piece.Id, target.Id)).ToList();
        var (painted, placed, took) = (0, false, false);
        foreach (var copy in copies)
        {
            StatedHouse? house = null;
            Frame carry;
            if (copy.Settings is HousePiece { Blocks: null } stated)
            {
                if (site.Log.Listed(copy.Id) is not { Placement.Height: Height.Absolute floor }) continue;
                house = HouseSite.AsStated(stated, stated.Plan()!) with { FloorY = floor.Y };
                carry = house.Middle.Inverse().Then(copy.Placement.Frame);
            }
            else
            {
                if (site.Log.BlocksOf(copy.Id).Count == 0) continue;
                carry = copies.First(drawn => drawn.Id == copy.Id with { Image = 0 }).Placement.Frame.Inverse().Then(copy.Placement.Frame);
            }
            placed = true;
            var laid = Over(site.World, site.Log, site.Around, rule, copy, house, carry,
                TeamOfCopy(site, site.OwnedBy(copy.Id, target.Parts), copy.Id.Image));
            Write(site.World, site.Log, rule.PieceOn(copy.Id.Image), [(rule.Part, laid)]);
            painted += laid.Count;
            took |= laid.Any(block => block.Id == Blocks.Air);
            Restate(site, copy.Id, laid);
        }
        if (painted == 0)
            site.Answers.Add(new Finding(SketchRules.DrawsNothing,
                $"paint rule '{rule.Id}' paints nothing: " + (PieceKinds.Listed(target.Id) ? $"no {target.Id} " + (placed ? "has a block it can lay" : "was placed")
                    : $"{Noun(copies)} '{target.Id}' " + (placed ? "has no block it can lay" : "was not placed")),
                Severity.Complaint, Subjects: [rule.Id]));
        return took;
    }

    private static string Noun(IReadOnlyList<Piece> copies) =>
        copies.Count == 0 ? "piece" : copies[0].Id.Kind == PieceKinds.House ? "building" : copies[0].Id.Kind;

    /// <summary>Lays the paint of a house on it.</summary>
    /// <param name="world">The world.</param>
    /// <param name="log">The log.</param>
    /// <param name="around">What the masks look at.</param>
    /// <param name="placed">The house, on its floor.</param>
    /// <param name="house">What it was built from.</param>
    public static IReadOnlyList<LaidBlock> LayOwn(VoxelWorld world, WorldProvenance log, MaskSurroundings around, Piece placed, StatedHouse house)
    {
        var floored = house with { FloorY = ((Height.Absolute)placed.Placement.Height).Y };
        var carry = floored.Middle.Inverse().Then(placed.Placement.Frame);
        var painted = new List<LaidBlock>();
        foreach (var rule in PaintRuleReader.OfHouse(house.Paint ?? [], placed.Id.Unit))
        {
            var blocks = Over(world, log, around, rule, placed, floored, carry, (_, _) => house.Color);
            Write(world, log, placed.Id, [(rule.Part, blocks)]);
            painted.AddRange(blocks);
        }
        return painted;
    }

    /// <summary>Lays the paint of a map's own recipe on the standard piece it replaced.</summary>
    public static IReadOnlyList<LaidBlock> LayForm(VoxelWorld world, WorldProvenance log, MaskSurroundings around, Piece placed, StatedForm form, string[]? parts = null)
    {
        var painted = new List<LaidBlock>();
        foreach (var rule in PaintRuleReader.OfForm(form.Paint))
        {
            var blocks = Over(world, log, around, rule, placed, null, placed.Placement.Frame, (_, _) => form.Colour)
                .Where(block => parts is null || parts.Contains(PartOf(log, new Column(block.X, block.Z), block.Y))).ToList();
            Write(world, log, placed.Id, [(rule.Part, blocks)]);
            painted.AddRange(blocks);
        }
        return painted;
    }

    private static void Write(VoxelWorld world, WorldProvenance log, PieceId by, IReadOnlyList<(string? Part, IReadOnlyList<LaidBlock> Blocks)> painted)
    {
        if (painted.Any(part => part.Blocks.Count > 0)) Commit.Write(world, log, BuildOperations.Paint, by, [], painted);
    }

    private static List<LaidBlock> Over(VoxelWorld world, WorldProvenance log, MaskSurroundings around, PaintRule rule, Piece copy, StatedHouse? house,
        Frame carry, Func<int, int, int> teamAt)
    {
        List<Mask> masks = [.. rule.Masks.Select(mask => mask is HeightMask height && house is not null ? height.Over(house.FloorY) : mask.Turned(carry.Turn).Read(around))];
        var design = house is null ? null : new HouseDesign(house);
        var back = carry.Inverse();
        var blocks = new List<LaidBlock>();
        foreach (var (cell, courses) in PiecePlaces.OwnedBy(log, copy.Id, null))
        {
            var (local, team) = (back.ToMap(cell), teamAt(cell.X, cell.Z));
            var sample = design is null ? around.SampleOf(cell.X, cell.Z) : local;
            foreach (var y in courses.Courses())
            {
                var there = BlockRead.Of(world, cell.X, y, cell.Z).Block;
                var position = new MaskPosition(cell, sample, courses.Highest, Around: around).At(y);
                if (there.Id == Blocks.Air || !Mask.AllHold(masks, in position)) continue;
                var context = new MaterialContext(local.X, y, local.Z, false, 0, team) { Sample = sample };
                if (design is not null)
                {
                    var place = design.PlaceOf(PartOf(log, cell, y), local, y);
                    context = context with { PerimeterArc = place.Arc, PerimeterTurn = place.Turn, PerimeterRun = place.Run, HeightFromBottom = y - design.FloorY, Floor = design.FloorY };
                }
                if (Painted(rule.Material!, there, context, carry.Turn) is { } block) blocks.Add(new LaidBlock(cell.X, y, cell.Z, block.Id, block.Data));
            }
        }
        return blocks;
    }

    private static Func<int, int, int> TeamOfCopy(BuildSite site, IReadOnlyDictionary<Column, CourseSet> own, int image)
    {
        const string layer = "piece";
        var drawn = own.Keys.ToDictionary(cell => (layer, cell.X, cell.Z), _ => image);
        var teamAt = TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, site.Map.Intent, new HashSet<string> { layer }, drawn);
        return (x, z) => teamAt(layer, x, z);
    }

    private static string PartOf(WorldProvenance log, Column cell, int y) =>
        log.BlockAt(cell.X, y, cell.Z)?.Part is { } part ? part[(part.LastIndexOf('/') + 1)..] : "";

    private static (int Id, int Data)? Painted(TerrainMaterial material, (int Id, int Data) there, in MaterialContext context, Turn turn)
    {
        var (id, data) = material.Resolve(context);
        data = BlockGeometry.Turned(id, data, turn);
        bool Both(BlockTag kind) => Blocks.Is(there.Id, there.Data, kind) && Blocks.Is(id, data, kind);
        if (Both(BlockTag.Log)) return (id, (data & LogLie) == 0 ? data | (there.Data & LogLie) : data);
        if (Blocks.Is(there.Id, there.Data, BlockTag.Full) && Blocks.Is(id, data, BlockTag.Door)) return null;
        if (id == Blocks.Air || Blocks.Is(there.Id, there.Data, BlockTag.Full) || (IsThin(there.Id, there.Data) && IsThin(id, data))) return (id, data);
        if (Both(BlockTag.Door) || Both(BlockTag.Stair)) return (id, there.Data);
        if (Both(BlockTag.Slab)) return (id, Blocks.KindOf(id, data) | (there.Data & Blocks.SlabUpperHalf));
        if (Blocks.Is(there.Id, there.Data, BlockTag.Stair) && Blocks.StairOf(id, data) is { } stair) return (stair, there.Data);
        if (Blocks.Is(there.Id, there.Data, BlockTag.Slab) && Blocks.SlabOf(id, data) is { } slab) return (slab.Id, slab.Data | (there.Data & Blocks.SlabUpperHalf));
        return null;
    }

    private static bool IsThin(int id, int data) => id is Blocks.CobblestoneWall or Blocks.IronBars || Blocks.Is(id, data, BlockTag.Pane | BlockTag.Fence);

    /// <summary>Restates the stamp of a piece by the blocks painted on it.</summary>
    internal static void Restate(BuildSite site, PieceId piece, IReadOnlyList<LaidBlock> blocks)
    {
        var stamps = site.Placed.Stamps;
        var at = stamps.FindIndex(stated => stated.Piece == piece);
        if (at < 0) return;
        var painted = blocks.GroupBy(block => (block.X, block.Y, block.Z)).ToDictionary(same => same.Key, same => same.Last());
        stamps[at] = new StatedPiece(piece, [.. stamps[at].Blocks
            .Select(block => painted.TryGetValue((block.X, block.Y, block.Z), out var now) ? now : block)
            .Where(block => block.Id != Blocks.Air)]);
    }
}
