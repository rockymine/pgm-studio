using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class GoalBlockCriteriaTests
{
    private static readonly PieceId Red = new(PieceKinds.Destroyable, "red", 0);
    private static readonly PieceId Blue = new(PieceKinds.Core, "blue", 0);
    private static readonly PieceId House = new(PieceKinds.House, "mill", 0);

    private static IReadOnlyList<(string Criterion, string Subject)> Judge(PieceId? over, int blocks, string materials = "stained clay:14", int laid = 14)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        void Lay(PieceId piece, int floor, int top, int id, int data, string? part)
        {
            record.Lay(0, 0, floor, top, piece, part);
            for (var y = floor; y <= top; y++) world.SetBlock(0, y, 0, id, data);
        }
        Lay(Red, 10, 12, Blocks.StainedClay, laid, StampParts.Body);
        record.Lay(9, 0, 10, 12, Blue, StampParts.Casing);
        if (over is { } piece) Lay(piece, 10, 9 + blocks, Blocks.Stone, 0, null);
        var intent = new MapIntent
        {
            Destroyables = [new DestroyableIntent { Owner = "red", Stamp = Red, Materials = materials }],
            Cores = [new CoreIntent { Owner = "blue", Stamp = Blue }],
        };
        return [.. Failing.Of(new Space(record, world, Standing: new Standing(intent, record)), GoalBlockCriteria.All)
            .Select(fault => (fault.Criterion.Name, fault.Subject.ToString()))];
    }

    [Test]
    public async Task Goals_that_keep_every_block_meet_every_criterion() => await Assert.That(Judge(null, 0)).IsEmpty();

    [Test]
    public async Task A_monument_a_house_took_part_of_is_complained_about_and_one_it_took_whole_is_refused()
    {
        await Assert.That(Judge(House, 2)).IsEquivalentTo([("goal keeps its blocks", Red.ToString())]);
        await Assert.That(Judge(House, 3)).IsEquivalentTo([("monument left to break", Red.ToString()), ("goal keeps its blocks", Red.ToString())]);
        await Assert.That(GoalBlockCriteria.MonumentLeftToBreak.Verdict).IsEqualTo(Severity.Refusal);
    }

    [Test]
    public async Task A_block_two_goals_laid_is_refused_as_shared_and_not_as_lost()
    {
        await Assert.That(Judge(Blue, 1)).IsEquivalentTo([("goals share no block", Red.ToString())]);
        await Assert.That(GoalBlockCriteria.GoalsShareNoBlock.Verdict).IsEqualTo(Severity.Refusal);
    }

    [Test]
    public async Task A_monument_of_another_colour_than_its_material_states_has_nothing_to_break()
    {
        await Assert.That(Judge(null, 0, laid: 11)).IsEquivalentTo([("monument left to break", Red.ToString())]);
        await Assert.That(Judge(null, 0, materials: "stained clay", laid: 11)).IsEmpty();
    }
}
