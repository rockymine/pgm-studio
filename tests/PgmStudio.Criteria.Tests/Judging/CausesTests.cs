using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>What a failed judgement names as its cause, and how its sentence says it.</summary>
public sealed class CausesTests
{
    private static readonly PieceId Land = new(PieceKinds.Shape, "land", 0);
    private static readonly PieceId Pit = new(PieceKinds.Modifier, "pit", 0);

    // A field of 5 by 5 columns with bedrock at y 0 and stone to y 5, dug down to the bedrock at the columns given.
    private static Space Field(IReadOnlyList<Column> dug, PieceId by, bool painted = false)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        foreach (var column in ColumnRect.FromSize(0, 0, 5, 5).Cells())
            for (var y = 0; y <= 5; y++)
                if (y == 0 || !dug.Contains(column)) world.SetBlock(column.X, y, column.Z, y == 0 ? Blocks.Bedrock : Blocks.Stone);
        record.LayRect(0, 0, 4, 4, 0, 5, Land);
        if (dug.Count > 0) record.Clear(dug, 1, 5, by);
        if (painted) record.Paint(dug, 0, 0, "moor");
        return new Space(record, world);
    }

    private static Judgement Failed(Space space, Criterion criterion) => CriteriaCatalogue.Judge(space, criterion).Single(judgement => !judgement.Met);

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Bedrock_dug_free_names_the_modifier_that_dug_and_neither_the_ground_nor_its_paint(bool painted)
    {
        var finding = Failed(Field([new(1, 1), new(2, 1)], Pit, painted), BlockCriteria.BedrockHidden).Raised();

        await Assert.That(finding.Causes!).IsEquivalentTo(new[] { new FoundCause("modifier:pit", CauseDeeds.DugBeside, 2, 2) });
        await Assert.That(finding.Message).IsEqualTo($"bedrock hidden fails map. 2 blocks round (2, 1). Cause: modifier:pit dug beside both. {BlockCriteria.BedrockHidden.Fix}");
    }

    [Test]
    public async Task Copies_of_one_piece_are_one_cause()
    {
        var space = Field([new(0, 0)], Pit);
        for (var y = 1; y <= 5; y++) space.World!.SetBlock(4, y, 4, Blocks.Air);
        space.Record.Clear([new Column(4, 4)], 1, 5, Pit.At(1));

        await Assert.That(Failed(space, BlockCriteria.BedrockHidden).Causes!).IsEquivalentTo(new[] { new FoundCause("modifier:pit", CauseDeeds.DugBeside, 2, 2) });
    }

    [Test]
    public async Task A_piece_at_fault_by_its_own_blocks_alone_is_told_no_cause()
    {
        var tall = Criterion.Complaint("tower is low", CriteriaGroups.Pieces, "A tower is low.", Subject.Each(PieceKinds.Boulder),
            new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest), Limit.Most("Most", 3, MeasureUnit.Blocks));
        var space = Field([], Pit);
        space.Record.Lay(1, 1, 6, 12, new PieceId(PieceKinds.Boulder, "tower", 0));

        var finding = Judge.Ask(space, tall).Single().Raised();

        await Assert.That(finding.Causes).IsNull();
        await Assert.That(finding.Message).DoesNotContain("ause");
    }

    [Test]
    public async Task A_block_under_a_goal_or_a_chest_is_asked_for_its_owner_and_never_for_its_paint()
    {
        foreach (var name in new[] { "goal raised as stated", "chest on a block" })
        {
            var criterion = CriteriaCatalogue.All.Single(criterion => criterion.Name == name);
            await Assert.That(MeasureCatalogue.Cause(criterion.Relation, criterion.Reads)).IsEqualTo(LogQuestion.Owner);
        }
    }

    [Test]
    public async Task A_clean_up_pass_is_no_cause()
    {
        var causes = Failed(Field([new(1, 1)], new PieceId(PieceKinds.Fix, "holes", 0)), BlockCriteria.BedrockHidden).Causes!;

        await Assert.That(causes.Select(cause => cause.Piece)).IsEquivalentTo(new[] { "shape:land" });
    }

    [Test]
    public async Task The_three_largest_of_four_places_are_named_the_largest_first()
    {
        var subject = Subject.Region("lake");
        List<BlockPlace> blocks = [(0, 5, 0)];
        foreach (var (size, x) in new[] { (3, 10), (2, 20), (4, 30) }) blocks.AddRange(Enumerable.Range(0, size).Select(z => new BlockPlace(x, 5, z)));

        var finding = BlockCriteria.FluidHeld.Fails(subject, blocks).Raised();

        await Assert.That((finding.Blocks!.PlaceCount, finding.Blocks.Places!.Count)).IsEqualTo((4, 3));
        await Assert.That(finding.Message).IsEqualTo($"fluid held fails lake. 10 blocks in 4 places, the largest: 4 at (30, 2), 3 at (10, 1), 2 at (20, 1). {BlockCriteria.FluidHeld.Fix}");
    }
}
