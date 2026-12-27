using PgmStudio.Build.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>Lays a paint rule on the blocks of a house, the same on every copy of it.</summary>
public static class HousePaint
{
    /// <summary>Paints the house <paramref name="house"/> on every copy that was placed.</summary>
    /// <returns>Whether a block was taken away, which changes what stands round it.</returns>
    public static bool Lay(BuildSite site, PaintRule rule, string house)
    {
        var parts = rule.Masks.OfType<BlockMask>().First(mask => mask.Of == house && mask is { Side: MaskSides.At, Not: false }).Parts;
        var (painted, placed, took) = (0, false, false);
        foreach (var copy in site.Houses(house))
        {
            if (site.Log.Listed(copy.Id) is not { Placement.Height: Height.Absolute floor }) continue;
            placed = true;
            var stated = (HouseProp)copy.Settings!;
            var laid = Lay(site.World, site.Log, site.Around, rule, rule.PieceOn(copy.Id.Image), copy, HouseSite.AsStated(stated, stated.Plan()!) with { FloorY = floor.Y },
                TeamOfCopy(site, site.OwnedBy(copy.Id, parts), copy.Id.Image));
            painted += laid.Count;
            took |= laid.Any(block => block.Id == Blocks.Air);
            Restate(site, copy.Id, laid);
        }
        if (painted == 0)
            site.Answers.Add(new Finding(SketchRules.DrawsNothing,
                $"paint rule '{rule.Id}' paints nothing: " + (placed ? $"building '{house}' has no block it can lay" : $"building '{house}' was not placed"),
                Severity.Complaint, Subjects: [rule.Id]));
        return took;
    }

    /// <summary>Lays the rules of its style on a house that stands, restating its stamp.</summary>
    /// <param name="world">The world.</param>
    /// <param name="log">The log.</param>
    /// <param name="around">What the masks look at.</param>
    /// <param name="placed">The house, on its floor.</param>
    /// <param name="house">What it was built from.</param>
    /// <returns>The blocks laid, in order.</returns>
    public static IReadOnlyList<LaidBlock> LayStyle(VoxelWorld world, WorldProvenance log, MaskSurroundings around, Piece placed, StatedHouse house)
    {
        var floored = house with { FloorY = ((Height.Absolute)placed.Placement.Height).Y };
        return [.. PaintRuleReader.OfStyle(house.Style.Paint, placed.Id.Unit)
            .SelectMany(rule => Lay(world, log, around, rule, placed.Id, placed, floored, (_, _) => house.Color))];
    }

    private static List<LaidBlock> Lay(VoxelWorld world, WorldProvenance log, MaskSurroundings around, PaintRule rule, PieceId by, Piece copy, StatedHouse house, Func<int, int, int> teamAt)
    {
        List<Mask> masks = [.. rule.Masks.Select(mask => mask is HeightMask height ? height.Over(house.FloorY) : mask.Read(around))];
        var front = new HouseDesign(house).Front;
        var carry = house.Middle.Inverse().Then(copy.Placement.Frame);
        var back = carry.Inverse();
        var blocks = new List<LaidBlock>();
        foreach (var (cell, courses) in PiecePlaces.OwnedBy(log, copy.Id, null))
        {
            var (sample, local, team) = (around.SampleOf(cell.X, cell.Z), back.ToMap(cell), teamAt(cell.X, cell.Z));
            var place = house.Plan.PlaceOf(local);
            foreach (var y in courses.Courses())
            {
                var there = BlockRead.Of(world, cell.X, y, cell.Z).Block;
                var position = new MaskPosition(cell, sample, courses.Highest, Around: around).At(y);
                var context = new BucketContext(local.X, y, local.Z, TerrainBucket.Fill, 0, team, house.Plan.HandedArc(place.Arc, front), y - house.FloorY, place.Turn, place.Run) { Sample = sample };
                if (Over(rule, masks, in position, there, context, carry.Turn) is { } block) blocks.Add(new LaidBlock(cell.X, y, cell.Z, block.Id, block.Data));
            }
        }
        if (blocks.Count > 0) Commit.Write(world, log, BuildOperations.Paint, by, [], [(rule.Part, blocks)]);
        return blocks;
    }

    private static Func<int, int, int> TeamOfCopy(BuildSite site, IReadOnlyDictionary<Column, CourseSet> own, int image)
    {
        const string layer = "house";
        var drawn = own.Keys.ToDictionary(cell => (layer, cell.X, cell.Z), _ => image);
        var teamAt = TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, site.Map.Intent, new HashSet<string> { layer }, drawn);
        return (x, z) => teamAt(layer, x, z);
    }

    private static (int Id, int Data)? Over(PaintRule rule, IReadOnlyList<Mask> masks, in MaskPosition position, (int Id, int Data) there,
        BucketContext context, Turn turn)
    {
        if (there.Id == Blocks.Air || !Mask.AllHold(masks, in position)) return null;
        var (id, data) = rule.Material!.Resolve(context);
        data = BlockGeometry.Turned(id, data, turn);
        if (id == Blocks.Air || Blocks.Is(there.Id, there.Data, BlockTag.Full)) return (id, data);
        if (Blocks.Is(there.Id, there.Data, BlockTag.Stair) && Blocks.StairOf(id, data) is { } stair) return (stair, there.Data);
        if (Blocks.Is(there.Id, there.Data, BlockTag.Slab) && Blocks.SlabOf(id, data) is { } slab) return (slab.Id, slab.Data | (there.Data & 8));
        return null;
    }

    /// <summary>Restates the stamp of a house by the blocks painted on it.</summary>
    internal static void Restate(BuildSite site, PieceId house, IReadOnlyList<LaidBlock> blocks)
    {
        var stamps = site.Dressing.Stamps;
        var at = stamps.FindIndex(stated => stated.Piece == house);
        if (at < 0) return;
        var painted = blocks.ToDictionary(block => (block.X, block.Y, block.Z));
        stamps[at] = new StatedPiece(house, [.. stamps[at].Blocks
            .Select(block => painted.TryGetValue((block.X, block.Y, block.Z), out var now) ? now : block)
            .Where(block => block.Id != Blocks.Air)]);
    }
}
