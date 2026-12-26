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
            var (sample, local) = (site.Around.SampleOf(cell.X, cell.Z), back.ToMap(cell));
            var (place, team) = (authored.PlaceOf(local), teamAt(cell.X, cell.Z));
            foreach (var y in courses.Courses())
            {
                var there = BlockRead.Of(site.World, cell.X, y, cell.Z);
                if (there.IsAir || !Mask.AllHold(masks, new MaskPosition(cell, sample, courses.Highest, Around: site.Around).At(y))) continue;
                var (id, data) = rule.Material.Resolve(new BucketContext(local.X, y, local.Z, TerrainBucket.Fill, 0, team,
                    authored.HandedArc(place.Arc, front), y - floorY, place.Turn, place.Run) { Sample = sample });
                data = BlockGeometry.Turned(id, data, carry.Turn);
                if (id != Blocks.Air && !there.Is(BlockTag.Full))
                {
                    if (there.Is(BlockTag.Stair) && Blocks.StairOf(id, data) is { } stair) (id, data) = (stair, there.Block.Data);
                    else if (there.Is(BlockTag.Slab) && Blocks.SlabOf(id, data) is { } slab) (id, data) = (slab.Id, slab.Data | (there.Block.Data & 8));
                    else continue;
                }
                yield return new LaidBlock(cell.X, y, cell.Z, id, data);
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
