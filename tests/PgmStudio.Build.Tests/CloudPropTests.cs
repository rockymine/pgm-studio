using PgmStudio.Build.Builder;
using PgmStudio.World;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>A cloud placed by the dressing pass: glass by one recipe,
/// the same at every image of its orbit, owning the courses it fills and no ground, and turned away whole where
/// it would meet something already standing.</summary>
public sealed class CloudPropTests
{
    private const int GroundTop = 8;

    /// <summary>A flat field of grass over stone, its first air course at y 8.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> Top) Field(int from, int to)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = from; z <= to; z++)
        for (var x = from; x <= to; x++)
        {
            for (var y = 0; y < GroundTop - 1; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, GroundTop - 1, z, Blocks.Grass);
            top[(x, z)] = GroundTop;
        }
        return (world, top);
    }

    private static DressingPlacement Dress(VoxelWorld world, Dictionary<(int X, int Z), int> top, CloudProp cloud,
                                           FoldMode symmetry = FoldMode.None)
        => Decorator.Decorate(world, new DressingContext(top, [cloud], (_, _) => null,
                                                         new Fold(symmetry)));

    /// <summary>Every block the world holds at or over <paramref name="fromY"/>.</summary>
    private static Dictionary<(int X, int Y, int Z), (int Id, int Data)> Sky(VoxelWorld world, int fromY)
    {
        var blocks = new Dictionary<(int X, int Y, int Z), (int Id, int Data)>();
        foreach (var (x, z, runs) in WorldColumns.Of(world))
            foreach (var run in runs.Where(run => run.YTopCourse >= fromY))
                for (var y = Math.Max(fromY, run.YBottom); y <= run.YTopCourse; y++)
                    blocks[(x, y, z)] = (run.BlockId, run.BlockData);
        return blocks;
    }

    [Test]
    public async Task A_cloud_is_glass_by_its_recipe()
    {
        var cloud = new CloudProp { Id = "c", X = 0, Z = 0, Height = new Height.Absolute(60), Form = CloudForm.Twin, Size = 10, Seed = 2 };
        var (world, top) = Field(-30, 30);
        var placed = Dress(world, top, cloud);
        var sky = Sky(world, GroundTop);

        await Assert.That(placed.Declines).IsEmpty();
        await Assert.That(placed.Clouds).IsEqualTo(1);
        await Assert.That(sky.Count).IsGreaterThan(200);

        var lobes = CloudShapes.Of(cloud.Form, cloud.Reach, cloud.Seed);
        var (heart, underside, rim) = (0, 0, 0);
        foreach (var ((x, y, z), block) in sky)
        {
            await Assert.That(block is (Blocks.Glass, 0) or (Blocks.StainedGlass, 0) or (Blocks.StainedGlass, 8))
                .IsTrue().Because($"({x}, {y}, {z}) is {block}, and a cloud is the three glasses only");
            await Assert.That(y).IsGreaterThanOrEqualTo(cloud.Course!.Value);
            if (!sky.ContainsKey((x, y - 1, z)))
            {
                underside++;
                await Assert.That(block).IsEqualTo((Blocks.StainedGlass, 8))
                    .Because($"({x}, {y}, {z}) has air under it, so it is the underside");
                continue;
            }
            var quadric = lobes.Min(lobe => lobe.Quadric(new Vec3(x - cloud.X, y - cloud.Course!.Value, z - cloud.Z)));
            if (quadric <= 0.72)
            {
                heart++;
                await Assert.That(block).IsEqualTo((Blocks.StainedGlass, 0))
                    .Because($"({x}, {y}, {z}) is inside every lobe's rim, so it is the heart");
            }
            else if (block == (Blocks.Glass, 0)) rim++;
        }
        await Assert.That(heart).IsGreaterThan(0);
        await Assert.That(underside).IsGreaterThan(0);
        await Assert.That(rim).IsGreaterThan(0);
    }

    [Test]
    public async Task A_cloud_names_the_lobe_each_block_is_nearest_to()
    {
        var cloud = new CloudProp { Id = "c", X = 0, Z = 0, Height = new Height.Absolute(60), Form = CloudForm.Bank, Size = 10, Seed = 8 };
        var (world, top) = Field(-30, 30);
        var record = Dress(world, top, cloud).Record!;
        var lobes = CloudShapes.Of(cloud.Form, cloud.Reach, cloud.Seed);

        for (var lobe = 0; lobe < lobes.Count; lobe++)
        {
            var own = record.BlocksOf(new PieceId(PieceKinds.Cloud, "c", 0), $"{StampParts.Lobe}/{lobe + 1}");
            await Assert.That(own).IsNotEmpty();
            foreach (var (cell, courses) in own)
                foreach (var y in courses.Courses())
                {
                    var at = new Vec3(cell.X, y - 60, cell.Z);
                    await Assert.That(lobes[lobe].Quadric(at)).IsEqualTo(lobes.Min(other => other.Quadric(at)));
                }
        }
        await Assert.That(record.BlocksOf(new PieceId(PieceKinds.Cloud, "c", 0)).Values.Sum(courses => courses.Count)).IsEqualTo(Sky(world, GroundTop).Count);
    }

    [Test]
    public async Task One_seed_floats_one_cloud()
    {
        var cloud = new CloudProp { Id = "c", X = 3, Z = -4, Height = new Height.Absolute(50), Form = CloudForm.Heap, Seed = 9 };
        var (first, top) = Field(-30, 30);
        var (second, _) = Field(-30, 30);
        Dress(first, top, cloud);
        Dress(second, top, cloud);

        await Assert.That(Sky(first, GroundTop)).IsEquivalentTo(Sky(second, GroundTop));
    }

    /// <summary>Each image of the orbit is the cloud turned by that image's own transform, block for block.</summary>
    [Test]
    public async Task A_cloud_is_fanned_through_the_symmetry()
    {
        var cloud = new CloudProp { Id = "c", X = 20, Z = 6, Height = new Height.Absolute(50), Form = CloudForm.Bank, Size = 8, Seed = 1 };
        var (alone, top) = Field(-40, 40);
        Dress(alone, top, cloud);
        var (fanned, _) = Field(-40, 40);
        var placed = Dress(fanned, top, cloud, FoldMode.Rot180);

        var symmetry = new Fold(FoldMode.Rot180);
        var anchor = symmetry.ImageCell(cloud.X, cloud.Z, 1);
        var one = Sky(alone, GroundTop);
        var both = Sky(fanned, GroundTop);

        await Assert.That(placed.Clouds).IsEqualTo(2);
        await Assert.That(both.Count).IsEqualTo(one.Count * 2);
        foreach (var ((x, y, z), block) in one)
        {
            var (turnedX, turnedZ) = symmetry.ImageTurn(1).Direction(x - cloud.X, z - cloud.Z);
            await Assert.That(both.GetValueOrDefault((anchor.X + turnedX, y, anchor.Z + turnedZ))).IsEqualTo(block);
        }
    }

    /// <summary>A cloud rests on nothing: it owns the courses it fills, and no column of ground.</summary>
    [Test]
    public async Task A_cloud_owns_its_courses_and_no_ground()
    {
        var cloud = new CloudProp { Id = "c", X = 0, Z = 0, Height = new Height.Absolute(40), Seed = 4 };
        var (world, top) = Field(-30, 30);
        var placed = Dress(world, top, cloud);

        var claim = placed.Placements.Single();
        await Assert.That(claim.Piece.Kind).IsEqualTo(PieceKinds.Cloud);
        await Assert.That(claim.Cells.All(cell => placed.Record!.StackAt(cell.X, cell.Z).Any(held =>
            held.Piece == claim.Piece && held.Courses.Lowest >= cloud.Course!.Value))).IsTrue();
    }

    /// <summary>A cloud whose base would sit in the ground is turned away whole, and nothing of it is left.</summary>
    [Test]
    public async Task A_cloud_meeting_the_ground_is_turned_away()
    {
        var cloud = new CloudProp { Id = "low", X = 0, Z = 0, Height = new Height.Absolute(GroundTop - 2), Seed = 4 };
        var (world, top) = Field(-30, 30);
        var placed = Dress(world, top, cloud);

        var decline = placed.Declines.Single();
        await Assert.That(decline.Rule).IsEqualTo(DressingRules.PropCut);
        await Assert.That(decline.Severity).IsEqualTo(Severity.Decline);
        await Assert.That(decline.SubjectIds).IsEquivalentTo(new[] { "low" });
        await Assert.That(placed.Clouds).IsEqualTo(0);
        await Assert.That(Sky(world, GroundTop).Count).IsEqualTo(0);
        await Assert.That(world.GetBlock(0, GroundTop - 1, 0).Id).IsEqualTo(Blocks.Grass);
    }
}
