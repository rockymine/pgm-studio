using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>A rule on a thing's lost blocks, written as a placement line and read back.</summary>
public sealed class LossLineTests
{
    public static IEnumerable<string> Rows() => LossCriteria.OfPieces.Select(row => row.Name);

    [Test]
    [MethodDataSource(nameof(Rows))]
    public async Task A_line_written_from_a_loss_rule_reads_back_as_it(string name)
    {
        var row = LossCriteria.OfPieces.Single(each => each.Name == name);
        var line = PlacementRules.LossLineOf(row);

        var read = line.For.SelectMany(kind => PlacementRules.LossesOf(line, kind)
            .Select(loss => LossCriteria.OfLine(loss.Name, loss.Piece.Kind, loss.Part, loss.ToGround, loss.Most, loss.Declines))).ToList();

        await Assert.That(read).IsNotEmpty();
        foreach (var made in read)
        {
            await Assert.That((made.Name, made.Verdict, made.Alias)).IsEqualTo((row.Name, row.Verdict, row.Alias));
            await Assert.That(made.Limits.Single().High!.Value).IsEqualTo(row.Limits.Single().High!.Value).Within(0.0001);
            if (row.Against is { } against && row.Subject.Part is null) await Assert.That(made.Against).IsEqualTo(against);
        }
        if (line.Masks!.Count == 1)
            await Assert.That(read.Select(made => made.Reads).Distinct().Single()).IsEqualTo(row.Reads);
    }

    [Test]
    [Arguments("tree keeps its crown", 1)]
    [Arguments("cloud in open air", 2)]
    public async Task A_line_makes_a_criterion_for_each_mask_and_part(string name, int criteria)
    {
        var line = PlacementRules.LossLineOf(LossCriteria.OfPieces.Single(each => each.Name == name));

        await Assert.That(PlacementRules.LossesOf(line, line.For[0]).Count).IsEqualTo(criteria);
    }

    [Test]
    public async Task A_line_on_parts_with_another_mask_is_counted_and_makes_no_criterion()
    {
        var line = new PlacementRuleJson
        {
            Id = "crown in the air", For = [PieceKinds.Tree], Parts = [StampParts.Crown],
            Masks = [new MaskJson { Kind = MaskKinds.Blocks, Blocks = ["air"] }],
        };

        var (rows, masked) = PlacementRules.Split([line], PieceKinds.Tree);

        await Assert.That(PlacementRules.LossesOf(line, PieceKinds.Tree)).IsEmpty();
        await Assert.That((rows.Count, masked.Count)).IsEqualTo((0, 1));
    }
}
