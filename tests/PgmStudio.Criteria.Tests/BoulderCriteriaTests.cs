using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>A boulder of one column on ground of one block.</summary>
public sealed class BoulderCriteriaTests
{
    private static Judgement Judged(int ground, params int[] rock)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(-5, -5, 5, 5, 0, 9);
        for (var x = -5; x <= 5; x++)
            for (var z = -5; z <= 5; z++) world.SetBlock(x, 9, z, ground);
        for (var y = 0; y < rock.Length; y++) world.SetBlock(0, 10 + y, 0, rock[y]);
        var boulder = new PieceId(PieceKinds.Boulder, "rock", 0);
        record.Lay([(0, 0)], 10, 9 + rock.Length, boulder);
        return CriteriaCatalogue.Judge(new Space(record, world), BoulderCriteria.BoulderStandsOut).Single();
    }

    [Test]
    public async Task A_sandstone_boulder_on_sand_is_the_ground_standing_up_and_a_stone_one_is_not()
    {
        var alike = Judged(Blocks.Sand, Blocks.Sandstone, Blocks.Sandstone);

        await Assert.That((alike.Met, alike.Measured)).IsEqualTo((false, (double?)1));
        await Assert.That(alike.Raised().Rule).IsEqualTo(DressingRules.BoulderInTheGroundsTone);
        await Assert.That(alike.Raised().Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(Judged(Blocks.Sand, Blocks.Stone, Blocks.Stone).Met).IsTrue();
    }

    [Test]
    [Arguments(Blocks.Cobblestone)]
    [Arguments(Blocks.DoubleStoneSlab)]
    public async Task A_stone_boulder_on_grey_ground_of_another_stone_does_not_stand_out(int ground) =>
        await Assert.That(Judged(ground, Blocks.Stone, Blocks.Stone).Met).IsFalse();

    [Test]
    public async Task A_boulder_with_half_its_blocks_in_another_tone_stands_out() =>
        await Assert.That(Judged(Blocks.Sand, Blocks.Sandstone, Blocks.Stone).Met).IsTrue();
}
