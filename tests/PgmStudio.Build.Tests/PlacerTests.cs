using PgmStudio.Build.Measures;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>The one placer: it lays every part of a stamp and claims each part by name for its owner.</summary>
public sealed class PlacerTests
{
    private static readonly StampId Goal = new("destroyable", "d1", 0);

    private static readonly Placement AtOrigin = new(Goal, ProvenancePass.Structure, 0, 0, new Height.Absolute(0));

    private static Stamp TwoParts() => new(
    [
        StampPart.Of("plate", new ColumnRect(0, 0, 2, 2).Box(4, 4).Blocks(), Blocks.Bedrock),
        StampPart.Of("chest", [(0, 8, 0)], Blocks.Chest),
    ]);

    private static BuildStep Step() => new("gameplay", BuildStepKinds.Gameplay, new Dictionary<(int X, int Z), CourseSet>());

    [Test]
    public async Task Every_block_of_every_part_is_laid()
    {
        var world = new VoxelWorld();
        Placer.Place(world, null, TwoParts(), AtOrigin);

        await Assert.That(world.GetBlock(1, 4, 1).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(world.GetBlock(0, 8, 0).Id).IsEqualTo(Blocks.Chest);
    }

    [Test]
    public async Task Each_part_is_claimed_by_its_name_at_its_own_courses()
    {
        var record = new WorldProvenance();
        Placer.Place(new VoxelWorld(), record, TwoParts(), AtOrigin);
        record.AddStep(Step());

        var plate = record.PartOf(Goal, "plate");
        var chest = record.PartOf(Goal, "chest");
        await Assert.That(plate.Count).IsEqualTo(4);
        await Assert.That(plate[(1, 1)].Highest).IsEqualTo(4);
        await Assert.That(chest.Keys).IsEquivalentTo(new[] { (0, 0) });
        await Assert.That(chest[(0, 0)].Lowest).IsEqualTo(8);
    }

    [Test]
    public async Task A_stamp_with_no_owner_claims_nothing()
    {
        var record = new WorldProvenance();
        Placer.Place(new VoxelWorld(), record, TwoParts(), AtOrigin with { Thing = null });
        record.AddStep(Step());

        await Assert.That(record.TopAt(0, 0)?.Pass).IsNull();
    }

    [Test]
    public async Task A_claimed_part_survives_the_record_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"placer-{Guid.NewGuid():N}");
        try
        {
            var written = new WorldProvenance();
            Placer.Place(new VoxelWorld(), written, TwoParts(), AtOrigin);
            written.AddStep(Step());
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.PartOf(Goal, "chest").Keys).IsEquivalentTo(new[] { (0, 0) });
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_block_is_answered_by_the_claim_that_owns_its_course()
    {
        var record = new WorldProvenance();
        record.Claim(0, 0, 0, 12, ProvenancePass.Ground);
        record.AddStep(new BuildStep(BuildStepKinds.Ground, BuildStepKinds.Ground,
            (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(0, 0)] = (0, 12) }).Sets()));
        Placer.Place(new VoxelWorld(), record, TwoParts(), AtOrigin);
        record.AddStep(Step());

        await Assert.That(record.ClaimAt(0, 12, 0)?.Pass).IsEqualTo(ProvenancePass.Ground);
        await Assert.That(record.ClaimAt(0, 4, 0)?.Part).IsEqualTo("plate");
        await Assert.That(record.ClaimAt(0, 13, 0)).IsNull();
    }

    [Test]
    public async Task A_thing_on_the_ground_stands_level_on_the_highest_ground_under_it()
    {
        var world = new VoxelWorld();
        var ground = new Dictionary<(int X, int Z), int> { [(10, 10)] = 5, [(11, 10)] = 7, [(10, 11)] = 6, [(11, 11)] = 5 };
        Placer.Place(world, new WorldProvenance().Grounded(ground), new Stamp([StampPart.Of("cube", new ColumnRect(0, 0, 2, 2).Box(0, 0).Blocks(), Blocks.IronBlock)]),
            new Placement(null, ProvenancePass.Structure, 10, 10, Height.OnGround));

        foreach (var cell in ground.Keys)
            await Assert.That(world.GetBlock(cell.X, 7, cell.Z).Id).IsEqualTo(Blocks.IronBlock);
        await Assert.That(world.GetBlock(10, 6, 10).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_local_height_seats_each_column_on_its_own_ground()
    {
        var world = new VoxelWorld();
        var ground = new Dictionary<(int X, int Z), int> { [(0, 0)] = 5, [(1, 0)] = 9 };
        Placer.Place(world, new WorldProvenance().Grounded(ground), new Stamp([StampPart.Of("line", [(0, 0, 0), (1, 0, 0)], Blocks.RedstoneWire)]),
            new Placement(null, ProvenancePass.Structure, 0, 0, new Height.Local(0)));

        await Assert.That(world.GetBlock(0, 5, 0).Id).IsEqualTo(Blocks.RedstoneWire);
        await Assert.That(world.GetBlock(1, 9, 0).Id).IsEqualTo(Blocks.RedstoneWire);
    }

    [Test]
    [Arguments(0)]
    [Arguments(3)]
    public async Task A_thing_placed_at_a_height_difference_measures_that_difference(int difference)
    {
        var ground = new Dictionary<(int X, int Z), int> { [(10, 10)] = 5, [(11, 10)] = 7, [(10, 11)] = 6, [(11, 11)] = 5 };
        var record = new WorldProvenance().Grounded(ground);
        Placer.Place(new VoxelWorld(), record, new Stamp([StampPart.Of("cube", new ColumnRect(0, 0, 2, 2).Box(0, 1).Blocks(), Blocks.IronBlock)]),
            new Placement(Goal, ProvenancePass.Structure, 10, 10, new Height.Area(difference)));

        await Assert.That(HeightDifference.OfThings(record)[Goal]).IsEqualTo(difference);
    }

    [Test]
    public async Task A_named_layer_keeps_the_ground_under_its_own_surface()
    {
        var world = new VoxelWorld();
        var record = new WorldProvenance();
        record.Claim(0, 0, 0, 4, ProvenancePass.Ground);
        record.Claim(0, 0, 10, 12, ProvenancePass.Ground);
        Placer.Place(world, record, new Stamp([StampPart.Of("chest", [(0, 0, 0)], Blocks.Chest)]),
            new Placement(null, ProvenancePass.Structure, 0, 0, Height.OnGround), new Dictionary<(int X, int Z), int> { [(0, 0)] = 5 });

        await Assert.That(world.GetBlock(0, 5, 0).Id).IsEqualTo(Blocks.Chest);
    }

    [Test]
    public async Task A_turn_moves_the_blocks_about_the_origin_and_turns_what_faces()
    {
        var world = new VoxelWorld();
        Placer.Place(world, null, new Stamp([new StampPart("chest", [new(0, 0, -1, Blocks.Chest, BlockGeometry.Fronting(Side.North))])]),
            new Placement(null, ProvenancePass.Structure, 5, 5, new Height.Absolute(3), BoxTurn.Clockwise));

        await Assert.That(world.GetBlock(6, 3, 5)).IsEqualTo((Blocks.Chest, BlockGeometry.Fronting(Side.East)));
    }

    [Test]
    public async Task A_stamp_reaching_out_of_the_world_is_not_laid()
    {
        var world = new VoxelWorld();
        Placer.Place(world, null, TwoParts(), AtOrigin with { Height = new Height.Absolute(VoxelWorld.MaxHeight - 5) });

        await Assert.That(world.GetBlock(1, VoxelWorld.MaxHeight - 1, 1).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_recipe_set_into_another_lands_at_its_offset_and_turn_under_its_own_name()
    {
        var record = new WorldProvenance();
        var world = new VoxelWorld();
        var outer = new Stamp([new StampInStamp("arm", new Stamp([StampPart.Of("tip", [(2, 0, 0)], Blocks.Stone)]), 0, 3, 0, BoxTurn.Clockwise)]);
        Placer.Place(world, record, outer, new Placement(Goal, ProvenancePass.Structure, 10, 10, new Height.Absolute(0)));

        var (dx, dz) = BoxTurn.Clockwise.Direction(2, 0);
        await Assert.That(world.GetBlock(10 + dx, 3, 10 + dz).Id).IsEqualTo(Blocks.Stone);
        await Assert.That(record.PartOf(Goal, "arm/tip").Keys).IsEquivalentTo(new[] { (10 + dx, 10 + dz) });
    }

    [Test]
    public async Task A_recipe_set_in_with_a_thing_of_its_own_is_claimed_for_that_thing()
    {
        var record = new WorldProvenance();
        var inner = new StampId(ThingKinds.WoolMonument, "spawn:0", 0);
        var outer = new Stamp([
            StampPart.Of("pad", [(0, 0, 0)], Blocks.Wool),
            new StampInStamp(ThingKinds.WoolMonument, new Stamp([StampPart.Of("pedestal", [(0, 0, 0)], Blocks.Bedrock)]), 2, 1, 0, Thing: inner),
        ]);
        Placer.Place(new VoxelWorld(), record, outer, AtOrigin);

        await Assert.That(record.PartOf(Goal, "pad").Keys).IsEquivalentTo(new[] { (0, 0) });
        await Assert.That(record.PartOf(inner, "pedestal").Keys).IsEquivalentTo(new[] { (2, 0) });
        await Assert.That(record.PartOf(Goal, "woolmonument/pedestal")).IsEmpty();
    }
}
