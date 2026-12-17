using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The one placer: it lays every part of a stamp and claims each part by name for its owner.</summary>
public sealed class PlacerTests
{
    private static readonly StampId Goal = new("destroyable", "d1", 0);

    private static Stamp TwoParts() => new(Goal, ProvenancePass.Structure,
    [
        StampPart.Of("plate", new ColumnRect(0, 0, 2, 2).Box(4, 4).Blocks(), Blocks.Bedrock),
        StampPart.Of("chest", [(0, 8, 0)], Blocks.Chest),
    ]);

    private static BuildStep Step() => new("gameplay", BuildStepKinds.Gameplay, new Dictionary<(int X, int Z), (int Floor, int TopCourse)>());

    [Test]
    public async Task Every_block_of_every_part_is_laid()
    {
        var world = new VoxelWorld();
        Placer.Place(world, null, TwoParts());

        await Assert.That(world.GetBlock(1, 4, 1).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(world.GetBlock(0, 8, 0).Id).IsEqualTo(Blocks.Chest);
    }

    [Test]
    public async Task Each_part_is_claimed_by_its_name_at_its_own_courses()
    {
        var record = new WorldProvenance();
        Placer.Place(new VoxelWorld(), record, TwoParts());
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
        Placer.Place(new VoxelWorld(), record, TwoParts() with { Owner = null });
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
            Placer.Place(new VoxelWorld(), written, TwoParts());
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
        record.Claim(0, 0, ProvenancePass.Ground);
        record.AddStep(new BuildStep(BuildStepKinds.Ground, BuildStepKinds.Ground,
            new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(0, 0)] = (0, 12) }));
        Placer.Place(new VoxelWorld(), record, TwoParts());
        record.AddStep(Step());

        await Assert.That(record.ClaimAt(0, 12, 0)?.Pass).IsEqualTo(ProvenancePass.Ground);
        await Assert.That(record.ClaimAt(0, 4, 0)?.Part).IsEqualTo("plate");
        await Assert.That(record.ClaimAt(0, 13, 0)).IsNull();
    }
}
