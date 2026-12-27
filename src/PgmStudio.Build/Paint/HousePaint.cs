using PgmStudio.Build.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Measures;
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
        List<Mask> masks = [.. rule.Masks.Select(mask => mask.Read(site.Around))];
        var named = rule.Masks.OfType<BlockMask>().First(mask => mask.Of == house && mask is { Side: MaskSides.At, Not: false });
        var (painted, placed, took) = (0, false, false);
        foreach (var copy in site.Houses(house))
        {
            if (site.Log.Listed(copy.Id) is not { Placement.Height: Height.Absolute floor }) continue;
            placed = true;
            var own = site.OwnedBy(copy.Id, named.Parts);
            var blocks = Painted(site, rule, copy, floor.Y, masks, own, TeamOfCopy(site, own, copy.Id.Image)).ToList();
            painted += blocks.Count;
            took |= blocks.Any(block => block.Id == Blocks.Air);
            Commit.Write(site.World, site.Log, BuildOperations.Paint, rule.PieceOn(copy.Id.Image), [], [(rule.Part, blocks)]);
            Restate(site, copy.Id, blocks);
        }
        if (painted == 0)
            site.Answers.Add(new Finding(SketchRules.DrawsNothing,
                $"paint rule '{rule.Id}' paints nothing: " + (placed ? $"building '{house}' has no block it can lay" : $"building '{house}' was not placed"),
                Severity.Complaint, Subjects: [rule.Id]));
        return took;
    }

    private static Func<int, int, int> TeamOfCopy(BuildSite site, IReadOnlyDictionary<Column, CourseSet> own, int image)
    {
        const string layer = "house";
        var drawn = own.Keys.ToDictionary(cell => (layer, cell.X, cell.Z), _ => image);
        var teamAt = TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, site.Map.Intent, new HashSet<string> { layer }, drawn);
        return (x, z) => teamAt(layer, x, z);
    }

    /// <summary>Lays the rules of a house's style over its own blocks, in the house's frame.</summary>
    /// <param name="house">The house being stamped.</param>
    /// <param name="blocks">What its builders laid.</param>
    internal static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var rule in PaintRuleReader.OfStyle(house.Style.Paint))
            blocks.Repaint(set =>
            {
                var (at, over) = (new Column(set.Block.X, set.Block.Z), set.Block.Y - house.FloorY);
                var there = (set.Block.Id, set.Block.Data);
                var position = new MaskPosition(at, at, over, There: there, Part: set.Part);
                return Over(rule, rule.Masks, in position, there, Context(house.Ground, house.Front, at, at, over, over, house.Color), default) is { } block
                    ? new LaidBlock(at.X, set.Block.Y, at.Z, block.Id, block.Data) : null;
            });
    }

    private static BucketContext Context(BuildingPlan plan, Side front, Column local, Column sample, int y, int over, int team)
    {
        var place = plan.PlaceOf(local);
        return new BucketContext(local.X, y, local.Z, TerrainBucket.Fill, 0, team, plan.HandedArc(place.Arc, front), over, place.Turn, place.Run)
            { Sample = sample };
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

    private static IEnumerable<LaidBlock> Painted(BuildSite site, PaintRule rule, Piece copy, int floorY, IReadOnlyList<Mask> masks,
        IReadOnlyDictionary<Column, CourseSet> own, Func<int, int, int> teamAt)
    {
        var stated = (HouseProp)copy.Settings!;
        var authored = stated.Plan()!;
        var front = new HouseDesign(HouseSite.AsStated(stated, authored)).Front;
        var carry = new StatedHouse(authored, 0, stated.Style).Middle.Inverse().Then(copy.Placement.Frame);
        var back = carry.Inverse();
        foreach (var (cell, courses) in own)
        {
            var (sample, local, team) = (site.Around.SampleOf(cell.X, cell.Z), back.ToMap(cell), teamAt(cell.X, cell.Z));
            foreach (var y in courses.Courses())
            {
                var there = BlockRead.Of(site.World, cell.X, y, cell.Z).Block;
                var position = new MaskPosition(cell, sample, courses.Highest, Around: site.Around).At(y);
                if (Over(rule, masks, in position, there, Context(authored, front, local, sample, y, y - floorY, team), carry.Turn) is { } block)
                    yield return new LaidBlock(cell.X, y, cell.Z, block.Id, block.Data);
            }
        }
    }

    private static void Restate(BuildSite site, PieceId house, IReadOnlyList<LaidBlock> blocks)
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
